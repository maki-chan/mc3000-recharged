using Mc3000Recharged.Core.Enums;

namespace Mc3000Recharged.Core.Client;

/// <summary>Timing of a client. The defaults suit a real charger, which answers within a few milliseconds.</summary>
public sealed record Mc3000ClientOptions
{
    #region Fields

    private static readonly TimeSpan DefaultResponseTimeout = TimeSpan.FromMilliseconds(500);

    private readonly TimeSpan? _pollInterval;

    #endregion

    #region Properties

    /// <summary>How long to wait for the answer to one request.</summary>
    public TimeSpan ResponseTimeout { get; init; } = DefaultResponseTimeout;

    /// <summary>How often the slots are polled while monitoring.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The polling rate is unknown.</exception>
    public PollingRate PollingRate
    {
        get;
        init
        {
            if (!Enum.IsDefined(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Unknown polling rate.");
            }

            field = value;
        }
    }

    /// <summary>Time between two polls. Only tests set it, so that nothing else can poll faster than the polling rates.</summary>
    internal TimeSpan PollInterval
    {
        get => _pollInterval ?? PollingRate.Interval;
        init => _pollInterval = value;
    }

    internal TimeProvider TimeProvider { get; init; } = TimeProvider.System;

    #endregion
}
