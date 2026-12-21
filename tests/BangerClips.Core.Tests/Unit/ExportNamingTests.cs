using BangerClips.Core.Tests.Support;

namespace BangerClips.Core.Tests.Unit;

[UnitTest]
public sealed class ExportNamingTests
{
    [Test]
    [Arguments("clip.MP4", ".mp4")]
    [Arguments("clip.mov", ".mov")]
    [Arguments("clip.mkv", ".mkv")]
    [Arguments("clip.avi", ".mp4")]
    [Arguments("clip", ".mp4")]
    public async Task ContainerExtension_SourceName_KeepsKnownContainers(string sourceName, string expected)
    {
        // Act
        var extension = ExportNaming.ContainerExtension(sourceName);

        // Assert
        await Assert.That(extension).IsEqualTo(expected);
    }

    [Test]
    [Arguments("Ace run.mp4", "Ace run (trimmed).mp4")]
    [Arguments("replay.MOV", "replay (trimmed).mov")]
    [Arguments(".mp4", "clip (trimmed).mp4")]
    public async Task TrimmedFileName_SourceName_AddsSuffixBeforeExtension(string sourceName, string expected)
    {
        // Act
        var name = ExportNaming.TrimmedFileName(sourceName);

        // Assert
        await Assert.That(name).IsEqualTo(expected);
    }
}
