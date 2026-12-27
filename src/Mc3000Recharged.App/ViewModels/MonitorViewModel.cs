using Mc3000Recharged.App.Connection;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Localization;
using Mc3000Recharged.App.Settings;
using Mc3000Recharged.Core.Client;

namespace Mc3000Recharged.App.ViewModels;

/// <summary>The live values of the four slots.</summary>
internal sealed class MonitorViewModel : ObservableObject
{
    #region Fields

    private readonly SettingsService _settings;
    private readonly ChargerMonitor _monitor;

    #endregion

    #region Properties

    public IReadOnlyList<SlotViewModel> Slots { get; }

    public IReadOnlyList<Choice> TimeRanges { get; }

    public Choice? SelectedTimeRange
    {
        get => TimeRanges.FirstOrDefault(choice => choice.IsSelected);
        set => value?.IsSelected = true;
    }

    /// <summary>True if there are values, even if the connection has been lost since then.</summary>
    public bool HasCharger => _monitor.State != ConnectionState.NotConnected;

    public bool IsConnected => _monitor.State == ConnectionState.Connected;

    #endregion

    #region Constructors

    internal MonitorViewModel(SettingsService settings, Localizer localizer, ChargerMonitor monitor)
    {
        _settings = settings;
        _monitor = monitor;
        Slots = [.. Enumerable.Range(0, Mc3000Client.SlotCount).Select(slot => new SlotViewModel(slot, localizer, settings.Current.TimeRange))];
        TimeRanges = [.. Enum.GetValues<TimeRange>().Select(range => new Choice(
            () => localizer[range.Text],
            () => settings.Current.TimeRange == range,
            () => settings.Change(current => current with { TimeRange = range })))];

        settings.Changed += (_, _) => Refresh();
        localizer.LanguageChanged += (_, _) => Refresh();
        monitor.StateChanged += (_, _) => RaiseAllChanged();
        monitor.ReadingReceived += (_, reading) => Slots[reading.Slot].Update(reading);
    }

    #endregion

    #region Private Methods

    private void Refresh()
    {
        foreach (var slot in Slots)
        {
            slot.TimeRange = _settings.Current.TimeRange;
            slot.Refresh();
        }

        foreach (var range in TimeRanges)
        {
            range.Refresh();
        }

        RaiseAllChanged();
    }

    #endregion
}
