using System.Reflection;
using BangerClips.Web.Tests.Support;

namespace BangerClips.Web.Tests.Integration;

/// <summary>Keeps every browser integration test filterable by category and sealed in the Integration namespace.</summary>
[IntegrationTest]
public sealed class WebTestConventionTests
{
    private static IEnumerable<Type> TestClasses => typeof(WebTestConventionTests).Assembly.GetTypes()
        .Where(type => type.GetMethods().Any(method => method.IsDefined(typeof(TestAttribute))));

    [Test]
    public async Task TestClasses_InWebProject_CarryIntegrationTestCategoryAndAreSealed()
    {
        // Arrange
        var classes = TestClasses.ToArray();

        // Act
        var misplaced = classes
            .Where(type => type.Namespace != "BangerClips.Web.Tests.Integration" ||
                !type.IsDefined(typeof(IntegrationTestAttribute)) ||
                !type.IsSealed)
            .Select(type => type.FullName)
            .ToArray();

        // Assert
        await Assert.That(classes.Length).IsGreaterThan(0);
        await Assert.That(misplaced).IsEmpty();
    }
}
