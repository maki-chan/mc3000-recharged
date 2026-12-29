using Mc3000Recharged.App.Enums;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.App.Charts;

/// <summary>
/// Keeps all readings of one slot in memory for the large chart. While a program is running, that needs about 7 MB per day at the
/// standard polling rate. It is changed by the thread of the user interface, and drawn by another one.
/// </summary>
internal sealed class SlotHistory
{
    #region Constants

    /// <summary>
    /// After a longer time without a reading, the curves have a gap, for example because the computer was sleeping. In seconds.
    /// </summary>
    private const double MaximumDistance = 60;

    /// <summary>
    /// How much longer than the time before the last reading that has to be. The simulated charger can run faster than the clock, so
    /// minutes between two readings may be normal.
    /// </summary>
    private const double MaximumDelay = 5;

    #endregion

    #region Fields

    private readonly ChunkedList<double> _times = new();
    private readonly Dictionary<Quantity, ValueSeries> _series = QuantityExtensions.Each.ToDictionary(quantity => quantity, _ => new ValueSeries());
    private DateTimeOffset _start;

    /// <summary>The time between the last two readings in seconds. Infinite before the second one.</summary>
    private double _distance = double.PositiveInfinity;

    private bool _isInterrupted;

    #endregion

    #region Events

    /// <summary>Raised by the thread that adds the readings.</summary>
    internal event EventHandler? Changed;

    #endregion

    #region Properties

    /// <summary>Has to be locked by every other thread while it reads the history.</summary>
    internal Lock Sync { get; } = new();

    internal int Count => _times.Count;

    /// <summary>The time of the latest reading, in seconds since the first one.</summary>
    internal double Latest => Count == 0 ? 0 : _times[Count - 1];

    /// <summary>The index of the row that marks the latest gap between two readings, or -1 if there is none.</summary>
    internal int LastGap { get; private set; } = -1;

    /// <summary>False if there was never a battery in the slot.</summary>
    internal bool HasValues { get; private set; }

    /// <summary>The unit that the charger was set to at the latest reading. The temperatures here are always in °C.</summary>
    internal TemperatureUnit TemperatureUnit { get; private set; }

    internal ValueSeries this[Quantity quantity] => _series[quantity];

    #endregion

    #region Internal Methods

    internal void Add(DateTimeOffset time, LiveData data, VoltageState voltage)
    {
        lock (Sync)
        {
            if (Count == 0)
            {
                _start = time;
            }

            var seconds = (time - _start).TotalSeconds;
            var distance = seconds - Latest;

            if (_isInterrupted || distance > Math.Max(MaximumDistance, _distance * MaximumDelay))
            {
                AddRow(Latest, _ => float.NaN);
                LastGap = Count - 1;
            }

            _isInterrupted = false;
            TemperatureUnit = data.TemperatureUnit;

            if (Count > 0)
            {
                _distance = distance;
            }

            AddRow(seconds, quantity => GetValue(quantity, data, voltage));
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Leaves a gap before the next reading, because nobody knows what happened in between.</summary>
    internal void Interrupt() => _isInterrupted = Count > 0;

    /// <summary>Returns the time of a reading, in seconds since the first one.</summary>
    internal double GetTime(int index) => _times[index];

    /// <summary>Returns the index of the first reading at or after the time, or the number of readings if there is none.</summary>
    internal int FindFirst(double seconds)
    {
        var low = 0;
        var high = Count;

        while (low < high)
        {
            var middle = low + ((high - low) / 2);

            if (_times[middle] < seconds)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        return low;
    }

    /// <summary>
    /// Summarizes the last readings, or returns an empty block if the last one has no value. The end of a curve would tremble if only a
    /// single reading decided about its height, because many of them are drawn at the same place.
    /// </summary>
    /// <param name="quantity">What to summarize.</param>
    /// <param name="last">The index of the last reading.</param>
    /// <param name="duration">The time before the last reading to include, in seconds.</param>
    internal ValueBlock SummarizeEnd(Quantity quantity, int last, double duration)
    {
        var series = _series[quantity];

        if (float.IsNaN(series[last]))
        {
            return series.Summarize(last, last);
        }

        var first = FindFirst(_times[last] - duration);

        return series.Summarize(LastGap < last ? Math.Max(first, LastGap + 1) : first, last);
    }

    /// <summary>
    /// Returns the reading that is closest to a time, exactly as the charger has sent it. The curve may be slightly different, because
    /// it is smoothed. Null in a gap, and before the first and after the latest reading.
    /// </summary>
    /// <param name="quantity">What to return.</param>
    /// <param name="seconds">The time since the first reading.</param>
    /// <param name="tolerance">How far away a reading may be if it is next to a gap or at one of the ends, in seconds.</param>
    internal float? GetValue(Quantity quantity, double seconds, double tolerance)
    {
        var series = _series[quantity];
        var next = FindFirst(seconds);
        var previous = next - 1;
        var hasPrevious = previous >= 0 && !float.IsNaN(series[previous]);
        var hasNext = next < Count && !float.IsNaN(series[next]);

        if (hasPrevious && hasNext)
        {
            return series[seconds - _times[previous] < _times[next] - seconds ? previous : next];
        }

        // The row of a gap has the same time as the reading before it.
        if (!hasPrevious && previous > 0 && !float.IsNaN(series[previous - 1]) && seconds - _times[previous - 1] <= tolerance)
        {
            return series[previous - 1];
        }

        if (hasPrevious && seconds - _times[previous] <= tolerance)
        {
            return series[previous];
        }

        return hasNext && _times[next] - seconds <= tolerance ? series[next] : null;
    }

    #endregion

    #region Private Methods

    private static float GetValue(Quantity quantity, LiveData data, VoltageState voltage)
    {
        const float milliPerUnit = 1000;

        // An empty slot has no values, and an old voltage must not look like a current one.
        if (voltage == VoltageState.NoBattery || (quantity == Quantity.Voltage && voltage != VoltageState.Live))
        {
            return float.NaN;
        }

        return quantity switch
        {
            Quantity.Voltage => data.VoltageMv / milliPerUnit,
            Quantity.Current => data.CurrentMa / milliPerUnit,
            Quantity.Capacity => (float)data.CapacityMah,
            Quantity.Temperature => (float)data.BatteryTemperatureC,
            _ => throw new ArgumentOutOfRangeException(nameof(quantity), quantity, "Not a single quantity."),
        };
    }

    private void AddRow(double seconds, Func<Quantity, float> getValue)
    {
        // As long as nothing changes, two readings are enough for a straight line. Otherwise, an idle charger would fill the memory.
        if (Count > 1 && _series.All(x => x.Value[Count - 1].Equals(getValue(x.Key)) && x.Value[Count - 2].Equals(getValue(x.Key))))
        {
            _times[Count - 1] = seconds;

            return;
        }

        _times.Add(seconds);

        foreach (var (quantity, series) in _series)
        {
            var value = getValue(quantity);
            series.Add(value);
            HasValues |= !float.IsNaN(value);
        }
    }

    #endregion
}
