using System.Globalization;
using System.Text.RegularExpressions;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.App.Presets;

/// <summary>Holds the presets of the user and saves every change at once. Never changes anything in the charger.</summary>
internal sealed partial class PresetService
{
    #region Constants

    /// <summary>The number of the first copy, for example "Eneloop AA (2)".</summary>
    private const int FirstCopy = 2;

    private const string NameSeparator = ", ";

    #endregion

    #region Fields

    private readonly PresetStore _store;
    private readonly List<Preset> _presets = [];

    #endregion

    #region Events

    internal event EventHandler? Changed;

    #endregion

    #region Properties

    internal IReadOnlyList<Preset> Presets => _presets;

    /// <summary>True if the last change could not be saved. It applies until the app ends.</summary>
    internal bool HasSaveFailed { get; private set; }

    /// <summary>False if some of the saved presets could not be read.</summary>
    internal bool IsComplete => _store.IsComplete;

    /// <summary>True if a newer version of the app has saved the presets. Then, this one can neither show nor save any.</summary>
    internal bool IsFromNewerApp => _store.IsFromNewerApp;

    #endregion

    #region Constructors

    internal PresetService(PresetStore store)
    {
        _store = store;

        // Someone may have changed the file by hand, but the names have to be unique.
        foreach (var preset in store.Load())
        {
            _presets.Add(preset with { Name = CreateName(preset.Name) });
        }
    }

    #endregion

    #region Internal Methods

    /// <summary>Sorted like in a phone book, but with numbers in their natural order.</summary>
    internal static IComparer<string> GetNameOrder(CultureInfo culture)
    {
        return StringComparer.Create(culture, CompareOptions.IgnoreCase | CompareOptions.NumericOrdering);
    }

    internal IReadOnlyList<Preset> Sort(CultureInfo culture) => [.. _presets.OrderBy(preset => preset.Name, GetNameOrder(culture))];

    /// <summary>
    /// Returns the name of the preset with exactly these settings, or null if there is none. Several presets can have the same settings,
    /// then it returns all of their names.
    /// </summary>
    internal string? FindNames(SlotSettings settings, CultureInfo culture)
    {
        var names = Sort(culture).Where(preset => preset.Matches(settings)).Select(preset => preset.Name);

        return string.Join(NameSeparator, names) is { Length: > 0 } text ? text : null;
    }

    /// <summary>Returns what is wrong with a name, or null if it can be used.</summary>
    /// <param name="name">The name that the user has entered.</param>
    /// <param name="owner">The preset that may already have this name.</param>
    internal TextKey? CheckName(string name, Preset? owner = null)
    {
        var trimmed = name.Trim();

        if (trimmed.Length == 0)
        {
            return TextKey.PresetNameMissing;
        }

        return _presets.Any(preset => preset != owner && string.Equals(preset.Name, trimmed, StringComparison.OrdinalIgnoreCase))
            ? TextKey.PresetNameExists
            : null;
    }

    /// <summary>Returns the preset with this name, no matter whether it has capital letters.</summary>
    internal Preset? Find(string name) => _presets.Find(preset => string.Equals(preset.Name, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Returns the name, or the name with the next free number if there is already a preset with it. A number that the name already has is
    /// replaced, so that a copy of "Eneloop AA (2)" is called "Eneloop AA (3)".
    /// </summary>
    /// <param name="name">The wanted name.</param>
    /// <param name="reserved">More names that must not be used.</param>
    internal string CreateName(string name, IReadOnlyCollection<string>? reserved = null)
    {
        var result = name;
        var baseName = CopyNumber().Replace(name, "");

        for (var number = FirstCopy; IsTaken(result); number++)
        {
            var suffix = $" ({number})";
            result = baseName[..Math.Min(baseName.Length, Preset.MaximumNameLength - suffix.Length)].TrimEnd() + suffix;
        }

        return result;

        bool IsTaken(string text) => CheckName(text) is not null || reserved?.Contains(text, StringComparer.OrdinalIgnoreCase) == true;
    }

    internal void Add(Preset preset)
    {
        _presets.Add(preset);
        Save();
    }

    internal void Replace(Preset old, Preset preset)
    {
        _presets[_presets.IndexOf(old)] = preset;
        Save();
    }

    /// <summary>Adds or replaces several presets and saves them together.</summary>
    /// <param name="imports">Each new preset, and the one that it replaces, or null to add it.</param>
    internal void Import(IReadOnlyList<(Preset Preset, Preset? Replaced)> imports)
    {
        foreach (var (preset, replaced) in imports)
        {
            if (replaced is not null && _presets.IndexOf(replaced) is >= 0 and var index)
            {
                _presets[index] = preset;
            }
            else
            {
                _presets.Add(preset with { Name = CreateName(preset.Name) });
            }
        }

        Save();
    }

    /// <summary>True for a file in the folder of the app, where an export could overwrite something important.</summary>
    internal bool IsInAppFolder(string path) => _store.IsInAppFolder(path);

    internal void Remove(Preset preset)
    {
        _presets.Remove(preset);
        Save();
    }

    #endregion

    #region Private Methods

    /// <summary>One or more numbers in brackets at the end, but only if there is something before them.</summary>
    [GeneratedRegex(@"(?<=\S)(?:\s*\([0-9]+\))+$", RegexOptions.CultureInvariant)]
    private static partial Regex CopyNumber();

    private void Save()
    {
        HasSaveFailed = !_store.TrySave(_presets);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    #endregion
}
