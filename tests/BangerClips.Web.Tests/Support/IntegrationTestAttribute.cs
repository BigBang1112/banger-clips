namespace BangerClips.Web.Tests.Support;

/// <summary>
/// A test of components working together, such as the published Blazor WebAssembly app running in Playwright against
/// a loopback server. Run these alone with <c>--treenode-filter "/*/*/*/*[Category=Integration]"</c>.
/// </summary>
public sealed class IntegrationTestAttribute() : CategoryAttribute(Name)
{
    public const string Name = "Integration";
}
