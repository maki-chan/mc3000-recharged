namespace Mc3000Recharged.Core.Tests.Support;

/// <summary>
/// Checks the regions of a source file, see docs/coding-style.md. It only looks at the lines, so it cannot tell whether
/// a member is in the right region.
/// </summary>
internal static class RegionChecker
{
    #region Constants

    private const string RegionStart = "#region";
    private const string RegionEnd = "#endregion";
    private const string Comment = "//";

    #endregion

    #region Fields

    /// <summary>All allowed names in the required order.</summary>
    private static readonly string[] Names =
    [
        "Constants",
        "Fields",
        "Events",
        "Properties",
        "Constructors",
        "Public Methods",
        "Internal Methods",
        "Protected Methods",
        "Private Methods",
    ];

    private static readonly string[] Modifiers = ["public ", "internal ", "protected ", "private "];

    #endregion

    #region Internal Methods

    internal static IReadOnlyList<string> FindProblems(string source)
    {
        var problems = new List<string>();

        // The position of the last region for each indentation, because an extension block has its own regions.
        var lastPositions = new Dictionary<int, int>();
        var lines = source.Split('\n');
        var isOpen = false;
        var isEmpty = true;

        for (var index = 0; index < lines.Length; index++)
        {
            var line = lines[index].Trim();
            var indentation = lines[index].Length - lines[index].TrimStart().Length;

            if (line.StartsWith(RegionEnd, StringComparison.Ordinal))
            {
                ReportIf(!isOpen, "#endregion without #region");
                ReportIf(isOpen && isEmpty, "empty region");
                isOpen = false;
            }
            else if (line.StartsWith(RegionStart, StringComparison.Ordinal))
            {
                var name = line[RegionStart.Length..].Trim();
                var position = Array.IndexOf(Names, name);
                ReportIf(isOpen, "#region inside of another region");
                ReportIf(position < 0, $"unknown region '{name}'");
                ReportIf(position >= 0 && position <= lastPositions.GetValueOrDefault(indentation, -1), $"region '{name}' is out of order");
                lastPositions[indentation] = position;
                isOpen = true;
                isEmpty = true;
            }
            else if (line.Length > 0)
            {
                isEmpty &= line.StartsWith(Comment, StringComparison.Ordinal);
                ReportIf(!isOpen && indentation > 0 && Modifiers.Any(line.StartsWith), "member outside of a region");

                // A line with less indentation ends the type or extension block.
                foreach (var ended in lastPositions.Keys.Where(key => key > indentation).ToArray())
                {
                    lastPositions.Remove(ended);
                }
            }

            void ReportIf(bool condition, string problem)
            {
                if (condition)
                {
                    problems.Add($"line {index + 1}: {problem}");
                }
            }
        }

        if (isOpen)
        {
            problems.Add("#region without #endregion");
        }

        return problems;
    }

    #endregion
}
