using Mc3000Recharged.App.Charts;
using Mc3000Recharged.App.Exceptions;
using Mc3000Recharged.Core.Enums;

namespace Mc3000Recharged.App.Recordings;

/// <summary>The readings of a recording for a chart. They are only in memory while the chart shows them, and go on if the slot is running.</summary>
internal sealed class RecordingCurves
{
    #region Fields

    /// <summary>The readings that have arrived while the file was being read. Some of them may be in the file as well.</summary>
    private readonly List<RecordedReading> _waiting = [];

    private readonly long _id;
    private TemperatureUnit _temperatureUnit;
    private long _latestMs = -1;

    #endregion

    #region Properties

    /// <summary>Null until the file was read.</summary>
    internal SlotHistory? History { get; private set; }

    /// <summary>True if the file could not be read.</summary>
    internal bool HasFailed { get; private set; }

    #endregion

    #region Constructors

    /// <param name="id">The number of the recording.</param>
    /// <param name="temperatureUnit">The unit for the user.</param>
    internal RecordingCurves(long id, TemperatureUnit temperatureUnit)
    {
        _id = id;
        _temperatureUnit = temperatureUnit;
    }

    #endregion

    #region Internal Methods

    /// <summary>Reads the file in the background.</summary>
    internal async Task LoadAsync(Recorder recorder)
    {
        try
        {
            var readings = await recorder.LoadReadingsAsync(_id);

            var unit = _temperatureUnit;

            // A long recording has hundreds of thousands of readings.
            var history = await Task.Run(() => Create(readings, unit));
            _latestMs = readings.Count > 0 ? readings[^1].TimeMs : -1;
            history.ChangeTemperatureUnit(_temperatureUnit);
            History = history;
            _waiting.ForEach(Add);
        }
        catch (RecordingException)
        {
            HasFailed = true;
        }

        _waiting.Clear();
    }

    /// <summary>Adds the latest reading of a running slot.</summary>
    internal void Add(RecordedReading reading)
    {
        if (History is null)
        {
            if (!HasFailed)
            {
                _waiting.Add(reading);
            }
        }
        else if (reading.TimeMs > _latestMs)
        {
            _latestMs = reading.TimeMs;
            History.Add(reading, _temperatureUnit);
        }
    }

    internal void ChangeTemperatureUnit(TemperatureUnit unit)
    {
        _temperatureUnit = unit;
        History?.ChangeTemperatureUnit(unit);
    }

    #endregion

    #region Private Methods

    private static SlotHistory Create(IReadOnlyList<RecordedReading> readings, TemperatureUnit unit)
    {
        var history = new SlotHistory(new TimeOrigin());

        foreach (var reading in readings)
        {
            history.Add(reading, unit);
        }

        return history;
    }

    #endregion
}
