using System.Collections;
using System.Globalization;
using System.Text.RegularExpressions;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Localization;

namespace Mc3000Recharged.App.Tests;

public sealed class TextTests
{
    #region Constants

    private const string SolutionFile = "Mc3000Recharged.slnx";

    #endregion

    #region Public Methods

    [Theory]
    [InlineData("")]
    [InlineData("de")]
    public void Texts_EachLanguage_AreComplete(string culture)
    {
        var texts = ReadTexts(culture);

        texts.Keys.Should().BeEquivalentTo(Enum.GetNames<TextKey>());
        texts.Values.Should().NotContain(text => string.IsNullOrWhiteSpace(text));
    }

    [Fact]
    public void Texts_German_HaveSamePlaceholdersAsEnglish()
    {
        var english = ReadTexts("");
        var german = ReadTexts("de");

        var differences = english.Where(text => !FindPlaceholders(text.Value).SetEquals(FindPlaceholders(german[text.Key])));

        differences.Should().BeEmpty();
    }

    [Fact]
    public void Texts_UsedInXaml_Exist()
    {
        var files = Directory.GetFiles(Path.Combine(FindRepository(), "src", "Mc3000Recharged.App", "Views"), "*.axaml");

        var keys = files
            .SelectMany(file => Regex.Matches(File.ReadAllText(file), @"Resource " + Regex.Escape(Localizer.ResourcePrefix) + @"(\w+)"))
            .Select(match => match.Groups[1].Value)
            .ToArray();

        // The search has to find something, otherwise it is broken and the check would always pass.
        keys.Should().Contain(nameof(TextKey.Settings));
        keys.Should().BeSubsetOf(Enum.GetNames<TextKey>());
    }

    #endregion

    #region Private Methods

    private static Dictionary<string, string?> ReadTexts(string culture)
    {
        // Without the parents, so that English does not hide a missing translation.
        var texts = Localizer.Texts.GetResourceSet(CultureInfo.GetCultureInfo(culture), createIfNotExists: true, tryParents: false);

        return texts?.Cast<DictionaryEntry>().ToDictionary(entry => (string)entry.Key, entry => (string?)entry.Value) ?? [];
    }

    private static HashSet<string> FindPlaceholders(string? text)
    {
        return [.. Regex.Matches(text ?? "", @"\{\d+").Select(match => match.Value)];
    }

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
