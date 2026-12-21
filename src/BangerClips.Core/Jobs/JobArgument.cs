namespace BangerClips.Core.Jobs;

/// <summary>
/// One command-line argument. Runners replace <see cref="JobArgumentKind.Input"/> and the output kinds with paths of
/// their own, so a job never names a location on the device.
/// </summary>
public readonly record struct JobArgument(JobArgumentKind Kind, string Value)
{
    public static JobArgument Literal(string value) => new(JobArgumentKind.Literal, value);

    public static JobArgument Input() => new(JobArgumentKind.Input, string.Empty);

    public static JobArgument TextOutput(string name) => new(JobArgumentKind.TextOutput, name);

    public static JobArgument FileOutput(string name) => new(JobArgumentKind.FileOutput, name);
}
