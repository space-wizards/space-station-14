#nullable enable
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server.Holiday.Christmas;
using Content.Server.Storage.Components;
using Content.Shared.Trigger.Components.Effects;
using Content.Shared.Trigger.Components.Triggers;
using Robust.Shared.ContentPack;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;
using YamlDotNet.RepresentationModel;

namespace Content.IntegrationTests.Tests.GameObjects.Components;

[TestOf(typeof(Server.Entry.IgnoredComponents))]
public sealed class EntityPrototypeComponentsTest : GameTest
{
    [SidedDependency(Side.Server)] private readonly IResourceManager _sResourceManager = default!;

    private static readonly HashSet<EntProtoId> IgnoredSpawnOnUse =
    [
    ];

    [Test]
    public async Task PrototypesHaveKnownComponents()
    {
        var prototypePath = new ResPath("/Prototypes/");
        var paths = _sResourceManager.ContentFindFiles(prototypePath)
            .ToList()
            .AsParallel()
            .Where(filePath => filePath.Extension == "yml" &&
                               !filePath.Filename.StartsWith('.'))
            .ToArray();

        var unknownComponentsClient = new List<(string entityId, string component)>();
        var unknownComponentsServer = new List<(string entityId, string component)>();
        var doubleIgnoredComponents = new List<(string entityId, string component)>();
        var entitiesValidated = 0;
        var componentsValidated = 0;

        foreach (var path in paths)
        {
            var file = _sResourceManager.ContentFileRead(path);
            var reader = new StreamReader(file, Encoding.UTF8);

            var yamlStream = new YamlStream();

            Assert.DoesNotThrow(() => yamlStream.Load(reader), "Error while parsing yaml file {0}", path);

            foreach (var document in yamlStream.Documents)
            {
                var root = (YamlSequenceNode)document.RootNode;

                foreach (var node in root.Cast<YamlMappingNode>())
                {
                    var prototypeType = node.GetNode("type").AsString();

                    if (prototypeType != "entity")
                    {
                        continue;
                    }

                    if (!node.TryGetNode<YamlSequenceNode>("components", out var components))
                    {
                        continue;
                    }

                    entitiesValidated++;

                    foreach (var component in components.Cast<YamlMappingNode>())
                    {
                        componentsValidated++;

                        var componentType = component.GetNode("type").AsString();
                        var clientAvailability = CEntMan.ComponentFactory.GetComponentAvailability(componentType);
                        var serverAvailability = SEntMan.ComponentFactory.GetComponentAvailability(componentType);

                        var entityId = node.GetNode("id").AsString();

                        if ((clientAvailability, serverAvailability) is
                            (ComponentAvailability.Ignore, ComponentAvailability.Ignore))
                        {
                            doubleIgnoredComponents.Add((entityId, componentType));
                            continue;
                        }

                        // NOTE: currently, the client's component factory is configured to ignore /all/
                        // non-registered components, meaning this case will never succeed. This is here
                        // mainly for future proofing plus any downstreams that were brave enough to not
                        // ignore all unknown components on clientside.
                        if (clientAvailability == ComponentAvailability.Unknown)
                            unknownComponentsClient.Add((entityId, componentType));

                        if (serverAvailability == ComponentAvailability.Unknown)
                            unknownComponentsServer.Add((entityId, componentType));
                    }
                }
            }
        }

        if (unknownComponentsClient.Count + unknownComponentsServer.Count + doubleIgnoredComponents.Count == 0)
        {
            Assert.Pass($"Validated {entitiesValidated} entities with {componentsValidated} components in {paths.Length} files.");
            return;
        }

        var message = new StringBuilder();

        foreach (var (entityId, component) in unknownComponentsClient)
        {
            message.Append(
                $"CLIENT: Unknown component {component} in prototype {entityId}\n");
        }

        foreach (var (entityId, component) in unknownComponentsServer)
        {
            message.Append(
                $"SERVER: Unknown component {component} in prototype {entityId}\n");
        }

        foreach (var (entityId, component) in doubleIgnoredComponents)
        {
            message.Append(
                $"Component {component} in prototype {entityId} is ignored by both client and server\n");
        }

        Assert.Fail(message.ToString());
    }

