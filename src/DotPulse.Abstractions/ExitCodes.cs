namespace DotPulse.Abstractions;

/// <summary>Application exit codes.</summary>
public static class ExitCodes
{
    public const int Success = 0;
    public const int GeneralError = 1;
    public const int ProcessNotFound = 2;
    public const int ProcessNotDotNet = 3;
    public const int PermissionDenied = 4;
    public const int DiagnosticsUnavailable = 5;
    public const int RecordingNotFound = 6;
    public const int UnsupportedRecordingVersion = 7;
    public const int InvalidConfiguration = 8;
    public const int InvalidArguments = 9;
    public const int ProcessExited = 10;
}
