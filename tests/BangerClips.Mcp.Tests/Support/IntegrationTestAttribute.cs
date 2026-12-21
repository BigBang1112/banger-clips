namespace BangerClips.Mcp.Tests.Support;

/// <summary>
/// A test that starts the companion as a separate process and talks to it over stdio and a named pipe. Run these
/// alone with <c>--treenode-filter "/*/*/*/*[Category=Integration]"</c>.
/// </summary>
public sealed class IntegrationTestAttribute() : CategoryAttribute(Name)
{
    public const string Name = "Integration";
}