    [Test]
    public async Task IgnoredComponentsExistInTheCorrectPlaces()
    {
        var ignoredServerNames = Content.Server.Entry.IgnoredComponents.List;

        var failureMessages = "";
        foreach (var serverIgnored in ignoredServerNames)
        {
            if (SEntMan.ComponentFactory.TryGetRegistration(serverIgnored, out _))
            {
                failureMessages = $"{failureMessages}\nComponent {serverIgnored} was ignored on server, but exists on server";
            }
            if (!CEntMan.ComponentFactory.TryGetRegistration(serverIgnored, out _))
            {
                failureMessages = $"{failureMessages}\nComponent {serverIgnored} was ignored on server, but does not exist on client";
            }
        }
        Assert.That(failureMessages, Is.Empty);
    }

    [Test]
    public void NoMultipleSpawnOnUse()
    {
        CompName[] spawnOnUseCompNames =
        [
#pragma warning disable CS0618 // Obsolete but I partly made this test for it.
            SEntMan.ComponentFactory.CompName<SpawnItemsOnUseComponent>(),
#pragma warning restore CS0618
            SEntMan.ComponentFactory.CompName<SpawnTableOnUseComponent>(),
            SEntMan.ComponentFactory.CompName<RandomGiftComponent>(),
        ];

        var spawnOnTriggerCompName = SEntMan.ComponentFactory.CompName<SpawnOnTriggerComponent>();
        var spawnEntityTableOnTriggerCompName = SEntMan.ComponentFactory.CompName<SpawnEntityTableOnTriggerComponent>();

        CompName[] triggerCompNames =
        [
            SEntMan.ComponentFactory.CompName<TriggerOnUseComponent>(),
            SEntMan.ComponentFactory.CompName<TriggerOnActivateComponent>(),
        ];

        List<string> comps = new();
        List<string> triggers = new();

        using (Assert.EnterMultipleScope())
        {
            foreach (var proto in SProtoMan.EnumeratePrototypes<EntityPrototype>())
            {
                if (IgnoredSpawnOnUse.Contains(proto.ID))
                    continue;

                foreach (var comp in spawnOnUseCompNames)
                {
                    if (proto.HasComp(comp))
                        comps.Add(comp);
                }

                if (TryGetTriggers(proto, triggerCompNames, out var all, in triggers))
                {
                    if (proto.TryComp<SpawnOnTriggerComponent>(spawnOnTriggerCompName, out var spawnOnTrigger)
                        && (all || spawnOnTrigger.KeysIn.Overlaps(triggers)))
                        comps.Add(spawnOnTriggerCompName);

                    if (proto.TryComp<SpawnEntityTableOnTriggerComponent>(spawnEntityTableOnTriggerCompName, out var tableOnTrigger)
                        && (all || tableOnTrigger.KeysIn.Overlaps(triggers)))
                        comps.Add(spawnEntityTableOnTriggerCompName);

                    triggers.Clear();
                }

                Assert.That(comps.Count <= 1,
                    $"""
                    Prototype {proto.ID} has multiple SpawnOnUse type components [{string.Join(", ", comps)}], this may result in unintended behaviours.
                    If this is intentional, add the {proto.ID} to {nameof(IgnoredSpawnOnUse)} in {nameof(EntityPrototypeComponentsTest)}.
                    """);

                comps.Clear();
            }
        }
    }

    private bool TryGetTriggers(EntityPrototype proto, CompName[] names, out bool all, in List<string> triggers)
    {
        all = false;

        foreach (var name in names)
        {
            if (!proto.Components.TryGetValue(name, out var triggerReg))
                continue;

            if (triggerReg.Component is not BaseTriggerOnXComponent trigger)
            {
                Assert.Fail("TryGetTriggers was passed a non-trigger CompName");
                continue;
            }

            if (trigger.KeyOut != null)
                triggers.Add(trigger.KeyOut);
            else
                all = true;
        }

        return all || triggers.Count > 0;
    }
}
