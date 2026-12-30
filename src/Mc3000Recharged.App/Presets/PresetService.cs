using System.Globalization;
using Mc3000Recharged.App.Enums;

namespace Mc3000Recharged.App.Presets;

/// <summary>Holds the presets of the user and saves every change at once. Never changes anything in the charger.</summary>
internal sealed class PresetService
{
    #region Constants

    /// <summary>The number of the first copy, for example "Eneloop AA (2)".</summary>
    private const int FirstCopy = 2;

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

    /// <summary>Returns the name, or the name with a number if there is already a preset with it.</summary>
    internal string CreateName(string name)
    {
        var result = name;

        for (var number = FirstCopy; CheckName(result) is not null; number++)
        {
            var suffix = $" ({number})";
            result = name[..Math.Min(name.Length, Preset.MaximumNameLength - suffix.Length)] + suffix;
        }

        return result;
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

    internal void Remove(Preset preset)
    {
        _presets.Remove(preset);
        Save();
    }

    #endregion

    #region Private Methods

    private void Save()
    {
        HasSaveFailed = !_store.TrySave(_presets);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    #endregion
}
