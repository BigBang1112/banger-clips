using System.Reflection;
using System.Text.RegularExpressions;
using BangerClips.Desktop.Tests.Support;

namespace BangerClips.Desktop.Tests.Unit;

/// <summary>Keeps unit and integration tests in their own namespaces and categories, and unit tests well named.</summary>
[UnitTest]
public sealed class DesktopTestConventionTests
{
    private static readonly Regex UnitTestName = new(
        "^[A-Z][A-Za-z0-9]*_[A-Z][A-Za-z0-9]*_[A-Z][A-Za-z0-9]*$", RegexOptions.None, TimeSpan.FromSeconds(1));

    private static IEnumerable<Type> TestClasses => typeof(DesktopTestConventionTests).Assembly.GetTypes()
        .Where(type => type.GetMethods().Any(method => method.IsDefined(typeof(TestAttribute))));

    [Test]
    public async Task TestClasses_InDesktopProject_CarryCategoryOfTheirNamespaceAndAreSealed()
    {
        // Arrange
        var classes = TestClasses.ToArray();

        // Act
        var misplaced = classes
            .Where(type => !type.IsSealed ||
                !(type.Namespace == "BangerClips.Desktop.Tests.Unit" && type.IsDefined(typeof(UnitTestAttribute)) ||
                    type.Namespace == "BangerClips.Desktop.Tests.Integration" && type.IsDefined(typeof(IntegrationTestAttribute))))
            .Select(type => type.FullName)
            .ToArray();

        // Assert
        await Assert.That(classes.Length).IsGreaterThan(0);
        await Assert.That(misplaced).IsEmpty();
    }

    [Test]
    public async Task UnitTestMethods_AllOfThem_FollowMethodScenarioExpectedResultNaming()
    {
        // Arrange
        var methods = TestClasses
            .Where(type => type.IsDefined(typeof(UnitTestAttribute)))
            .SelectMany(type => type.GetMethods().Where(method => method.IsDefined(typeof(TestAttribute))));

        // Act
        var misnamed = methods
            .Where(method => !UnitTestName.IsMatch(method.Name))
            .Select(method => $"{method.DeclaringType!.Name}.{method.Name}")
            .ToArray();

        // Assert
        await Assert.That(misnamed).IsEmpty();
    }
}
