using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Shared.Construction.Prototypes;

namespace Content.IntegrationTests.Tests.Construction;

public sealed class ConstructionActionValid : GameTest
{
    [Test]
    [RunOnSide(Side.Server)]
    public async Task ConstructionGraphEdgeValid()
    {
        using (Assert.EnterMultipleScope())
        {
            foreach (var graph in SProtoMan.EnumeratePrototypes<ConstructionGraphPrototype>())
            {
                foreach (var node in graph.Nodes.Values)
                {
                    foreach (var edge in node.Edges)
                    {
                        Assert.That(graph.Nodes.ContainsKey(edge.Target),
                            $"Invalid target \"{edge.Target}\" in edge on node \"{node.Name}\" of graph \"{graph.ID}\"\n");
                    }
                }
            }
        }
    }
}
