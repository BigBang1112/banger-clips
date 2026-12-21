using BangerClips.Core.Tests.Support;

namespace BangerClips.Core.Tests.Unit;

[UnitTest]
public sealed class ByteSizesTests
{
    [Test]
    [Arguments(512L, "512 bytes")]
    [Arguments(66_449L, "65 KiB")]
    [Arguments(4_024_327L, "3.8 MiB")]
    [Arguments(5_368_709_120L, "5.00 GiB")]
    public async Task Format_Bytes_UsesTheLargestFittingBinaryUnit(long bytes, string expected)
    {
        // Act & Assert
        await Assert.That(ByteSizes.Format(bytes)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("10", false, 10_000_000L)]
    [Arguments("10", true, 10_485_760L)]
    [Arguments("0.0000001", false, 1L)]
    [Arguments("9.5", true, 9_961_472L)]
    public async Task FromMegabytes_Amount_ConvertsToWholeBytes(string amount, bool binary, long expected)
    {
        // Act
        var bytes = ByteSizes.FromMegabytes(decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture), binary);

        // Assert
        await Assert.That(bytes).IsEqualTo(expected);
    }

    [Test]
    public async Task FromMegabytes_ZeroOrLess_ThrowsArgumentOutOfRangeException()
    {
        // Act & Assert
        await Assert.That(() => ByteSizes.FromMegabytes(0, binary: false)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => ByteSizes.FromMegabytes(-1, binary: true)).Throws<ArgumentOutOfRangeException>();
    }
}
