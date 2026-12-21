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

    [Test]
    [Arguments("clip.webm", ".mkv")]
    [Arguments("clip.MOV", ".mov")]
    [Arguments("clip.avi", ".mp4")]
    public async Task EncodedContainerExtension_Source_KeepsItsContainerWhereH264Fits(string sourceName, string expected)
    {
        // Act & Assert
        await Assert.That(ExportNaming.EncodedContainerExtension(sourceName)).IsEqualTo(expected);
    }

    [Test]
    public async Task TrimmedFileName_OtherExtension_UsesIt()
    {
        // Act & Assert
        await Assert.That(ExportNaming.TrimmedFileName("clip.webm", ".mkv")).IsEqualTo("clip (trimmed).mkv");
    }

    [Test]
    [Arguments("Clips/Session 2/outro.mp4", "Clips/Session 2/outro (trimmed).mp4")]
    [Arguments("Clips/intro.mp4", "Clips/intro (trimmed).mp4")]
    [Arguments("intro.mp4", "intro (trimmed).mp4")]
    public async Task TrimmedRelativePath_NestedSource_KeepsItsFolders(string source, string expected)
    {
        // Act
        var path = ExportNaming.TrimmedRelativePath(source, ExportNaming.TrimmedFileName(source[(source.LastIndexOf('/') + 1)..]));

        // Assert
        await Assert.That(path).IsEqualTo(expected);
    }
}
