using System.Runtime.CompilerServices;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Exceptions;
using Mc3000Recharged.Core.Protocol;
using Mc3000Recharged.Core.Protocol.Layouts;
using Mc3000Recharged.Core.Transport;

namespace Mc3000Recharged.Core.Client;

/// <summary>
/// Talks to one charger. All members are thread-safe: requests are sent one at a time, and each one waits for
/// its answer.
/// </summary>
public sealed class Mc3000Client : IAsyncDisposable
{
    #region Constants

    /// <summary>Number of slots. Their indexes start at 0.</summary>
    public const int SlotCount = Frame.SlotCount;

    #endregion

    #region Fields

    private readonly IChargerTransport _transport;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private SystemInfo? _deviceInfo;

    #endregion

    #region Events

    /// <summary>Raised once when the connection is lost.</summary>
    public event EventHandler? Disconnected;

    #endregion

    #region Properties

    public bool IsConnected => _transport.IsConnected;

    /// <summary>Device information read while connecting.</summary>
    public SystemInfo DeviceInfo => _deviceInfo ?? throw new InvalidOperationException("The client is not connected yet.");

    internal Mc3000ClientOptions Options { get; }

    #endregion

    #region Constructors

    private Mc3000Client(IChargerTransport transport, Mc3000ClientOptions options)
    {
        _transport = transport;
        Options = options;
        _transport.Disconnected += OnTransportDisconnected;
    }

    #endregion

    #region Public Methods

    /// <summary>
    /// Checks that the device is an MC3000 and returns a client for it. The client owns the transport, which is
    /// also disposed if connecting fails.
    /// </summary>
    /// <exception cref="UnsupportedDeviceException">The device is not an MC3000.</exception>
    public static Task<Mc3000Client> ConnectAsync(
        ChargerTransport transport, Mc3000ClientOptions? options = null, CancellationToken cancellationToken = default)
    {
        return ConnectAsync((IChargerTransport)transport, options, cancellationToken);
    }

    public Task<LiveData> ReadLiveAsync(int slot, CancellationToken cancellationToken = default)
    {
        Frame.EnsureSlot(slot);

        return LockedAsync(() => ReadLiveCoreAsync(slot, cancellationToken), cancellationToken);
    }

    public Task<SlotSettingsReport> ReadSettingsAsync(int slot, CancellationToken cancellationToken = default)
    {
        Frame.EnsureSlot(slot);

        return LockedAsync(() => ReadSettingsCoreAsync(slot, cancellationToken), cancellationToken);
    }

    /// <summary>
    /// Reads the settings of a slot, changes and validates them, writes them, and reads them back. Nothing else is
    /// sent to the charger in between.
    /// </summary>
    /// <param name="slot">Zero-based slot index.</param>
    /// <param name="change">Returns the new settings for the current ones. Must not call this client.</param>
    /// <param name="cancellationToken">Has no effect once the write request is being sent.</param>
    /// <returns>The settings that the charger reports after the write.</returns>
    /// <exception cref="SettingsRejectedException">Nothing was written.</exception>
    /// <exception cref="SettingsNotVerifiedException">The write was sent, but its result is uncertain.</exception>
    public Task<SlotSettings> UpdateSettingsAsync(
        int slot, Func<SlotSettings, SlotSettings> change, CancellationToken cancellationToken = default)
    {
        Frame.EnsureSlot(slot);
        ArgumentNullException.ThrowIfNull(change);

        return LockedAsync(() => UpdateSettingsCoreAsync(slot, change, cancellationToken), cancellationToken);
    }

    /// <summary>
    /// Reads the settings of all slots and starts their programs if all of them are allowed. The charger does not check
    /// the voltages itself, and its settings can also be changed without this library. No answer to this command is
    /// documented, so use the live data to see whether the slots have started.
    /// </summary>
    /// <exception cref="StartRejectedException">
    /// Nothing was started, because a slot has settings that <see cref="SettingsValidator"/> does not allow. This includes
    /// battery types that cannot be written yet, because their settings cannot be checked reliably.
    /// </exception>
    public Task StartAllAsync(CancellationToken cancellationToken = default)
    {
        return LockedAsync(() => StartAllCoreAsync(cancellationToken), cancellationToken);
    }

