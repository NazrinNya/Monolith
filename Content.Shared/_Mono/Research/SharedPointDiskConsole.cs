using Robust.Shared.Serialization;

namespace Content.Shared._Mono.Research;

public static class PointDiskConsoleLimits
{
    public const int MaxPoints = 150_000;

    public static bool IsValidAmount(int points) => points is > 0 and <= MaxPoints;
}

[Serializable, NetSerializable]
public enum PointDiskConsoleUiKey : byte
{
    Key
}

[Serializable, NetSerializable]
public sealed class PointDiskConsoleBoundUserInterfaceState(int serverPoints, bool isPrinting) : BoundUserInterfaceState
{
    public readonly int ServerPoints = serverPoints;
    public readonly bool IsPrinting = isPrinting;
}

[Serializable, NetSerializable]
public sealed class PointDiskConsolePrintDiskMessage(int points) : BoundUserInterfaceMessage
{
    public readonly int Points = points;
}
