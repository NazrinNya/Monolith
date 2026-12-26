using System.Linq;
using Content.Server.Construction;
using Content.Server.Construction.Components;
using Content.Shared.Construction.Steps;

namespace Content.Server._Mono.Drill;

public sealed partial class ShipDrillSystem
{
    [Dependency] private readonly ConstructionSystem _construction = default!;

    public void DrillDeconstructible(EntityUid uid)
    {
        if (EntityManager.IsQueuedForDeletion(uid) || !TryComp<ConstructionComponent>(uid, out var construction) ||
            construction.DeconstructionNode is not {} target || construction.EdgeIndex != null ||
            _construction.GetCurrentGraph(uid, construction) is not {} graph || !graph.Nodes.ContainsKey(target) ||
            _construction.GetCurrentNode(uid, construction) is not {} node ||
            graph.Path(node.Name, target) is not { Length: > 0 } path || node.GetEdge(path[0].Name) is not {} edge)
            return;

        foreach (var step in edge.Steps)
        {
            _construction.PerformActions(uid, null, step.Completed);
            if (construction.Deleted || EntityManager.IsQueuedForDeletion(uid))
                return;
        }

        _construction.PerformActions(uid, null, edge.Completed);
        if (!construction.Deleted && !EntityManager.IsQueuedForDeletion(uid))
            _construction.ChangeNode(uid, null, edge.Target, construction: construction);
    }
}