    /// <summary>
    /// Stops the programs of all slots. No answer to this command is documented, so use the live data to see
    /// whether the slots have stopped.
    /// </summary>
    public Task StopAllAsync(CancellationToken cancellationToken = default)
    {
        return LockedAsync(() => SendOnlyAsync(PacketBuilder.StopAll(), cancellationToken), cancellationToken);
    }

    /// <summary>
    /// Polls the slots in turn until cancelled, with the polling rate of the options. Timeouts and damaged answers are part
    /// of the results; only a lost connection ends the sequence with an exception.
    /// </summary>
    /// <exception cref="ChargerDisconnectedException">The connection is lost.</exception>
    public IAsyncEnumerable<SlotReading> MonitorAsync(CancellationToken cancellationToken = default)
    {
        return MonitorAsync(Options.PollInterval, cancellationToken);
    }

    /// <summary>The same with another polling rate. To change the rate, cancel the sequence and begin a new one.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The polling rate is unknown.</exception>
    /// <exception cref="ChargerDisconnectedException">The connection is lost.</exception>
    public IAsyncEnumerable<SlotReading> MonitorAsync(PollingRate pollingRate, CancellationToken cancellationToken = default)
    {
        return MonitorAsync(pollingRate.Interval, cancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        _transport.Disconnected -= OnTransportDisconnected;
        await _transport.DisposeAsync().ConfigureAwait(false);
    }

    #endregion

    #region Internal Methods

    /// <summary>
    /// The same for any transport. Not public, because only a <see cref="ChargerTransport"/> is known to check
    /// every request.
    /// </summary>
    internal static async Task<Mc3000Client> ConnectAsync(
        IChargerTransport transport, Mc3000ClientOptions? options = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transport);
        var client = new Mc3000Client(transport, options ?? new Mc3000ClientOptions());

        try
        {
            client._deviceInfo = await client.ReadSystemAsync(cancellationToken).ConfigureAwait(false);

            return client.DeviceInfo.IsMc3000
                ? client
                : throw new UnsupportedDeviceException("The connected USB device is not a SkyRC MC3000.");
        }
        catch
        {
            await client.DisposeAsync().ConfigureAwait(false);

            throw;
        }
    }

    internal Task<SystemInfo> ReadSystemAsync(CancellationToken cancellationToken = default)
    {
        return LockedAsync(() => ReadSystemCoreAsync(cancellationToken), cancellationToken);
    }

    #endregion

    #region Private Methods

    private static Predicate<byte[]> IsAnswer(ChargerCommand command, int slot)
    {
        return response => response[ResponseLayout.Command] == (byte)command && response[ResponseLayout.Slot] == slot;
    }

