namespace BangerClips.Mcp.Tests.Support;

/// <summary>
/// A fast test of one type in the test process, without processes or pipes. Run these alone with
/// <c>--treenode-filter "/*/*/*/*[Category=Unit]"</c>.
/// </summary>
public sealed class UnitTestAttribute() : CategoryAttribute(Name)
{
    public const string Name = "Unit";
}
