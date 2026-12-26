using Content.Server._Mono.Research.PointDiskPrinter.Components;
using Content.Server.Power.EntitySystems;
using Content.Server.Research.Disk;
using Content.Server.Research.Systems;
using Content.Shared._Mono.Research;
using Content.Shared.Cargo.Components;
using Content.Shared.Research.Components;
using Content.Shared.UserInterface;
using Robust.Server.Audio;
using Robust.Server.GameObjects;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._Mono.Research.PointDiskPrinter.Systems;

public sealed partial class PointDiskConsoleSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private AudioSystem _audio = default!;
    [Dependency] private ResearchSystem _research = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;
    [Dependency] private MetaDataSystem _metaData = default!;

    private static readonly EntProtoId DiskPrototype = "ResearchDisk";
    private const double DiskValuePerPoint = 0.2; // Matches the existing fixed-value disks.

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<PointDiskConsoleComponent, PointDiskConsolePrintDiskMessage>(OnPrintDisk);
        SubscribeLocalEvent<PointDiskConsoleComponent, ResearchServerPointsChangedEvent>(OnPointsChanged);
        SubscribeLocalEvent<PointDiskConsoleComponent, ResearchRegistrationChangedEvent>(OnRegistrationChanged);
        SubscribeLocalEvent<PointDiskConsoleComponent, BeforeActivatableUIOpenEvent>(OnBeforeUiOpen);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<PointDiskConsolePrintingComponent, PointDiskConsoleComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var printing, out _, out var xform))
        {
            if (printing.FinishTime > _timing.CurTime)
                continue;

            var points = printing.Points;
            var disk = Spawn(DiskPrototype, xform.Coordinates);
            Comp<ResearchDiskComponent>(disk).Points = points;
            Comp<StaticPriceComponent>(disk).Price = points * DiskValuePerPoint;
            _metaData.SetEntityName(disk, Loc.GetString("point-disk-printed-name", ("amount", points)));
            _metaData.SetEntityDescription(disk, Loc.GetString("point-disk-printed-description", ("amount", points)));

            RemComp(uid, printing);
            UpdateUserInterface(uid);
        }
    }

    private void OnPrintDisk(EntityUid uid, PointDiskConsoleComponent component, PointDiskConsolePrintDiskMessage args)
    {
        if (!PointDiskConsoleLimits.IsValidAmount(args.Points) ||
            !this.IsPowered(uid, EntityManager) ||
            HasComp<PointDiskConsolePrintingComponent>(uid) ||
            !_research.TryGetClientServer(uid, out var server, out var serverComp) ||
            serverComp.Points < args.Points)
        {
            return;
        }

        var printing = EnsureComp<PointDiskConsolePrintingComponent>(uid);
        printing.Points = args.Points;
        printing.FinishTime = _timing.CurTime + component.PrintDuration;

        _research.ModifyServerPoints(server.Value, -args.Points, serverComp);
        _audio.PlayPvs(component.PrintSound, uid);
        UpdateUserInterface(uid);
    }

    private void OnPointsChanged(EntityUid uid, PointDiskConsoleComponent component, ref ResearchServerPointsChangedEvent args)
    {
        UpdateUserInterface(uid);
    }

    private void OnRegistrationChanged(EntityUid uid, PointDiskConsoleComponent component, ref ResearchRegistrationChangedEvent args)
    {
        UpdateUserInterface(uid);
    }

    private void OnBeforeUiOpen(EntityUid uid, PointDiskConsoleComponent component, BeforeActivatableUIOpenEvent args)
    {
        UpdateUserInterface(uid);
    }

    private void UpdateUserInterface(EntityUid uid)
    {
        var points = _research.TryGetClientServer(uid, out _, out var server) ? server.Points : 0;
        var state = new PointDiskConsoleBoundUserInterfaceState(points, HasComp<PointDiskConsolePrintingComponent>(uid));
        _ui.SetUiState(uid, PointDiskConsoleUiKey.Key, state);
    }
}
