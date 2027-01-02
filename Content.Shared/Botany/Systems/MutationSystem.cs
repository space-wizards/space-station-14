using System.Linq;
using Content.Shared.Atmos;
using Content.Shared.Botany.Components;
using Content.Shared.Botany.Events;
using Content.Shared.Botany.Traits;
using Content.Shared.Botany.Traits.Components;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.EntityEffects;
using Content.Shared.EntityEffects.Effects.Botany.PlantAttributes;
using JetBrains.Annotations;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Serialization.Manager;

namespace Content.Shared.Botany.Systems;

/// <summary>
/// Handles plant mutations, including random mutation effects, crossbreeding, and
/// inheritance of plant properties and traits from pollen.
/// </summary>
public sealed partial class PlantMutationSystem : EntitySystem
{
    [Dependency] private INetManager _net = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private BotanySystem _botany = default!;
    [Dependency] private ISerializationManager _serialization = default!;
    [Dependency] private PlantSystem _plant = default!;
    [Dependency] private PlantTraySystem _plantTray = default!;
    [Dependency] private SharedEntityEffectsSystem _entityEffects = default!;

    [Dependency] private EntityQuery<PlantChemicalsComponent> _chemicalsQuery;
    [Dependency] private EntityQuery<PlantComponent> _plantQuery;

    /// <summary>
    /// For each mutation table, go through each mutation.
    /// For each random mutation, see if it occurs on this plant this check.
    /// </summary>
    [PublicAPI]
    public void CheckRandomMutations(Entity<PlantComponent?> ent, ProtoId<RandomPlantMutationListPrototype> mutationTableId, float severity)
    {
        if (!Resolve(ent, ref ent.Comp, false))
            return;

        var mutationTable = ProtoMan.Index(mutationTableId);
        foreach (var mutation in mutationTable.Mutations)
        {
            var triggers = 0;
            while (mutation.BaseOdds * severity > triggers) // If the odds are greater than one, potentially trigger the mutation multiple times
            {
                var odds = mutation.BaseOdds * severity - triggers;
                triggers++;
                if (Random(Math.Min(odds, 1.0f)))
                    TryAddMutation(ent, mutation, false);
            }
        }

        var ev = new PlantMutationsChangedEvent(ent.Owner);
        RaiseLocalEvent(ref ev);
    }

    /// <summary>
    /// Adds a specific mutation to a plant, applying its immediate plant effect and preventing duplicates.
    /// </summary>
    /// <returns>True if the mutation was applied.</returns>
    [PublicAPI]
    public bool TryAddMutation(Entity<PlantComponent?> ent, RandomPlantMutation mutation, bool raiseMutationChangedEvent = true)
    {
        if (!Resolve(ent, ref ent.Comp, false))
            return false;

        // If we already have the mutation don't apply it twice
        if (mutation.Effect is PlantAddTrait addTrait && ent.Comp.Traits.Contains(addTrait.Trait))
            return false;

        _entityEffects.TryApplyEffect(ent, mutation.Effect);

        if (raiseMutationChangedEvent)
        {
            var ev = new PlantMutationsChangedEvent(ent.Owner);
            RaiseLocalEvent(ref ev);
        }
        return true;
    }

    /// <summary>
    /// Checks whether a plant has a trait.
    /// </summary>
    [PublicAPI]
    public bool HasTrait(Entity<PlantComponent?> ent, ProtoId<PlantTraitPrototype> trait)
    {
        return Resolve(ent, ref ent.Comp, false) && ent.Comp.Traits.Contains(trait);
    }

    /// <summary>
    /// Adds a trait to a plant, if it does not have it already.
    /// </summary>
    /// <returns>True if a trait was added.</returns>
    [PublicAPI]
    public bool AddTrait(Entity<PlantComponent?> ent, ProtoId<PlantTraitPrototype> trait)
    {
        if (!Resolve(ent, ref ent.Comp, false))
            return false;

        if (ent.Comp.Traits.Contains(trait))
            return false;

        ent.Comp.Traits.Add(trait);
        TraitsChanged((ent.Owner, ent.Comp));
        return true;
    }

    /// <summary>
    /// Removes a trait from a plant.
    /// </summary>
    /// <returns>True if the trait was removed.</returns>
    [PublicAPI]
    public bool RemoveTrait(Entity<PlantComponent?> ent, ProtoId<PlantTraitPrototype> trait)
    {
        if (!Resolve(ent, ref ent.Comp, false) || !ent.Comp.Traits.Remove(trait))
            return false;

        TraitsChanged((ent.Owner, ent.Comp));
        return true;
    }

    private void TraitsChanged(Entity<PlantComponent> ent)
    {
        DirtyField(ent.Owner, ent.Comp, nameof(PlantComponent.Traits));
        var ev = new PlantMutationsChangedEvent(ent.Owner);
        RaiseLocalEvent(ref ev);
    }

