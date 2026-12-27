using Mc3000Recharged.App.Enums;
using Mc3000Recharged.Core.Client;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Exceptions;

namespace Mc3000Recharged.App.Connection;

/// <summary>
/// Reads the slots until it is stopped, and reports each reading. Everything has to be called on the thread of the user
/// interface, which also raises the events.
/// </summary>
/// <param name="connector">Null if there is no charger to connect to.</param>
/// <param name="pollingRate">The rate to begin with.</param>
internal sealed class ChargerMonitor(IChargerConnector? connector, PollingRate pollingRate)
{
    #region Fields

    /// <summary>Stops polling with the current rate, so that it can go on with another one.</summary>
    private CancellationTokenSource? _polling;

    private DateTimeOffset? _firstTimestamp;

    #endregion

    #region Events

    /// <summary>The timestamps are in the time of the charger, which runs faster if a simulated charger does.</summary>
    internal event EventHandler<SlotReading>? ReadingReceived;

    internal event EventHandler? StateChanged;

    #endregion

    #region Properties

    internal ConnectionState State { get; private set; }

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

    #endregion

    #region Internal Methods

    /// <summary>Ends if there is no charger, if the connection is lost, or if it is cancelled.</summary>
    internal async Task RunAsync(CancellationToken cancellationToken)
    {
        if (connector is null)
        {
            return;
        }

        try
        {
            await using var client = await connector.ConnectAsync(cancellationToken);
            Firmware = client.DeviceInfo.Firmware;
            SetState(ConnectionState.Connected);

            while (!cancellationToken.IsCancellationRequested)
            {
                await PollAsync(client, cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The normal way to stop.
        }
        catch (ChargerException)
        {
            SetState(State == ConnectionState.Connected ? ConnectionState.Lost : ConnectionState.NotConnected);
        }
    }

    #endregion

    #region Private Methods

    private async Task PollAsync(Mc3000Client client, CancellationToken cancellationToken)
    {
        using var polling = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _polling = polling;

        try
        {
            await foreach (var reading in client.MonitorAsync(PollingRate, polling.Token))
            {
                ReadingReceived?.Invoke(this, reading with { Timestamp = GetChargerTime(reading.Timestamp) });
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

        return first + ((time - first) * (connector?.Speed ?? 1));
    }

    private void SetState(ConnectionState state)
    {
        State = state;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    #endregion
}
