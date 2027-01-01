using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Recordings;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.App.Charts;

/// <summary>
/// Keeps the readings of one slot or of one recording in memory for the large chart. While a program is running, that needs about 5 MB
/// per day at the standard polling rate. To save memory, old readings can be thinned out: many readings in a row become one block,
/// which only knows their lowest, highest and average values. It is changed by the thread of the user interface, and drawn by another
/// one.
/// </summary>
internal sealed class SlotHistory(TimeOrigin origin)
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

    /// <summary>
    /// The number of chunks at the end that are never thinned out. The last one is not full, and the chart may still draw the end of the
    /// one before it.
    /// </summary>
    private const int CompleteChunks = 2;

    /// <summary>Only there because nothing can be divided by 0, in seconds.</summary>
    private const double MinimumBlockDuration = 0.001;

    private const float MilliPerUnit = 1000;

    /// <summary>A float would not be exact enough for the time of a long recording.</summary>
    private const double MillisecondsPerSecond = 1000;

    #endregion

    #region Fields

    private readonly List<TimeChunk> _times = [];
    private readonly Dictionary<Quantity, ValueSeries> _series = QuantityExtensions.Each.ToDictionary(quantity => quantity, _ => new ValueSeries());
    private long _timeBytes;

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

    /// <summary>The number of readings, including the ones that were thinned out.</summary>
    internal int Count { get; private set; }

    /// <summary>The memory for all readings.</summary>
    internal long Bytes => _timeBytes + _series.Values.Sum(series => series.Bytes);

    /// <summary>The time of the latest reading, in seconds since the origin.</summary>
    internal double Latest => Count == 0 ? 0 : GetTime(Count - 1);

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
            var seconds = origin.GetSeconds(time);
            var distance = seconds - Latest;

            if (_isInterrupted || distance > Math.Max(MaximumDistance, _distance * MaximumDelay))
            {
                AddGap();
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

    /// <summary>Adds a reading of a recording, which begins at 0 and already knows its gaps.</summary>
    /// <param name="reading">The reading.</param>
    /// <param name="temperatureUnit">The unit for the user. The reading itself is in °C.</param>
    internal void Add(RecordedReading reading, TemperatureUnit temperatureUnit)
    {
        lock (Sync)
        {
            if (reading.IsAfterGap && Count > 0)
            {
                AddGap();
            }

            TemperatureUnit = temperatureUnit;
            AddRow(reading.TimeMs / MillisecondsPerSecond, quantity => GetValue(quantity, reading));
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Called if the user has changed the unit of the charger. All values stay in °C.</summary>
    internal void ChangeTemperatureUnit(TemperatureUnit temperatureUnit)
    {
        if (TemperatureUnit != temperatureUnit)
        {
            TemperatureUnit = temperatureUnit;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Leaves a gap before the next reading, because nobody knows what happened in between.</summary>
    internal void Interrupt() => _isInterrupted = Count > 0;

    /// <summary>Returns the time of a reading, in seconds since the origin.</summary>
    internal double GetTime(int index) => _times[index >> TimeChunk.SizeBits][index & (TimeChunk.Size - 1)];

    /// <summary>Returns the index of the first reading at or after the time, or the number of readings if there is none.</summary>
    internal int FindFirst(double seconds)
    {
        var low = 0;
        var high = Count;

        while (low < high)
        {
            var middle = low + ((high - low) / 2);

            if (GetTime(middle) < seconds)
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

        var first = FindFirst(GetTime(last) - duration);

        return series.Summarize(LastGap < last ? Math.Max(first, LastGap + 1) : first, last);
    }

    /// <summary>
    /// Returns the reading that is closest to a time, exactly as the charger has sent it. The curve may be slightly different, because
    /// it is smoothed. If the reading was thinned out, this is the block that contains it. Empty in a gap, and before the first and after
    /// the latest reading.
    /// </summary>
    /// <param name="quantity">What to return.</param>
    /// <param name="seconds">The time since the origin.</param>
    /// <param name="tolerance">How far away a reading may be if it is next to a gap or at one of the ends, in seconds.</param>
    internal ValueBlock Find(Quantity quantity, double seconds, double tolerance)
    {
        if (FindIndex(_series[quantity], seconds, tolerance) is not { } index)
        {
            return default;
        }

        var level = _series[quantity].GetLevel(index);

        return _series[quantity].GetBlock(level, index >> level);
    }

    /// <summary>Returns how much time one block has at a position, in seconds. Null if the readings there were not thinned out.</summary>
    internal double? GetBlockDuration(double seconds)
    {
        if (Count == 0)
        {
            return null;
        }

        var index = Math.Min(FindFirst(seconds), Count - 1);
        var level = _times[index >> TimeChunk.SizeBits].Level;
        var first = index >> level << level;

        return level == 0 ? null : GetTime(first + (1 << level) - 1) - GetTime(first);
    }

    /// <summary>
    /// Thins out one chunk of readings to save memory. Returns false if nothing is left to thin out. The latest readings always stay
    /// complete.
    /// </summary>
    internal bool ThinOut()
    {
        lock (Sync)
        {
            var best = -1;
            var bestScore = double.NegativeInfinity;

            for (var index = 0; index < _times.Count - CompleteChunks; index++)
            {
                if (!_times[index].CanThinOut)
                {
                    continue;
                }

                // The older the readings are, the less anybody notices if short details are missing. So a chunk with a long gap is one of
                // the last, because the gap would disappear in a block.
                var age = Latest - _times[index][TimeChunk.Size - 1];
                var score = age / Math.Max(_times[index].NextDuration, MinimumBlockDuration);

                if (score > bestScore)
                {
                    (best, bestScore) = (index, score);
                }
            }

            if (best < 0)
            {
                return false;
            }

            _timeBytes -= _times[best].Bytes;
            _times[best].ThinOut();
            _timeBytes += _times[best].Bytes;

            foreach (var series in _series.Values)
            {
                series.ThinOut(best, _times[best].Level);
            }

            return true;
        }
    }

    #endregion

    #region Private Methods

    /// <summary>Returns the index of the reading that is closest to a time, or null if there is none.</summary>
    private int? FindIndex(ValueSeries series, double seconds, double tolerance)
    {
        var next = FindFirst(seconds);
        var previous = next - 1;
        var hasPrevious = previous >= 0 && !float.IsNaN(series[previous]);
        var hasNext = next < Count && !float.IsNaN(series[next]);

        if (hasPrevious && hasNext)
        {
            return seconds - GetTime(previous) < GetTime(next) - seconds ? previous : next;
        }

        // The row of a gap has the same time as the reading before it.
        if (!hasPrevious && previous > 0 && !float.IsNaN(series[previous - 1]) && seconds - GetTime(previous - 1) <= tolerance)
        {
            return previous - 1;
        }

        if (hasPrevious && seconds - GetTime(previous) <= tolerance)
        {
            return previous;
        }

        return hasNext && GetTime(next) - seconds <= tolerance ? next : null;
    }

    private void SetTime(int index, double seconds) => _times[index >> TimeChunk.SizeBits][index & (TimeChunk.Size - 1)] = seconds;

    /// <summary>Adds a row without values, where the curves are interrupted.</summary>
    private void AddGap()
    {
        AddRow(Latest, _ => float.NaN);
        LastGap = Count - 1;
    }

    private static float GetValue(Quantity quantity, RecordedReading reading)
    {
        return quantity switch
        {
            Quantity.Voltage => reading.VoltageMv / MilliPerUnit,
            Quantity.Current => reading.CurrentMa / MilliPerUnit,
            Quantity.Capacity => (float)reading.CapacityMah,
            Quantity.Temperature => (float)reading.BatteryTemperatureC,
            _ => throw new ArgumentOutOfRangeException(nameof(quantity), quantity, "Not a single quantity."),
        };
    }

    private static float GetValue(Quantity quantity, LiveData data, VoltageState voltage)
    {
        // An empty slot has no values, and an old voltage must not look like a current one.
        if (voltage == VoltageState.NoBattery || (quantity == Quantity.Voltage && voltage != VoltageState.Live))
        {
            return float.NaN;
        }

        return quantity switch
        {
            Quantity.Voltage => data.VoltageMv / MilliPerUnit,
            Quantity.Current => data.CurrentMa / MilliPerUnit,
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
            SetTime(Count - 1, seconds);

            return;
        }

        if (Count >> TimeChunk.SizeBits == _times.Count)
        {
            _times.Add(new TimeChunk());
            _timeBytes += _times[^1].Bytes;
        }

        Count++;
        SetTime(Count - 1, seconds);

        foreach (var (quantity, series) in _series)
        {
            var value = getValue(quantity);
            series.Add(value);
            HasValues |= !float.IsNaN(value);
        }
    }

    #endregion
}