    private async IAsyncEnumerable<SlotReading> MonitorAsync(
        TimeSpan interval, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(interval, Options.TimeProvider);
        var slot = 0;

        do
        {
            LiveData? data = null;
            ChargerException? error = null;

            try
            {
                data = await ReadLiveAsync(slot, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is ChargerTimeoutException or ProtocolException)
            {
                error = (ChargerException)exception;
            }

            yield return new SlotReading(Options.TimeProvider.GetUtcNow(), slot, data, error);
            slot = (slot + 1) % Frame.SlotCount;
        }
        while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false));
    }

    private async Task<SystemInfo> ReadSystemCoreAsync(CancellationToken cancellationToken)
    {
        var frame = await ExchangeAsync(
            PacketBuilder.ReadSystem(),
            response => response[ResponseLayout.Command] == (byte)ChargerCommand.ReadSystem,
            cancellationToken).ConfigureAwait(false);

        return PacketParser.ParseSystem(frame);
    }

    private async Task<LiveData> ReadLiveCoreAsync(int slot, CancellationToken cancellationToken)
    {
        var frame = await ExchangeAsync(
            PacketBuilder.ReadLive(slot), IsAnswer(ChargerCommand.ReadLive, slot), cancellationToken).ConfigureAwait(false);

        return PacketParser.ParseLive(frame);
    }

    private async Task<SlotSettingsReport> ReadSettingsCoreAsync(int slot, CancellationToken cancellationToken)
    {
        var frame = await ExchangeAsync(
            PacketBuilder.ReadSettings(slot), IsAnswer(ChargerCommand.ReadSettings, slot), cancellationToken).ConfigureAwait(false);

        return PacketParser.ParseSettings(frame);
    }

    private async Task<SlotSettings> UpdateSettingsCoreAsync(
        int slot, Func<SlotSettings, SlotSettings> change, CancellationToken cancellationToken)
    {
        if (!DeviceInfo.SupportsWriting)
        {
            throw new SettingsRejectedException(
                [$"Firmware {SystemInfo.MinimumWriteFirmware} or newer is required, the charger has {DeviceInfo.Firmware}."]);
        }

        var current = await ReadSettingsCoreAsync(slot, cancellationToken).ConfigureAwait(false);

        // The mode codes of these types are unclear, so the current settings cannot be changed reliably.
        if (!SettingsValidator.IsWritable(current.Settings.BatteryType))
        {
            throw new SettingsRejectedException(
                [$"Slot {slot + 1} is set to {current.Settings.BatteryType}, which is not supported yet."]);
        }

        var wanted = change(current.Settings);
        SettingsValidator.EnsureValid(wanted);

        if (wanted == current.Settings)
        {
            return wanted;
        }

        // Checked last, directly before writing.
        var live = await ReadLiveCoreAsync(slot, cancellationToken).ConfigureAwait(false);

        if (current.IsBusy || live.Status.IsWorking)
        {
            throw new SettingsRejectedException([$"Slot {slot + 1} is running a program."]);
        }

        cancellationToken.ThrowIfCancellationRequested();
        SlotSettings stored;

        try
        {
            await ExchangeAsync(
                PacketBuilder.WriteSettings(slot, wanted),
                response => response[ResponseLayout.Command] == Frame.WriteAcknowledge,
                CancellationToken.None).ConfigureAwait(false);
            stored = (await ReadSettingsCoreAsync(slot, CancellationToken.None).ConfigureAwait(false)).Settings;
        }
        catch (ChargerException exception)
        {
            throw new SettingsNotVerifiedException(
                $"It is unknown whether the settings of slot {slot + 1} were stored. {exception.Message}", exception)
            {
                Wanted = wanted,
            };
        }

        return stored == wanted
            ? stored
            : throw new SettingsNotVerifiedException($"Slot {slot + 1} reports other settings than those that were written.")
            {
                Wanted = wanted,
                Stored = stored,
            };
    }

    private async Task<bool> StartAllCoreAsync(CancellationToken cancellationToken)
    {
        var slots = new List<int>();
        var reasons = new List<string>();

        for (var slot = 0; slot < Frame.SlotCount; slot++)
        {
            var report = await ReadSettingsCoreAsync(slot, cancellationToken).ConfigureAwait(false);
            var errors = SettingsValidator.Validate(report.Settings);

            if (errors.Count > 0)
            {
                slots.Add(slot);
                reasons.Add($"Slot {slot + 1}: {string.Join(" ", errors)}");
            }
        }

        return slots.Count == 0
            ? await SendOnlyAsync(PacketBuilder.StartAll(), cancellationToken).ConfigureAwait(false)
            : throw new StartRejectedException(slots, reasons);
    }

    /// <summary>Always returns true, only so that it can run as a locked action.</summary>
    private async Task<bool> SendOnlyAsync(byte[] request, CancellationToken cancellationToken)
    {
        await _transport.SendAsync(request, cancellationToken).ConfigureAwait(false);

        return true;
    }

    /// <summary>
    /// Sends a request and waits for its answer. Reports that arrived earlier or belong to another request, for
    /// example a late answer to a request that already timed out, are dropped.
    /// </summary>
    private async Task<byte[]> ExchangeAsync(byte[] request, Predicate<byte[]> isAnswer, CancellationToken cancellationToken)
    {
        using var timeout = new CancellationTokenSource(Options.ResponseTimeout, Options.TimeProvider);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token, cancellationToken);

        try
        {
            _transport.DiscardPending();
            await _transport.SendAsync(request, linked.Token).ConfigureAwait(false);

            while (true)
            {
                var response = await _transport.ReceiveAsync(linked.Token).ConfigureAwait(false);

                if (response.Length == Frame.Length && isAnswer(response))
                {
                    return response;
                }
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new ChargerTimeoutException($"The charger did not answer {(ChargerCommand)request[RequestLayout.Command]} in time.");
        }
    }

    private async Task<T> LockedAsync<T>(Func<Task<T>> action, CancellationToken cancellationToken)
    {
        await _lock.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            return await action().ConfigureAwait(false);
        }
        finally
        {
            _lock.Release();
        }
    }

    private void OnTransportDisconnected(object? sender, EventArgs e) => Disconnected?.Invoke(this, EventArgs.Empty);

    #endregion
}
