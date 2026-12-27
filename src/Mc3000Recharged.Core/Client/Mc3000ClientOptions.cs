namespace Mc3000Recharged.Core.Client;

/// <summary>Timing of a client. The defaults suit a real charger, which answers within a few milliseconds.</summary>
public sealed record Mc3000ClientOptions
{
    #region Fields

    private static readonly TimeSpan DefaultResponseTimeout = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan DefaultPollInterval = TimeSpan.FromMilliseconds(250);

    #endregion

    #region Properties

    /// <summary>How long to wait for the answer to one request.</summary>
    public TimeSpan ResponseTimeout { get; init; } = DefaultResponseTimeout;

    /// <summary>Time between two polls. Each poll reads one slot, so every slot is read about once per second.</summary>
    public TimeSpan PollInterval { get; init; } = DefaultPollInterval;

    internal TimeProvider TimeProvider { get; init; } = TimeProvider.System;

    #endregion
}
