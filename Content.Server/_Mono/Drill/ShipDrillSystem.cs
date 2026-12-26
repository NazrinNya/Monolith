using System.Linq;
using System.Numerics;
using System.Transactions;
using Content.Server.Gatherable;
using Content.Server.Power.EntitySystems;
using Content.Shared.Decals;
using Content.Shared.Maps;
using Content.Shared.Whitelist;
using Robust.Server.Physics;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;

namespace Content.Server._Mono.Drill;

public partial class ShipDrillSystem : EntitySystem
{

    [Dependency] private EntityLookupSystem _look = default!;
    [Dependency] private SharedTransformSystem _xform = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private ITileDefinitionManager _tileDef = default!;
    [Dependency] private TileSystem _tile = default!;
    [Dependency] private SharedDecalSystem _decal = default!;
    [Dependency] private GatherableSystem _gather = default!;
    [Dependency] private EntityWhitelistSystem _whitelist = default!;

    private HashSet<EntityUid> _ents = new();
    private HashSet<TileRef> _nonEmptyTiles = new();
    private readonly List<(Vector2i GridIndices, Tile Tile)> _tileChanges = new();

    private float _updateCooldown = 0.2f;
    private float _updateTimer = 0f;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<SalvageableGridComponent, GridSplitEvent>(OnSalvageableGridSplit);
    }

    private void OnSalvageableGridSplit(EntityUid uid, SalvageableGridComponent component, ref GridSplitEvent args)
    {
        foreach (var grid in args.NewGrids)
            EnsureComp<SalvageableGridComponent>(grid);
    }

    public override void Update(float frameTime)
    {
        if (_updateTimer <_updateCooldown)
        {
            _updateTimer += frameTime;
            return;
        }
        _updateTimer -= _updateCooldown;

        var eQe = EntityQueryEnumerator<ShipDrillComponent, TransformComponent>();

        while (eQe.MoveNext(out var uid, out var comp, out var xform))
        {
            if (!this.IsPowered(uid, EntityManager))
                continue;

            var coords = _xform.GetMapCoordinates(uid, xform);
            var angle = _xform.GetWorldRotation(xform);
            var dGrid = xform.GridUid;

            if (!dGrid.HasValue)
                continue;

            var dVec = comp.DrillSize / 2;
            var tVec = new Vector2(0.25f, 0.25f);

            var worldBox = new Box2Rotated(
                new Box2(coords.Offset(-dVec + comp.DrillOffsets).Position, coords.Offset(dVec + comp.DrillOffsets).Position),
                angle,
                coords.Position);

            // I dont want to do this but RT lookups being so evil is fucking insane.
            // Apparently tile lookup is bigger than entity lookup for literally 0 reason.

            var tileWorldBox = new Box2Rotated(
                new Box2(coords.Offset(-dVec + tVec + comp.DrillOffsets).Position, coords.Offset(dVec - tVec + comp.DrillOffsets).Position),
                angle,
                coords.Position);

            var grids = new List<Entity<MapGridComponent>>();
            _map.FindGridsIntersecting(_xform.GetMapId(dGrid.Value), worldBox, ref grids);

            foreach (var grid in grids)
            {
                if (grid.Owner == dGrid || _whitelist.IsWhitelistFail(comp.GridWhitelist, grid.Owner))
                    continue;

                var tiles = _map.GetTilesIntersecting(grid.Owner, grid, tileWorldBox);
                _look.GetEntitiesIntersecting(grid.Owner, worldBox, _ents, LookupFlags.Static);

                foreach (var ent in _ents)
                {
                    var tileRef = _map.GetTileRef(grid.Owner, grid, Transform(ent).Coordinates);
                    _nonEmptyTiles.Add(tileRef);
                    comp.DrillType?.Drill(ent, uid, this, EntityManager);
                }

                foreach (var tileRef in tiles)
                {
                    if (_nonEmptyTiles.Contains(tileRef))
                        continue;

                    if (comp.TileWhitelist != null && !comp.TileWhitelist.Contains(_tileDef[tileRef.Tile.TypeId].ID))
                        continue;

                    _tileChanges.Add((tileRef.GridIndices, Tile.Empty));
                }

                _map.SetTiles(grid, _tileChanges);
                _tileChanges.Clear();

                _ents.Clear();
                _nonEmptyTiles.Clear();
            }
        }
    }
}
