using Microsoft.Playwright;

namespace BangerClips.Web.Tests.Support;

public static class TestBrowser
{
    // A cold Blazor WebAssembly start can outlast the default 5 s expect timeout, and so can loading the FFmpeg core.
    public const float StartupTimeoutMilliseconds = 30_000;
    public const float FfmpegTimeoutMilliseconds = 90_000;

    public static Task<IBrowser> LaunchAsync(IPlaywright playwright)
    {
        ArgumentNullException.ThrowIfNull(playwright);
        return playwright.Chromium.LaunchAsync(new() { Channel = Channel() });
    }

    // CI uses the Chromium build pinned by Playwright; local runs use the installed browser so no download is needed.
    private static string? Channel() =>
        Environment.GetEnvironmentVariable("BANGERCLIPS_BROWSER_CHANNEL") switch
        {
            "bundled" => null,
            { Length: > 0 } channel => channel,
            _ when !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("CI")) => null,
            _ => OperatingSystem.IsWindows() ? "msedge" : "chrome",
        };
}