    /// <summary>
    /// Replaces the current plant species with a new one from prototype,
    /// preserving lifecycle state.
    /// </summary>
    [PublicAPI]
    public void SpeciesChange(Entity<PlantDataComponent?> oldPlant, EntProtoId newPlantProto)
    {
        if (!Resolve(oldPlant, ref oldPlant.Comp, false))
            return;

        if (oldPlant.Comp.MutationPrototypes.Count == 0)
            return;

        if (!_net.IsServer)
            return;

        // Clone state via snapshot and apply to new plant.
        var snapshot = _botany.ClonePlantSnapshotData(oldPlant.Owner, cloneLifecycle: true);
        if (snapshot == null)
            return;

        var newPlantUid = SpawnAtPosition(newPlantProto, Transform(oldPlant.Owner).Coordinates);
        _botany.ApplyPlantSnapshotData(snapshot, newPlantUid, cloneLifecycle: true);
        _botany.DeletePlantSnapshot(snapshot);

        ChemicalsSpeciesChange(newPlantUid, newPlantProto);
        PlantSpeciesChange(newPlantUid, newPlantProto);
        TraitsSpeciesChange(newPlantUid, MetaData(oldPlant.Owner).EntityPrototype?.ID, newPlantProto);

        if (_plant.TryGetTray(oldPlant.Owner, out var trayEnt))
            _plantTray.PlantingPlantInTray(trayEnt.AsNullable(), newPlantUid);
        else
            _plant.PlantingPlant(newPlantUid);

        _plant.ForceUpdate(newPlantUid);
        var ev = new PlantSpeciesChangedEvent(oldPlant.Owner, newPlantUid, newPlantProto);
        RaiseLocalEvent(ref ev);
        QueueDel(oldPlant);
    }

    private void ChemicalsSpeciesChange(EntityUid plantUid, EntProtoId plantProto)
    {
        if (!_botany.TryGetPlantComponent<PlantChemicalsComponent>(null, plantProto, out var newPlantChemicals)
            || !_chemicalsQuery.TryComp(plantUid, out var oldPlantChemicals))
            return;

        var oldPlant = oldPlantChemicals.Chemicals;
        var newPlant = newPlantChemicals.Chemicals;

        // Adding the new chemicals from the new species.
        foreach (var otherChem in newPlant)
        {
            oldPlant.TryAdd(otherChem.Key, otherChem.Value);
        }

        // Removing the inherent chemicals from the old species. Leaving mutated/crossbred ones intact.
        foreach (var originalChem in oldPlant)
        {
            if (!newPlant.ContainsKey(originalChem.Key) && originalChem.Value.Inherent)
                oldPlant.Remove(originalChem.Key);
        }

        Dirty(plantUid, oldPlantChemicals);
    }

    /// <summary>
    /// Copies information from the PlantComponent on a prototype over to a given plant.
    /// </summary>
    /// <remarks>
    /// <see cref="PlantComponent.GrowthStages"/> must stay true for the given plant.
    /// TODO: better support excluding fields depending on clone context.
    /// </remarks>
    private void PlantSpeciesChange(EntityUid plantUid, EntProtoId plantProto)
    {
        if (!_botany.TryGetPlantComponent<PlantComponent>(null, plantProto, out var newSpecies)
            || !_plantQuery.TryComp(plantUid, out var plant))
            return;

        plant.GrowthStages = newSpecies.GrowthStages;
        DirtyField(plantUid, plant, nameof(PlantComponent.GrowthStages));
    }

    /// <summary>
    /// Swaps the default traits of the old species for the default traits of the new species.
    /// Traits gained from mutations or cross-pollination are kept.
    /// </summary>
    private void TraitsSpeciesChange(EntityUid plantUid, EntProtoId? oldPlantProto, EntProtoId newPlantProto)
    {
        if (!_botany.TryGetPlantComponent<PlantComponent>(null, newPlantProto, out var newSpecies)
            || !_plantQuery.TryComp(plantUid, out var plant))
            return;

        if (oldPlantProto != null
            && _botany.TryGetPlantComponent<PlantComponent>(null, oldPlantProto, out var oldSpecies))
        {
            plant.Traits.RemoveAll(trait => oldSpecies.Traits.Contains(trait) && !newSpecies.Traits.Contains(trait));
        }

        foreach (var trait in newSpecies.Traits)
        {
            if (!plant.Traits.Contains(trait))
                plant.Traits.Add(trait);
        }

        DirtyField(plantUid, plant, nameof(PlantComponent.Traits));
    }

