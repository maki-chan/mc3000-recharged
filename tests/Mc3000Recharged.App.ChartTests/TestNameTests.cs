using System.Reflection;

namespace Mc3000Recharged.App.ChartTests;

public sealed class TestNameTests
{
    #region Constants

    /// <summary>Method, situation and result.</summary>
    private const int PartCount = 3;

    private const BindingFlags DeclaredMethods =
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    #endregion

    #region Public Methods

    [Fact]
    public void TestMethods_WholeAssembly_FollowNamingScheme()
    {
        // TheoryAttribute and all other test attributes are derived from FactAttribute.
        var tests = typeof(TestNameTests).Assembly.GetTypes()
            .SelectMany(type => type.GetMethods(DeclaredMethods))
            .Where(method => method.IsDefined(typeof(FactAttribute), inherit: true))
            .ToArray();
        var wrongNames = tests
            .Where(method => !FollowsScheme(method.Name))
            .Select(method => $"{method.DeclaringType?.FullName}.{method.Name}")
            .ToArray();

        // The search has to find at least this test, otherwise it is broken and the check would always pass.
        tests.Should().Contain(method => method.Name == nameof(TestMethods_WholeAssembly_FollowNamingScheme));
        wrongNames.Should().BeEmpty("these tests must be renamed to Method_Situation_Result: {0}", string.Join(", ", wrongNames));
    }

    #endregion

    #region Private Methods

    private static bool FollowsScheme(string name)
    {
        var parts = name.Split('_');

        return parts.Length == PartCount && parts.All(part => part.Length > 0 && (char.IsUpper(part[0]) || char.IsDigit(part[0])));
    }

    #endregion
}
