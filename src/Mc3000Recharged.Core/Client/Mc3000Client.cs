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

    /// <summary>
    /// A larger difference between two readings of a slot can also mean that the charger has another unit now. A temperature that is
    /// read in the wrong unit is wrong by at least 13 °C, because the charger never reports less than -10 °C.
    /// </summary>
    private const decimal PlausibleDifferenceC = 5;

    #endregion

    #region Fields

    /// <summary>How long the client relies on the temperature unit. Someone can change it at the charger at any time.</summary>
    private static readonly TimeSpan TemperatureUnitLifetime = TimeSpan.FromSeconds(1);

    private readonly IChargerTransport _transport;
    private readonly SemaphoreSlim _lock = new(1, 1);

    /// <summary>The latest reading of each slot. Null if there is none yet.</summary>
    private readonly LiveData?[] _lastLive = new LiveData?[Frame.SlotCount];

    private SystemInfo? _deviceInfo;
    private TemperatureUnit _temperatureUnit;

    /// <summary>When the charger last reported its temperature unit.</summary>
    private long _unitReadAt;

    /// <summary>When the last command to start was sent. Null if a command to stop was sent afterwards.</summary>
    private long? _startSentAt;

    #endregion

    #region Events

    /// <summary>Raised once when the connection is lost.</summary>
    public event EventHandler? Disconnected;

    #endregion

    #region Properties

    /// <summary>
    /// How long the slots may take to report that they have started or stopped. A real charger hardly answered for 6 seconds when
    /// a program was started, and then every slot needs time to answer.
    /// </summary>
    public static TimeSpan ConfirmationTime { get; } = TimeSpan.FromSeconds(10);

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

    /// <summary>
    /// Reads the current measurements of a slot. The charger does not send the unit of the temperatures together with them. If they jump
    /// as if someone had changed it at the charger, the unit is read again before they are returned.
    /// </summary>
    public Task<LiveData> ReadLiveAsync(int slot, CancellationToken cancellationToken = default)
    {
        Frame.EnsureSlot(slot);

        return LockedAsync(() => ReadLiveWithUnitAsync(slot, cancellationToken), cancellationToken);
    }

    public Task<SlotSettingsReport> ReadSettingsAsync(int slot, CancellationToken cancellationToken = default)
    {
        Frame.EnsureSlot(slot);

        return LockedAsync(() => ReadSettingsCoreAsync(slot, cancellationToken), cancellationToken);
    }

    /// <summary>
    /// Reads the settings of a slot, changes and validates them, writes them, and reads them back. Nothing else is
    /// sent to the charger in between. The cut temperature is in the unit that the charger is set to.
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
    /// Checks all slots and starts their programs if there is no problem with any of them. The charger does not check the
    /// voltages itself, and its settings can also be changed without this library: opening its program menu can replace
    /// settings that were written by USB. The charger does not answer this command, and hardly any other request for about 6
    /// seconds afterwards. Use the live data to see whether the slots have started. The command is never repeated.
    /// </summary>
    /// <param name="expected">
    /// The settings that the user has last seen or written, by zero-based slot index. A slot with a battery only starts with
    /// exactly these settings. If a slot is missing here, its settings are only compared with the limits.
    /// </param>
    /// <param name="cancellationToken">Cancels the checks. Nothing is started then.</param>
    /// <exception cref="StartRejectedException">
    /// Nothing was started, because no slot with a battery is ready, or because a slot reports an error, has settings that
    /// <see cref="SettingsValidator"/> does not allow, or has other settings than expected. Battery types that cannot be written
    /// yet are never allowed, because their settings cannot be checked reliably.
    /// </exception>
    /// <exception cref="StartNotConfirmedException">The charger did not accept the command in time. The slots may start nevertheless.</exception>
    public Task StartAllAsync(IReadOnlyDictionary<int, SlotSettings> expected, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(expected);

        // The caller may change its own collection while the slots are being checked.
        var copy = new Dictionary<int, SlotSettings>(expected);

        return LockedAsync(() => StartAllCoreAsync(copy, cancellationToken), cancellationToken);
    }

    /// <summary>
    /// Stops the programs of all slots. If a slot does not answer, it may be running, so the command is sent anyway. The
    /// charger does not answer this command, so use the live data to see whether the slots have stopped. The command is never
    /// repeated, because a second one would open the setup menu if the first one has worked. During the
    /// <see cref="ConfirmationTime"/> after a start, it is sent without checking the slots, because they may not report yet that
    /// they are running. Being able to stop is more important than avoiding the setup menu.
    /// </summary>
    /// <exception cref="StopRejectedException">Nothing was sent, because no slot is running.</exception>
    /// <exception cref="ChargerTimeoutException">The charger did not accept the command in time. The slots may still be running.</exception>
    public Task StopAllAsync(CancellationToken cancellationToken = default)
    {
        return LockedAsync(() => StopAllCoreAsync(cancellationToken), cancellationToken);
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

    /// <exception cref="StartRejectedException">There is at least one problem.</exception>
    private static void EnsureNoProblem(StartRejectionReason reason, IEnumerable<(int Slot, string Detail)> problems)
    {
        var found = problems.ToArray();

        if (found.Length > 0)
        {
            throw new StartRejectedException(
                reason, [.. found.Select(problem => problem.Slot)], [.. found.Select(problem => problem.Detail)]);
        }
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

        var info = PacketParser.ParseSystem(frame);
        SetTemperatureUnit(info.TemperatureUnit);

        return info;
    }

    /// <summary>
    /// The live data do not name their unit, so it is read again from time to time. If this fails, there is no live data either,
    /// because a temperature in the wrong unit would look like a real one.
    /// </summary>
    private async Task<LiveData> ReadLiveWithUnitAsync(int slot, CancellationToken cancellationToken)
    {
        if (Options.TimeProvider.GetElapsedTime(_unitReadAt) >= TemperatureUnitLifetime)
        {
            await ReadSystemCoreAsync(cancellationToken).ConfigureAwait(false);
        }

        while (true)
        {
            var unit = _temperatureUnit;
            var data = await ReadLiveCoreAsync(slot, cancellationToken).ConfigureAwait(false);

            if (!IsPlausible(data))
            {
                await ReadSystemCoreAsync(cancellationToken).ConfigureAwait(false);
            }

            // Otherwise, nobody knows which of the two units this answer has.
            if (_temperatureUnit == unit)
            {
                _lastLive[slot] = data;

                return data;
            }
        }
    }

    private bool IsPlausible(LiveData data)
    {
        return _lastLive[data.Slot] is { } last
            && Math.Abs(data.BatteryTemperatureC - last.BatteryTemperatureC) <= PlausibleDifferenceC
            && Math.Abs(data.ChargerTemperatureC - last.ChargerTemperatureC) <= PlausibleDifferenceC;
    }

    /// <summary>
    /// Sends only one request. The temperatures may be in the wrong unit if it was changed at the charger, so this is only for checks
    /// that do not need them. In particular, stopping never has to wait for the unit.
    /// </summary>
    private async Task<LiveData> ReadLiveCoreAsync(int slot, CancellationToken cancellationToken)
    {
        var frame = await ExchangeAsync(
            PacketBuilder.ReadLive(slot), IsAnswer(ChargerCommand.ReadLive, slot), cancellationToken).ConfigureAwait(false);

        return PacketParser.ParseLive(frame, _temperatureUnit);
    }

    private async Task<SlotSettingsReport> ReadSettingsCoreAsync(int slot, CancellationToken cancellationToken)
    {
        var frame = await ExchangeAsync(
            PacketBuilder.ReadSettings(slot), IsAnswer(ChargerCommand.ReadSettings, slot), cancellationToken).ConfigureAwait(false);

        var report = PacketParser.ParseSettings(frame);
        SetTemperatureUnit(report.Settings.TemperatureUnit);

        return report;
    }

    private void SetTemperatureUnit(TemperatureUnit unit)
    {
        _temperatureUnit = unit;
        _unitReadAt = Options.TimeProvider.GetTimestamp();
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

        // If the unit is changed at the charger after this, the settings that are read back have another unit than the wanted ones.
        if (wanted.TemperatureUnit != current.Settings.TemperatureUnit)
        {
            var chargerUnit = current.Settings.TemperatureUnit.Symbol;

            throw new SettingsRejectedException(
                [$"The charger is set to {chargerUnit}, but the cut temperature is in {wanted.TemperatureUnit.Symbol}."]);
        }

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

    private async Task<bool> StartAllCoreAsync(Dictionary<int, SlotSettings> expected, CancellationToken cancellationToken)
    {
        var live = new List<LiveData>();
        var settings = new List<SlotSettings>();

        for (var slot = 0; slot < Frame.SlotCount; slot++)
        {
            live.Add(await ReadLiveCoreAsync(slot, cancellationToken).ConfigureAwait(false));
        }

        // The charger uses the first start command only to clear the error.
        EnsureNoProblem(
            StartRejectionReason.SlotError,
            live.Where(data => data.Status.IsError).Select(data => (data.Slot, $"Slot {data.Slot + 1} reports the error {data.Status}.")));

        // A slot that has finished counts as ready, because it has a battery and is not running.
        if (live.All(data => data.IsSlotEmpty))
        {
            throw new StartRejectedException(StartRejectionReason.NoBattery, [.. live.Select(data => data.Slot)], ["All slots are empty."]);
        }

        if (live.All(data => data.IsSlotEmpty || data.Status.IsWorking))
        {
            throw new StartRejectedException(
                StartRejectionReason.AlreadyRunning,
                [.. live.Where(data => data.Status.IsWorking).Select(data => data.Slot)],
                ["Every slot with a battery is already running."]);
        }

        // Read last, so that hardly any time is left to change them at the charger before the start.
        for (var slot = 0; slot < Frame.SlotCount; slot++)
        {
            settings.Add((await ReadSettingsCoreAsync(slot, cancellationToken).ConfigureAwait(false)).Settings);
        }

        EnsureNoProblem(
            StartRejectionReason.SettingsNotAllowed,
            settings
                .Select((current, slot) => (Slot: slot, Errors: SettingsValidator.Validate(current)))
                .Where(result => result.Errors.Count > 0)
                .Select(result => (result.Slot, $"Slot {result.Slot + 1}: {string.Join(" ", result.Errors)}")));
        EnsureNoProblem(
            StartRejectionReason.SettingsChanged,
            live
                .Where(data => !data.IsSlotEmpty)
                .Where(data => expected.TryGetValue(data.Slot, out var wanted) && wanted != settings[data.Slot])
                .Select(data => (data.Slot, $"Slot {data.Slot + 1} has other settings than expected.")));

        // Set before sending, because the slots may also start if sending fails.
        _startSentAt = Options.TimeProvider.GetTimestamp();

        try
        {
            return await SendOnlyAsync(PacketBuilder.StartAll(), cancellationToken).ConfigureAwait(false);
        }
        catch (ChargerTimeoutException exception)
        {
            throw new StartNotConfirmedException(exception);
        }
    }

    private async Task<bool> StopAllCoreAsync(CancellationToken cancellationToken)
    {
        var isStarting = _startSentAt is { } sentAt && Options.TimeProvider.GetElapsedTime(sentAt) < ConfirmationTime;

        if (!isStarting && !await MayBeRunningAsync(cancellationToken).ConfigureAwait(false))
        {
            throw new StopRejectedException();
        }

        await SendOnlyAsync(PacketBuilder.StopAll(), cancellationToken).ConfigureAwait(false);
        _startSentAt = null;

        return true;
    }

    /// <summary>Returns false only if every slot has answered that it is not running.</summary>
    private async Task<bool> MayBeRunningAsync(CancellationToken cancellationToken)
    {
        try
        {
            for (var slot = 0; slot < Frame.SlotCount; slot++)
            {
                var data = await ReadLiveCoreAsync(slot, cancellationToken).ConfigureAwait(false);

                if (data.Status.IsWorking)
                {
                    return true;
                }
            }
        }
        catch (Exception exception) when (exception is ChargerTimeoutException or ProtocolException)
        {
            // Stopping a program is more important than avoiding the setup menu.
            return true;
        }

        return false;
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
