using Mc3000Recharged.App.Enums;
using Mc3000Recharged.Core.Client;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Exceptions;

namespace Mc3000Recharged.App.Connection;

/// <summary>
/// Connects to the charger, reads the slots until it is stopped, and reports each reading. Everything has to be called on the
/// thread of the user interface, which also raises the events.
/// </summary>
/// <param name="connector">Used again whenever there is no connection.</param>
/// <param name="pollingRate">The rate to begin with.</param>
internal sealed class ChargerMonitor(IChargerConnector connector, PollingRate pollingRate)
{
    #region Constants

    /// <summary>
    /// Two rounds through all slots. A charger that is connected but no longer answers must not look as if its values were
    /// current.
    /// </summary>
    private const int MaximumMissingAnswers = 2 * Mc3000Client.SlotCount;

    #endregion

    #region Fields

    private static readonly TimeSpan DefaultRetryInterval = TimeSpan.FromSeconds(2);

    /// <summary>Stops polling with the current rate, so that it can go on with another one.</summary>
    private CancellationTokenSource? _polling;

    private DateTimeOffset? _firstTimestamp;

    /// <summary>How many answers in a row were missing or damaged.</summary>
    private int _missingAnswers;

    #endregion

    #region Events

    /// <summary>The timestamps are in the time of the charger, which runs faster if a simulated charger does.</summary>
    internal event EventHandler<SlotReading>? ReadingReceived;

    internal event EventHandler? StateChanged;

    #endregion

    #region Properties

    internal ConnectionState State { get; private set; }

    internal bool IsSimulated => connector.IsSimulated;

    /// <summary>Known as soon as the charger was connected once.</summary>
    internal Version? Firmware { get; private set; }

    internal PollingRate PollingRate
    {
        get;
        set
        {
            if (field == value)
            {
                return;
            }

            field = value;
            _polling?.Cancel();
        }
    } = pollingRate;

    /// <summary>Time between two attempts to connect. Only tests set it.</summary>
    internal TimeSpan RetryInterval { get; init; } = DefaultRetryInterval;

    #endregion

    #region Internal Methods

    /// <summary>Ends only if it is cancelled. Without a charger, or if the connection is lost, it keeps trying to connect.</summary>
    internal async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (true)
            {
                await ConnectAndPollAsync(cancellationToken);
                await Task.Delay(RetryInterval, cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The normal way to stop.
        }
    }

    #endregion

    #region Private Methods

    private async Task ConnectAndPollAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var client = await connector.ConnectAsync(cancellationToken);
            Firmware = client.DeviceInfo.Firmware;
            _missingAnswers = 0;
            SetState(ConnectionState.Connected);
            await PollUntilLostAsync(client, cancellationToken);

            // Before the client is disposed, so that the old values never look current while a broken connection is closed.
            SetState(ConnectionState.Lost);
        }
        catch (ChargerException)
        {
            // There is no charger, or it cannot be used now. The state stays as it is until the next attempt succeeds.
        }
    }

    private async Task PollUntilLostAsync(Mc3000Client client, CancellationToken cancellationToken)
    {
        try
        {
            while (_missingAnswers < MaximumMissingAnswers)
            {
                await PollAsync(client, cancellationToken);
            }
        }
        catch (ChargerDisconnectedException)
        {
            // The charger was unplugged or switched off.
        }
    }

    /// <summary>Ends if the polling rate has changed or if too many answers are missing.</summary>
    private async Task PollAsync(Mc3000Client client, CancellationToken cancellationToken)
    {
        using var polling = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _polling = polling;

        try
        {
            await foreach (var reading in client.MonitorAsync(PollingRate, polling.Token))
            {
                ReadingReceived?.Invoke(this, reading with { Timestamp = GetChargerTime(reading.Timestamp) });
                _missingAnswers = reading.Data is null ? _missingAnswers + 1 : 0;

                if (_missingAnswers >= MaximumMissingAnswers)
                {
                    return;
                }
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // Only the polling rate has changed.
        }
        finally
        {
            _polling = null;
        }
    }

    private DateTimeOffset GetChargerTime(DateTimeOffset time)
    {
        var first = _firstTimestamp ??= time;

        return first + ((time - first) * connector.Speed);
    }

    private void SetState(ConnectionState state)
    {
        State = state;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    #endregion
}