    /// <summary>
    /// Combines traits from the pollen and target plants.
    /// Each trait of either plant has a 50% chance to end up on the target,
    /// except <see cref="PlantTraitPrototype.PollinationProtected"/> traits, which the target always keeps
    /// and the pollen never passes on.
    /// </summary>
    [PublicAPI]
    public void CrossTraits(EntityUid pollenPlant, EntProtoId? pollenProtoId, EntityUid targetPlant)
    {
        // Crossing is random, and random is not predicted yet. The server state syncs the result.
        if (!_net.IsServer)
            return;

        if (!_botany.TryGetPlantComponent<PlantComponent>(pollenPlant, pollenProtoId, out var pollenCore) ||
            !_plantQuery.TryComp(targetPlant, out var targetCore))
            return;

        var originalTraits = targetCore.Traits;
        var crossedTraits = new List<ProtoId<PlantTraitPrototype>>();

        foreach (var trait in originalTraits)
        {
            if (IsPollinationProtected(trait) || Random(0.5f))
                crossedTraits.Add(trait);
        }

        foreach (var trait in pollenCore.Traits)
        {
            if (IsPollinationProtected(trait) || crossedTraits.Contains(trait) || !Random(0.5f))
                continue;

            crossedTraits.Add(trait);
        }

        targetCore.Traits = crossedTraits;
        TraitsChanged((targetPlant, targetCore));
    }

    private bool IsPollinationProtected(ProtoId<PlantTraitPrototype> trait)
    {
        return ProtoMan.TryIndex(trait, out var traitProto) && traitProto.PollinationProtected;
    }

    /// <summary>
    /// Combines chemical properties from the pollen and target plants.
    /// </summary>
    [PublicAPI]
    public void CrossChemicals(EntityUid uid, ref Dictionary<ProtoId<ReagentPrototype>, PlantChemQuantity> val, Dictionary<ProtoId<ReagentPrototype>, PlantChemQuantity> other)
    {
        // Go through chemicals from the pollen in swab
        foreach (var otherChem in other)
        {
            // if both have same chemical, randomly pick potency ratio from the two.
            if (val.TryGetValue(otherChem.Key, out var value))
            {
                val[otherChem.Key] = Random(0.5f) ? otherChem.Value : value;
            }
            // if target plant doesn't have this chemical, has 50% chance to add it.
            else
            {
                if (Random(0.5f))
                {
                    var fixedChem = otherChem.Value;
                    fixedChem.Inherent = false;
                    val.Add(otherChem.Key, fixedChem);
                }
            }
        }

        // if the target plant has chemical that the pollen in swab does not, 50% chance to remove it.
        foreach (var thisChem in val)
        {
            if (!other.ContainsKey(thisChem.Key))
            {
                if (Random(0.5f))
                {
                    if (val.Count > 1)
                    {
                        val.Remove(thisChem.Key);
                    }
                }
            }
        }
    }

    /// <summary>
    /// Combines gas properties from the pollen and target plants.
    /// </summary>
    [PublicAPI]
    public void CrossGasses(EntityUid uid, ref Dictionary<Gas, float> val, Dictionary<Gas, float> other)
    {
        // Go through gasses from the pollen in swab
        foreach (var otherGas in other)
        {
            // if both have same gas, randomly pick ammount from the two.
            if (val.TryGetValue(otherGas.Key, out var value))
            {
                val[otherGas.Key] = Random(0.5f) ? otherGas.Value : value;
            }
            // if target plant doesn't have this gas, has 50% chance to add it.
            else
            {
                if (Random(0.5f))
                {
                    val.Add(otherGas.Key, otherGas.Value);
                }
            }
        }
        // if the target plant has gas that the pollen in swab does not, 50% chance to remove it.
        foreach (var thisGas in val)
        {
            if (!other.ContainsKey(thisGas.Key))
            {
                if (Random(0.5f))
                {
                    val.Remove(thisGas.Key);
                }
            }
        }
    }

    /// <summary>
    /// Selects a floating value from the plant or pollen.
    /// </summary>
    [PublicAPI]
    public void CrossFloat(ref float val, float other)
    {
        val = Random(0.5f) ? val : other;
    }

    /// <summary>
    /// Selects an integer value from the plant or pollen.
    /// </summary>
    [PublicAPI]
    public void CrossInt(ref int val, int other)
    {
        val = Random(0.5f) ? val : other;
    }

    /// <summary>
    /// Selects a Boolean value from the plant or pollen.
    /// </summary>
    [PublicAPI]
    public void CrossBool(ref bool val, bool other)
    {
        val = Random(0.5f) ? val : other;
    }

    /// <summary>
    /// Crosses plant trait components from pollen to the target plant.
    /// </summary>
    [PublicAPI]
    public void CrossTrait(EntityUid val, EntityUid pollenData)
    {
        foreach (var component in AllComps<PlantTraitsComponent>(val))
        {
            if (component.PollinationProtected)
                continue;

            if (HasComp(pollenData, component.GetType()))
                continue;

            if (Random(0.5f))
                RemComp(val, component);
        }

        foreach (var component in AllComps<PlantTraitsComponent>(pollenData))
        {
            if (component.PollinationProtected)
                continue;

            if (HasComp(val, component.GetType()))
                continue;

            if (Random(0.5f))
                AddComp(val, _serialization.CreateCopy(component, notNullableOverride: true));
        }
    }

    private bool Random(float p)
    {
        // TODO: A reliable method for PredictedRandom in the engine is needed.
        if (!_net.IsServer)
            return false;

        return _random.Prob(p);
    }
}
