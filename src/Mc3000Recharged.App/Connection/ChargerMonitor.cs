using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Exceptions;
using Mc3000Recharged.Core.Client;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Exceptions;
using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.App.Connection;

/// <summary>
/// Connects to the charger, reads the slots until it is stopped, and reports each reading. In between, it passes on requests to the
/// same connection. Everything has to be called on the thread of the user interface, which also raises the events.
/// </summary>
/// <param name="connector">Used again whenever there is no connection.</param>
/// <param name="pollingRate">The rate to begin with.</param>
internal sealed class ChargerMonitor(IChargerConnector connector, PollingRate pollingRate)
{
    #region Constants

    /// <summary>
    /// Five rounds through all slots. Without any answer, they take about 10 seconds at every polling rate, because each request
    /// waits 500 ms for its answer, which is longer than the time between two polls. A real charger hardly answered for 6 seconds
    /// when a program was started. This does not delay noticing an unplugged charger, because the USB connection itself fails then.
    /// </summary>
    private const int MaximumMissingAnswers = 5 * Mc3000Client.SlotCount;

    #endregion

    #region Fields

    private static readonly TimeSpan DefaultRetryInterval = TimeSpan.FromSeconds(2);

    /// <summary>Stops polling with the current rate, so that it can go on with another one.</summary>
    private CancellationTokenSource? _polling;

    /// <summary>Null without a connection.</summary>
    private Mc3000Client? _client;

    private DateTimeOffset? _firstTimestamp;

    /// <summary>How many answers in a row were missing or damaged.</summary>
    private int _missingAnswers;

    #endregion

    #region Events

    /// <summary>The timestamps are in the time of the charger, which runs faster if a simulated charger does.</summary>
    internal event EventHandler<SlotReading>? ReadingReceived;

    internal event EventHandler? StateChanged;

    /// <summary>
    /// Raised whenever the settings of a slot were read or written, no matter for which part of the app. They are null if nobody knows
    /// them after a failed attempt to write.
    /// </summary>
    internal event EventHandler<(int Slot, SlotSettings? Settings)>? SettingsReceived;

    #endregion

    #region Properties

    internal ConnectionState State { get; private set; }

    internal bool IsSimulated => connector.IsSimulated;

    /// <summary>
    /// False if the app may neither change the settings of this kind of charger nor start or stop it, whether it is connected or not.
    /// </summary>
    internal bool CanWrite => connector.Access == TransportAccess.ReadWrite;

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

    /// <exception cref="ChargerException">The settings could not be read.</exception>
    internal async Task<SlotSettings> ReadSettingsAsync(int slot)
    {
        var settings = (await GetClient().ReadSettingsAsync(slot)).Settings;
        SettingsReceived?.Invoke(this, (slot, settings));

        return settings;
    }

    /// <summary>Writes the settings if the slot still has the expected ones.</summary>
    /// <exception cref="SettingsChangedException">The slot has other settings than expected. Nothing was written.</exception>
    /// <exception cref="SettingsNotVerifiedException">The write was sent, but its result is uncertain.</exception>
    /// <exception cref="ChargerException">Nothing was written.</exception>
    internal async Task WriteSettingsAsync(int slot, SlotSettings expected, SlotSettings wanted)
    {
        var client = GetClient(CanWrite);
        SlotSettings? stored = null;

        try
        {
            stored = await client.UpdateSettingsAsync(slot, current => current == expected ? wanted : throw new SettingsChangedException());
        }
        finally
        {
            SettingsReceived?.Invoke(this, (slot, stored));
        }
    }

    /// <param name="expected">The settings that the user has last seen or written, by slot.</param>
    /// <exception cref="StartRejectedException">There is a problem with a slot. Nothing was started.</exception>
    /// <exception cref="StartNotConfirmedException">It is unknown whether the slots start.</exception>
    /// <exception cref="ChargerException">Nothing was started.</exception>
    internal async Task StartAllAsync(IReadOnlyDictionary<int, SlotSettings> expected)
    {
        await GetClient(CanWrite).StartAllAsync(expected);
    }

    /// <exception cref="StopRejectedException">No slot is running. Nothing was sent.</exception>
    /// <exception cref="ChargerException">It is unknown whether the charger has accepted the request.</exception>
    internal async Task StopAllAsync() => await GetClient(CanWrite).StopAllAsync();

    #endregion

    #region Private Methods

    private async Task ConnectAndPollAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var client = await connector.ConnectAsync(cancellationToken);
            _client = client;
            Firmware = client.DeviceInfo.Firmware;
            _missingAnswers = 0;
            SetState(ConnectionState.Connected);
            await PollUntilLostAsync(client, cancellationToken);

            // Before the client is disposed, so that the old values never look current while a broken connection is closed.
            _client = null;
            SetState(ConnectionState.Lost);
        }
        catch (ChargerException)
        {
            // There is no charger, or it cannot be used now. The state stays as it is until the next attempt succeeds.
        }
        finally
        {
            _client = null;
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

    private Mc3000Client GetClient() => _client ?? throw new ChargerDisconnectedException();

    /// <summary>The connection refuses forbidden commands as well. This only makes a mistake in the app visible at once.</summary>
    private Mc3000Client GetClient(bool isAllowed)
    {
        return isAllowed ? GetClient() : throw new InvalidOperationException("The app may not do this with this charger.");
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
