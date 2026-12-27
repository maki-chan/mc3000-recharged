using Mc3000Recharged.Core.Tests.Support;

namespace Mc3000Recharged.Core.Tests;

/// <summary>Checks the source files of all projects, not only those of the library.</summary>
public sealed class RegionTests
{
    #region Constants

    private const string SolutionFile = "Mc3000Recharged.slnx";

    #endregion

    #region Fields

    private static readonly string[] SourceFolders = ["src", "tests"];
    private static readonly string[] BuildFolders = ["bin", "obj"];

    #endregion

    #region Public Methods

    [Fact]
    public void SourceFiles_WholeRepository_FollowRegionRules()
    {
        var root = FindRepository();
        var files = SourceFolders
            .SelectMany(folder => Directory.EnumerateFiles(Path.Combine(root, folder), "*.cs", SearchOption.AllDirectories))
            .Select(file => Path.GetRelativePath(root, file))
            .Where(file => !file.Split(Path.DirectorySeparatorChar).Any(BuildFolders.Contains))
            .ToArray();

        var problems = files
            .SelectMany(file => RegionChecker.FindProblems(File.ReadAllText(Path.Combine(root, file)))
                .Select(problem => $"{file}, {problem}"))
            .ToArray();

        // The search has to find files in both folders, otherwise it is broken and the check would always pass.
        SourceFolders.Should().AllSatisfy(
            folder => files.Should().Contain(file => file.StartsWith(folder, StringComparison.Ordinal)));
        problems.Should().BeEmpty("these places must be corrected:\n{0}", string.Join('\n', problems));
    }

    [Theory]
    [InlineData("    #region Methods\n    int A;\n    #endregion", "unknown region 'Methods'")]
    [InlineData("    #region Fields\n    int A;\n    #endregion\n    #region Constants\n    int B;\n    #endregion", "out of order")]
    [InlineData("    #region Fields\n    int A;\n    #endregion\n    #region Fields\n    int B;\n    #endregion", "out of order")]
    [InlineData("    #region Fields\n    // Nothing\n    #endregion", "empty region")]
    [InlineData("    #region Fields\n    int A;", "#region without #endregion")]
    [InlineData("    int A;\n    #endregion", "#endregion without #region")]
    [InlineData("    #region Fields\n    int A;\n    #region Events\n    int B;\n    #endregion", "inside of another region")]
    [InlineData("    private int A;", "member outside of a region")]
    public void FindProblems_WrongRegions_ReportsProblem(string source, string expected)
    {
        var problems = RegionChecker.FindProblems(source);

        problems.Should().ContainSingle().Which.Should().Contain(expected);
    }

    [Fact]
    public void FindProblems_SeveralTypesAndExtensionBlock_ChecksEachOnItsOwn()
    {
        const string constants = "    #region Constants\n    private const int A = 1;\n    #endregion\n";
        const string methods = "    #region Private Methods\n    private void B() { }\n    #endregion\n";
        const string extension =
            "    extension(int value)\n    {\n        #region Constants\n        private const int C = 1;\n        #endregion\n    }\n";
        const string source = "class First\n{\n" + methods + "}\n\nclass Second\n{\n" + constants + extension + "}\n";

        var problems = RegionChecker.FindProblems(source);

        problems.Should().BeEmpty();
    }

    #endregion

    #region Private Methods

    private static string FindRepository()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);

        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, SolutionFile)))
        {
            folder = folder.Parent;
        }

        folder.Should().NotBeNull();

        return folder.FullName;
    }

    #endregion
}
