namespace ShintView.Core.Hardware;

public enum DriveHealth
{
    Unknown,
    Good,
    Errors,
    FailurePredicted,
}

public static class DriveStatus
{
    private const int Fine = 2;
    private const int PredictiveFailure = 5;
    private const int Error = 6;
    private const int NonRecoverableError = 7;
    private const int FailedMedia = 0xD004;
    private const int IoError = 0xD007;

    public static DriveHealth Of(int? health, IReadOnlyCollection<int> states) =>
        states.Contains(PredictiveFailure) ? DriveHealth.FailurePredicted
        : health is 1 or 2 || states.Any(state => state is Error or NonRecoverableError or FailedMedia or IoError) ? DriveHealth.Errors
        : health == 0 && states.All(state => state == Fine) ? DriveHealth.Good
        : DriveHealth.Unknown;
}
