using HidSharp;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Exceptions;
using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.Core.Transport;

/// <summary>USB connection to a real charger.</summary>
public sealed class HidChargerTransport : ChargerTransport
{
    #region Constants

    private const int VendorId = 0x0000;
    private const int ProductId = 0x0001;

    /// <summary>The frame follows the report ID, which is always 0.</summary>
    private const int FrameOffset = 1;

    private const int ReportLength = FrameOffset + Frame.Length;
    private const int WriteTimeoutMilliseconds = 1000;

    #endregion

    #region Fields

    private readonly HidStream _stream;
    private readonly Task _readLoop;

    #endregion

    #region Constructors

    private HidChargerTransport(HidStream stream, TransportAccess access)
        : base(access)
    {
        _stream = stream;
        _stream.ReadTimeout = Timeout.Infinite;
        _stream.WriteTimeout = WriteTimeoutMilliseconds;
        _readLoop = Task.Factory.StartNew(
            ReadLoop, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }

    #endregion

    #region Public Methods

    /// <summary>
    /// Lists HID devices with the IDs and report size of the MC3000, without sending anything to them. The IDs
    /// are not specific to SkyRC, so the device type must be checked after connecting.
    /// </summary>
    public static IReadOnlyList<HidChargerDevice> FindCandidates()
    {
        return
        [
            .. DeviceList.Local.GetHidDevices(VendorId, ProductId)
                .Where(HasExpectedReports)
                .Select(device => new HidChargerDevice(device)),
        ];
    }

    /// <param name="device">One of the <see cref="FindCandidates"/>.</param>
    /// <param name="access">Has no default, so that every caller decides about write access on purpose.</param>
    /// <exception cref="ChargerException">The device cannot be opened.</exception>
    public static HidChargerTransport Open(HidChargerDevice device, TransportAccess access)
    {
        ArgumentNullException.ThrowIfNull(device);

        return device.Device.TryOpen(out var stream)
            ? new HidChargerTransport(stream, access)
            : throw new ChargerException("The USB device cannot be opened. Another program may be using it.");
    }

    #endregion

    #region Protected Methods

    private protected override async ValueTask SendCoreAsync(ReadOnlyMemory<byte> frame, CancellationToken cancellationToken)
    {
        var report = new byte[ReportLength];
        frame.CopyTo(report.AsMemory(FrameOffset));

        try
        {
            // HidSharp has no real asynchronous write. The write timeout limits how long this can take.
            await Task.Run(() => _stream.Write(report), CancellationToken.None).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            throw new ChargerTimeoutException("The charger did not accept the request in time.");
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException)
        {
            ReportDisconnected(exception);

            throw new ChargerDisconnectedException(exception);
        }
    }

    private protected override async ValueTask DisposeCoreAsync()
    {
        // Closing the stream ends the blocking read.
        await _stream.DisposeAsync().ConfigureAwait(false);
        await _readLoop.ConfigureAwait(false);
    }

    #endregion

    #region Private Methods

    private static bool HasExpectedReports(HidDevice device)
    {
        try
        {
            return device.GetMaxInputReportLength() == ReportLength && device.GetMaxOutputReportLength() == ReportLength;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return false;
        }
    }

    private void ReadLoop()
    {
        var buffer = new byte[ReportLength];

        while (IsConnected)
        {
            try
            {
                var count = _stream.Read(buffer);

                if (count == ReportLength)
                {
                    Deliver(buffer[FrameOffset..]);
                }
            }
            catch (TimeoutException)
            {
                // Nothing received, keep waiting.
            }
            catch (Exception exception)
            {
                // Nobody observes this thread, so every failure has to end in a visible disconnect.
                ReportDisconnected(exception);

                return;
            }
        }
    }

    #endregion
}
