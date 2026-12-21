using BangerClips.Desktop.Files;
using BangerClips.Desktop.Tests.Support;

namespace BangerClips.Desktop.Tests.Unit;

[UnitTest]
public sealed class FileStoresTests
{
    [Test]
    public async Task Grant_ExistingFile_IssuesRandomIdWithTypeAndSize()
    {
        // Arrange
        var grants = new FileGrants();

        // Act
        var first = grants.Grant(Fixtures.Sample);
        var second = grants.Grant(Fixtures.Sample);

        // Assert
        await Assert.That(first.Id).IsNotEqualTo(second.Id);
        await Assert.That(first.Name).IsEqualTo("sample.mp4");
        await Assert.That(first.ContentType).IsEqualTo("video/mp4");
        await Assert.That(first.Size).IsEqualTo(new FileInfo(Fixtures.Sample).Length);
        await Assert.That(grants.TryGet(first.Id, out var found)).IsTrue();
        await Assert.That(found).IsEqualTo(first);
    }

    [Test]
    public async Task Release_GrantedFile_ForgetsIt()
    {
        // Arrange
        var grants = new FileGrants();
        var file = grants.Grant(Fixtures.Sample);

        // Act
        grants.Release(file.Id);

        // Assert
        await Assert.That(grants.TryGet(file.Id, out _)).IsFalse();
    }

    [Test]
    public async Task Grant_MissingFile_ThrowsFileNotFoundException()
    {
        // Arrange
        var grants = new FileGrants();

        // Act & Assert
        await Assert.That(() => grants.Grant(Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".mp4")))
            .Throws<FileNotFoundException>();
    }

    [Test]
    public async Task Adopt_FinishedExport_MovesItUntilReleased()
    {
        // Arrange
        using var exports = new ExportStore();
        var source = Path.Combine(Path.GetTempPath(), $"bangerclips-test-{Guid.NewGuid():N}.mp4");
        await File.WriteAllTextAsync(source, "export");

        // Act
        var id = exports.Adopt(source);
        var kept = exports.TryGet(id, out var path);
        exports.Release(id);

        // Assert
        await Assert.That(kept).IsTrue();
        await Assert.That(File.Exists(source)).IsFalse();
        await Assert.That(Path.GetFileName(path)).IsEqualTo(Path.GetFileName(source));
        await Assert.That(File.Exists(path)).IsFalse();
        await Assert.That(exports.TryGet(id, out _)).IsFalse();
    }

    [Test]
    public async Task Dispose_WithExports_DeletesThem()
    {
        // Arrange
        var exports = new ExportStore();
        var source = Path.Combine(Path.GetTempPath(), $"bangerclips-test-{Guid.NewGuid():N}.mp4");
        await File.WriteAllTextAsync(source, "export");
        exports.TryGet(exports.Adopt(source), out var path);

        // Act
        exports.Dispose();

        // Assert
        await Assert.That(File.Exists(path)).IsFalse();
    }
}
