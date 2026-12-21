using System.Collections.Concurrent;
using BangerClips.Web.Tests.Support;
using Microsoft.Playwright;

namespace BangerClips.Web.Tests.Integration;

[IntegrationTest]
public sealed class PublishedEditorTests
{
    [Test]
    [Arguments("/")]
    [Arguments("/BangerClips/")]
    public async Task PublishedShellLoads(string basePath, CancellationToken cancellationToken)
    {
        await using var site = await PublishedSite.StartAsync(basePath, crossOriginIsolated: false, cancellationToken);
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await TestBrowser.LaunchAsync(playwright);
        var page = await browser.NewPageAsync();
        var failedResponses = new ConcurrentQueue<string>();
        page.Response += (_, response) =>
        {
            if (!response.Ok)
            {
                failedResponses.Enqueue($"{response.Status} {response.Url}");
            }
        };

        await page.GotoAsync(site.Url.AbsoluteUri);
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "BangerClips" }))
            .ToBeVisibleAsync(new() { Timeout = TestBrowser.StartupTimeoutMilliseconds });

        var folderButton = page.GetByRole(AriaRole.Button, new() { Name = "Clean up folder" });
        await folderButton.ClickAsync();
        await Assertions.Expect(folderButton).ToHaveAttributeAsync("aria-pressed", "true");

        var trimButton = page.GetByRole(AriaRole.Button, new() { Name = "Trim video" });
        await trimButton.ClickAsync();
        await Assertions.Expect(trimButton).ToHaveAttributeAsync("aria-pressed", "true");
        await Assertions.Expect(page.GetByTestId("runtime")).ToContainTextAsync("single-threaded");

        await Assert.That(failedResponses).IsEmpty();
    }
}
