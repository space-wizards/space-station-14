using System.Linq;
using Content.Shared.Kitchen;
using Content.Shared.Kitchen.EntitySystems;
using Robust.Shared.Timing;
using Content.Shared.Temperature.Components;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;

namespace Content.Shared.Cooking;

public sealed partial class CookingSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private RecipeSystem _recipes = default!;
    [Dependency] private MicrowaveSystem _microwave = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    //[Dependency] private SpriteSystem _sprite = default!; // thing this has to go somewhere else

    
    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        
        var curTime = _timing.CurTime;
        var query = EntityQueryEnumerator<CookingComponent>();
        
        while (query.MoveNext(out var uid, out var cook))
        {
            if(cook.NextUpdate > curTime)
                continue;
            
            cook.NextUpdate = curTime + TimeSpan.FromSeconds(1f);
            
            // Check if it should be cooking and reached the needed temperature
            if (!cook.IsCooking
                || !TryComp<TemperatureComponent>(uid, out var temp) 
                && temp != null 
                && temp.Temperature < cook.MinimumTemperature) // there should be a check to see if the entity needs to be hot or cold to cook
                continue;
            
            cook.CookingTime += cook.CookingSpeed; // Add the value to the cooking time and check if it's done
            Log.Debug($"cook time progress {cook.CookingTime}");
            
            if (cook.CookingTime >= cook.TimeCookedThreshold) 
            { 
                var recipe = TryGetRecipe(uid);
                if (recipe != null)
                {
                    TryCook(uid, recipe.Value);
                }
                else
                {
                    TryBu rnFood(uid);   
                }
            }
        }
    }

    /// <summary>
    /// Start/stop cooking timer when the entity is placed inside a valid cooking appliance
    /// </summary>
    public void TryStartTimer(EntityUid ent, string type)
    {
        if (!TryComp<CookingComponent>(ent, out var cookComp))
            return;
        
        cookComp.IsCooking = true;
    }

    /// <summary>
    /// Stop cooking
    /// </summary>
    public void StopTimer(EntityUid ent)
    {
        if(!TryComp<CookingComponent>(ent, out var cookComp))
            return;

        cookComp.IsCooking = false;
    }

    // This should replace the food item and translate all the needed details like chemicals, quality, etc
    public EntProtoId? TryGetRecipe(EntityUid ent)
    {
        Log.Debug("tryin to cook it");
        if (!TryComp<FoodStorageComponent>(ent, out var foodStorage))
            return null;

        var recipes = _recipes.Recipes;
        
        if (!_container.TryGetContainer(ent, foodStorage.Container, out var container))
        {
            Log.Debug("NO CONTAINER");
            return null;
        }
        
        var foodPrecursor = container.ContainedEntities.ToList();
        foodPrecursor.Insert(0, ent);
        var ingredients = _microwave.GetTotalIngredients(foodPrecursor);

        foreach (var recipe in recipes)
        {
            var currentRecipe = recipe;
            var poo = recipe.Result;
            Log.Debug($"current recipe {poo}");

            var type = recipe.ApplianceType;
            var endResult = ingredients.PortionForRecipe(currentRecipe.Ingredients);

            if (endResult != 0)
            {
                Log.Debug($"RECIPE {poo}  PORTION {endResult}");
                return poo;
            }
        }
        return null;
    }

    /// <summary>
    /// Tries to turn the food into a cooked recipe 
    /// </summary>
    private void TryCook(EntityUid ent, EntProtoId recipe)
    {
        if(!TryComp<CookingComponent>(ent, out  _))
            return;
        var trans = Transform(ent);
        var coords = trans.Coordinates;
        var rot = trans.LocalRotation;
        QueueDel(ent);
        var newEnt = SpawnAtPosition(recipe, coords);  //this whole thing is buggy, makes a like ghost entity so gotta figure out why
    }

    /// <summary>
    /// Burns the entity, darkening the sprite and destroying chems inside
    /// </summary>
    private void TryBurnFood(EntityUid ent)
    {
        if(!TryComp<CookingComponent>(ent, out var comp))
            return;
        Log.Debug("BURNNN");
        _audio.PlayPredicted(comp.BurntSound, ent, ent);
    }
}