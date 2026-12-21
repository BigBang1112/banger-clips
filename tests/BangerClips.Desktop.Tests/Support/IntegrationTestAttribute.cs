namespace BangerClips.Desktop.Tests.Support;

/// <summary>
/// A test that runs the bundled FFmpeg as a separate process. Run these alone with
/// <c>--treenode-filter "/*/*/*/*[Category=Integration]"</c>.
/// </summary>
public sealed class IntegrationTestAttribute() : CategoryAttribute(Name)
{
    public const string Name = "Integration";
}
