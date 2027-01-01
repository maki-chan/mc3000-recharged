using System.Globalization;
using System.Resources;
using Avalonia.Controls;
using Mc3000Recharged.App.Editing;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Extensions;
using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.App.Localization;

/// <summary>Supplies all texts of the user interface in the selected language. English replaces missing translations.</summary>
internal sealed class Localizer(AppLanguage language)
{
    #region Constants

    /// <summary>In XAML, a text is used as {DynamicResource Text.Settings}, for example.</summary>
    internal const string ResourcePrefix = "Text.";

    #endregion

    #region Fields

    /// <summary>The files Resources/Texts.resx and Resources/Texts.de.resx.</summary>
    internal static readonly ResourceManager Texts = new("Mc3000Recharged.App.Resources.Texts", typeof(Localizer).Assembly);

    #endregion

    #region Events

    internal event EventHandler? LanguageChanged;

    #endregion

    #region Properties

    /// <summary>Also decides on the format of numbers.</summary>
    internal CultureInfo Culture { get; private set; } = GetCulture(language);

    internal AppLanguage Language
    {
        get;
        set
        {
            if (field == value)
            {
                return;
            }

            field = value;
            Culture = GetCulture(value);
            LanguageChanged?.Invoke(this, EventArgs.Empty);
        }
    } = language;

    internal string this[TextKey key] => Texts.GetString(key.ToString(), Culture) ?? key.ToString();

    #endregion

    #region Internal Methods

    internal static CultureInfo GetCulture(AppLanguage language) => CultureInfo.GetCultureInfo(language == AppLanguage.German ? "de-DE" : "en-US");

    internal string Format(TextKey key, params object[] values) => string.Format(Culture, this[key], values);

    /// <summary>Returns the numbers of the slots, for example "1, 2 and 4".</summary>
    /// <param name="slots">Zero-based indexes, at least one.</param>
    internal string ListSlots(IReadOnlyList<int> slots)
    {
        var numbers = slots.Select(slot => (slot + 1).ToString(Culture)).ToArray();

        return numbers.Length > 1 ? Format(TextKey.ListEnd, string.Join(", ", numbers[..^1]), numbers[^1]) : numbers[0];
    }

    /// <summary>Returns the names of the slots, for example "Slot 3" or "Slots 1, 2 and 4".</summary>
    /// <param name="slots">Zero-based indexes, at least one.</param>
    internal string NameSlots(IReadOnlyList<int> slots) => Format(slots.Count > 1 ? TextKey.SlotList : TextKey.Slot, ListSlots(slots));

    /// <summary>Returns the most important settings in one line, for example "Eneloop, Charge 1.00 A".</summary>
    internal string Summarize(SlotSettings settings) => $"{settings.BatteryType.DisplayName}, {DescribeProgram(settings)}";

    /// <summary>Returns the program with its current, for example "Charge 1.00 A".</summary>
    internal string DescribeProgram(SlotSettings settings)
    {
        var current = settings.Program == SlotProgram.Discharge ? SlotSetting.DischargeCurrent : SlotSetting.ChargeCurrent;
        var format = current.GetFormat(settings.TemperatureUnit);
        var program = Format(settings.Program.Text, (int)settings.Mode);

        return $"{program} {format.FormatForReading(settings.Get(current), Culture)} {format.Unit}";
    }

    /// <summary>Returns a value with its unit, for example "1.00 A".</summary>
    internal string DescribeValue(int value, ValueFormat format) => $"{format.FormatForReading(value, Culture)} {format.Unit}".TrimEnd();

    /// <summary>Returns the lowest and the highest allowed value.</summary>
    internal string DescribeRange(AllowedRange range, ValueFormat format)
    {
        return Format(
            range.AllowsZero ? TextKey.RangeOrZero : TextKey.Range,
            format.FormatForReading(range.Minimum, Culture),
            format.FormatForReading(range.Maximum, Culture),
            format.Unit).TrimEnd();
    }

    internal string DescribeSteps(AllowedRange range, ValueFormat format)
    {
        return Format(TextKey.AllowedSteps, format.Format(range.Step, Culture), format.Unit);
    }

    /// <summary>Returns a number of presets, for example "3 presets".</summary>
    internal string CountPresets(int count) => count == 1 ? this[TextKey.OnePreset] : Format(TextKey.PresetCount, count);

    /// <summary>Creates resources with all texts, which XAML can use.</summary>
    internal ResourceDictionary CreateResources()
    {
        var resources = new ResourceDictionary();

        foreach (var key in Enum.GetValues<TextKey>())
        {
            resources.Add(ResourcePrefix + key, this[key]);
        }

        return resources;
    }

    #endregion
}
