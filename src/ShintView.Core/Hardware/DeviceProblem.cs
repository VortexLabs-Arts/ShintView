namespace ShintView.Core.Hardware;

/// <summary>Reads the problem codes of the Device Manager.</summary>
public static class DeviceProblem
{
    private const int BeingRemoved = 21;
    private const int TurnedOffByTheUser = 22;
    private const int NoDriver = 28;
    private const int TurnedOffByTheBoard = 29;
    private const int ServiceTurnedOff = 32;
    private const int NotConnected = 45;
    private const int WindowsIsStopping = 46;
    private const int ReadyToBeUnplugged = 47;

    public static DeviceFault? FaultOf(int code) => code switch
    {
        <= 0 or BeingRemoved or TurnedOffByTheUser or TurnedOffByTheBoard or ServiceTurnedOff
            or NotConnected or WindowsIsStopping or ReadyToBeUnplugged => null,
        NoDriver => DeviceFault.NoDriver,
        _ => DeviceFault.Failing,
    };
}
