namespace BangerClips.Core.Tests.Support;

/// <summary>
/// A fast test of one type in the test process. It may use temp files, but never starts processes, opens network
/// connections, or launches a browser. Run these alone with <c>--treenode-filter "/*/*/*/*[Category=Unit]"</c>.
/// </summary>
public sealed class UnitTestAttribute() : CategoryAttribute(Name)
{
    public const string Name = "Unit";
}
