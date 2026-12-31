namespace Mc3000Recharged.App.ChartTests.Support;

/// <summary>A clock that only goes on when a test says so.</summary>
internal sealed class TestClock : TimeProvider
{
    #region Fields

    private long _timestamp;

    #endregion

    #region Properties

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    #endregion

    #region Public Methods

    public override long GetTimestamp() => _timestamp;

    #endregion

    #region Internal Methods

    internal void Advance(double seconds) => _timestamp += TimeSpan.FromSeconds(seconds).Ticks;

    #endregion
}
