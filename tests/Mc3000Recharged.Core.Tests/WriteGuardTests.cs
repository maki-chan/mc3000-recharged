using System.Buffers.Binary;
using System.Reflection;
using Mc3000Recharged.Core.Client;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Exceptions;
using Mc3000Recharged.Core.Extensions;
using Mc3000Recharged.Core.Protocol;
using Mc3000Recharged.Core.Simulation;
using Mc3000Recharged.Core.Tests.Support;
using Mc3000Recharged.Core.Transport;

namespace Mc3000Recharged.Core.Tests;

/// <summary>
/// Sends hand-made write requests directly to the transport, bypassing the client and the packet builder.
/// All frames have a correct structure and checksum unless a test says otherwise.
/// </summary>
public sealed class WriteGuardTests
{
    #region Constants

    private const int Slot = 4;
    private const int Type = 5;
    private const int Capacity = 6;
    private const int Mode = 8;
    private const int ChargeCurrent = 9;
    private const int DischargeCurrent = 11;
    private const int DischargeCutoff = 13;
    private const int ChargeCutoff = 15;
    private const int ChargeEndCurrent = 17;
    private const int DischargeEndCurrent = 19;
    private const int Cycles = 21;
    private const int ChargeRest = 22;
    private const int DischargeRest = 23;
    private const int CycleModeOffset = 24;
    private const int DeltaPeak = 25;
    private const int Trickle = 26;
    private const int TrickleTimeOffset = 27;
    private const int CutTemperature = 28;
    private const int CutTime = 29;
    private const int Restart = 31;
    private const int Checksum = 33;

    #endregion

    #region Properties

    public static TheoryData<BatteryType> WritableTypes => SettingsValidatorTests.WritableTypes;

    #endregion

    #region Public Methods

    [Fact]
    public async Task SendAsync_DocumentedWriteRequest_IsAccepted()
    {
        await using var charger = await CreateChargerAsync();

        await charger.SendAsync(CreateVector());
        var stored = await ReadBackAsync(charger);

        charger.WriteCount.Should().Be(1);
        stored.Should().Be(TestData.VectorSettings);
    }

    [Theory]
    [InlineData(ChargeCutoff, 4251)]
    [InlineData(ChargeCutoff, 65535)]
    [InlineData(ChargeCutoff, 3999)]
    [InlineData(ChargeCurrent, 3001)]
    [InlineData(ChargeCurrent, 49)]
    [InlineData(DischargeCurrent, 1001)]
    [InlineData(DischargeCutoff, 2499)]
    [InlineData(Restart, 4181)]
    [InlineData(Restart, 3979)]
    [InlineData(Restart, 1)]
    [InlineData(Capacity, 10001)]
    [InlineData(ChargeEndCurrent, 1001)]
    [InlineData(DischargeEndCurrent, 501)]
    [InlineData(CutTime, 1441)]
    public Task SendAsync_WordOutsideLimits_IsRefused(int offset, int value)
    {
        var frame = Patch(CreateVector(), (offset, value));

        return AssertRefusedAsync<SettingsRejectedException>(frame);
    }

    [Theory]
    [InlineData(Slot, 4)]
    [InlineData(Slot, 255)]
    [InlineData(Type, 9)]
    [InlineData(Type, 255)]
    [InlineData(Mode, 5)]
    [InlineData(Mode, 255)]
    [InlineData(CycleModeOffset, 4)]
    [InlineData(TrickleTimeOffset, 3)]
    [InlineData(TrickleTimeOffset, 255)]
    [InlineData(Cycles, 0)]
    [InlineData(Cycles, 100)]
    [InlineData(ChargeRest, 241)]
    [InlineData(DischargeRest, 241)]
    [InlineData(DeltaPeak, 2)]
    [InlineData(DeltaPeak, 21)]
    [InlineData(Trickle, 31)]
    [InlineData(CutTemperature, 19)]
    [InlineData(CutTemperature, 71)]
    public Task SendAsync_ByteOutsideLimits_IsRefused(int offset, byte value)
    {
        var frame = PatchByte(CreateVector(), offset, value);

        return AssertRefusedAsync<SettingsRejectedException>(frame);
    }

    [Theory]
    [InlineData(45)]
    [InlineData(67)]
    [InlineData(159)]
    public Task SendAsync_CutTemperatureOutsideFahrenheitLimits_IsRefused(byte value)
    {
        var frame = PatchByte(CreateVector(), CutTemperature, value);

        return AssertRefusedAsync<SettingsRejectedException>(frame, TemperatureUnit.Fahrenheit);
    }

    [Theory]
    [InlineData(68)]
    [InlineData(158)]
    public async Task SendAsync_CutTemperatureAtFahrenheitLimits_IsStored(byte value)
    {
        await using var charger = await CreateChargerAsync(TemperatureUnit.Fahrenheit);

        await charger.SendAsync(PatchByte(CreateVector(), CutTemperature, value));
        var stored = await ReadBackAsync(charger);

        stored.Should().Be(TestData.VectorSettings with { CutTemperature = value, TemperatureUnit = TemperatureUnit.Fahrenheit });
    }

    [Fact]
    public async Task SendAsync_UnitNotReadYet_IsRefused()
    {
        await using var charger = new SimulatedCharger();

        var act = charger.Awaiting(x => x.SendAsync(CreateVector()));

        (await act.Should().ThrowExactlyAsync<SettingsRejectedException>())
            .Which.Reasons.Should().Equal("Temperature unit 255 is unknown.");
        charger.WriteCount.Should().Be(0);
    }

    [Theory]
    [InlineData(BatteryType.NiZn)]
    [InlineData(BatteryType.Ram)]
    public Task SendAsync_UnsupportedTypeWithPlausibleVoltages_IsRefused(BatteryType type)
    {
        var limits = BatteryLimits.For(type);
        var frame = PatchByte(
            Patch(
                CreateVector(),
                (ChargeCutoff, limits.ChargeCutoff.Default),
                (DischargeCutoff, limits.DischargeCutoff.Default),
                (Restart, limits.Restart.Default)),
            Type,
            (byte)type);

        return AssertRefusedAsync<SettingsRejectedException>(frame);
    }

    [Theory]
    [MemberData(nameof(WritableTypes))]
    public async Task SendAsync_ValuesAtLimits_AreAcceptedAndBeyondRefused(BatteryType type)
    {
        var limits = BatteryLimits.For(type);
        var minimum = PatchByte(
            Patch(
                CreateVector(),
                (ChargeCutoff, limits.ChargeCutoff.Minimum),
                (DischargeCutoff, limits.DischargeCutoff.Minimum),
                (Restart, limits.Restart.Minimum),
                (ChargeCurrent, 50),
                (ChargeEndCurrent, 50),
                (DischargeCurrent, 50),
                (DischargeEndCurrent, 50)),
            Type,
            (byte)type);
        var maximum = PatchByte(
            Patch(
                CreateVector(),
                (ChargeCutoff, limits.ChargeCutoff.Maximum),
                (DischargeCutoff, limits.DischargeCutoff.Maximum),
                (Restart, limits.Restart.Maximum),
                (ChargeCurrent, limits.MaximumChargeCurrentMa),
                (DischargeCurrent, 1000)),
            Type,
            (byte)type);
        await using var charger = await CreateChargerAsync();

        await charger.SendAsync(minimum);
        await charger.SendAsync(maximum);

        charger.WriteCount.Should().Be(2);
        await AssertRefusedAsync<SettingsRejectedException>(Patch(minimum, (ChargeCutoff, limits.ChargeCutoff.Minimum - 1)));
        await AssertRefusedAsync<SettingsRejectedException>(Patch(minimum, (DischargeCutoff, limits.DischargeCutoff.Minimum - 1)));
        await AssertRefusedAsync<SettingsRejectedException>(Patch(minimum, (Restart, limits.Restart.Minimum - 1)));
        await AssertRefusedAsync<SettingsRejectedException>(Patch(maximum, (ChargeCutoff, limits.ChargeCutoff.Maximum + 1)));
        await AssertRefusedAsync<SettingsRejectedException>(Patch(maximum, (DischargeCutoff, limits.DischargeCutoff.Maximum + 1)));
        await AssertRefusedAsync<SettingsRejectedException>(Patch(maximum, (Restart, limits.Restart.Maximum + 1)));
        await AssertRefusedAsync<SettingsRejectedException>(Patch(maximum, (ChargeCurrent, limits.MaximumChargeCurrentMa + 1)));
    }

    [Fact]
    public async Task SendAsync_ZeroRestartVoltageAndCapacity_AreStoredAsOff()
    {
        await using var charger = await CreateChargerAsync();

        await charger.SendAsync(Patch(CreateVector(), (Restart, 0), (Capacity, 0)));
        var stored = await ReadBackAsync(charger);

        charger.WriteCount.Should().Be(1);
        stored.Should().Be(TestData.VectorSettings with { RestartVoltageMv = 0, CapacityMah = 0 });
    }

    [Fact]
    public async Task SendAsync_StorageModeWithFullChargeVoltage_IsRefused()
    {
        var frame = PatchByte(CreateVector(), Mode, 2);

        await AssertRefusedAsync<SettingsRejectedException>(frame);
    }

    [Fact]
    public async Task SendAsync_WrongReservedByteOrLength_IsRefused()
    {
        await AssertRefusedAsync<ProtocolException>(PatchByte(CreateVector(), 3, 1));
        await AssertRefusedAsync<ProtocolException>(CreateWithDataLength(28));
        await AssertRefusedAsync<ProtocolException>(CreateWithDataLength(30));
    }

    [Theory]
    [InlineData(0x55)]
    [InlineData(0x5F)]
    public async Task SendAsync_ReadRequestForInvalidSlot_IsRefused(byte command)
    {
        var frame = new byte[64];
        new byte[] { 0x0F, 0x04, command, 0x00, 0x04, (byte)(command + 4), 0xFF, 0xFF }.CopyTo(frame, 0);
        await using var charger = new SimulatedCharger();

        var act = charger.Awaiting(x => x.SendAsync(frame));

        await act.Should().ThrowExactlyAsync<ProtocolException>();
    }

    [Fact]
    public async Task SendAsync_BufferChangedAfterSending_HasNoEffect()
    {
        await using var charger = await CreateChargerAsync();
        var frame = CreateVector();

        await charger.SendAsync(frame);
        Array.Fill(frame, (byte)0xFF);
        var stored = await ReadBackAsync(charger);

        stored.Should().Be(TestData.VectorSettings);
    }

    [Fact]
    public async Task SendAsync_BufferChangedDuringSending_HasNoEffect()
    {
        using var memory = new ChangingMemory(CreateVector(), Patch(CreateVector(), (ChargeCutoff, 5000)));
        await using var charger = await CreateChargerAsync();

        await charger.SendAsync(memory.Memory);
        var stored = await ReadBackAsync(charger);

        stored.Should().Be(TestData.VectorSettings);
    }

    [Fact]
    public void PublicApi_AllExportedTypes_OfferNoWayAroundTheChecks()
    {
        var types = typeof(ChargerTransport).Assembly.GetExportedTypes();
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        var constructors = typeof(ChargerTransport).GetConstructors(all);
        var send = typeof(ChargerTransport).GetMethod(nameof(ChargerTransport.SendAsync), all);
        var typesWithSend = types.Where(type => type.GetMethod(nameof(ChargerTransport.SendAsync)) is not null);
        var transports = types.Where(type => type.IsSubclassOf(typeof(ChargerTransport)));
        var exposed = types.SelectMany(type => type.GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static))
            .SelectMany(member => member switch
            {
                MethodInfo method => method.GetParameters().Select(parameter => parameter.ParameterType).Append(method.ReturnType),
                ConstructorInfo constructor => constructor.GetParameters().Select(parameter => parameter.ParameterType),
                FieldInfo field => [field.FieldType],
                _ => Enumerable.Empty<Type>(),
            });

        // Nobody else can derive from the base class, and the method that applies the checks is not virtual. It is not
        // public either, so that writing is only possible with the client, which also checks the firmware and the slot.
        constructors.Should().AllSatisfy(constructor => constructor.IsFamilyAndAssembly.Should().BeTrue());
        send.Should().NotBeNull();
        send.IsAssembly.Should().BeTrue();
        (!send.IsVirtual || send.IsFinal).Should().BeTrue();
        typesWithSend.Should().BeEmpty();
        types.Should().NotContain(typeof(IChargerTransport)).And.NotContain(typeof(PacketBuilder));
        transports.Should().AllSatisfy(type => type.IsSealed.Should().BeTrue());

        // Nothing that callers can reach hands out a HidSharp object.
        exposed.Should().NotContain(type => type.Assembly.GetName().Name == "HidSharp");
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(3, false)]
    [InlineData(255, false)]
    public void ParseSettings_AnyTrickleTime_IsKeptAndRecognizable(byte raw, bool known)
    {
        var response = new byte[64];
        response[0] = 0x5F;
        response[30] = raw;
        response[63] = response.AsSpan(0, 63).SumModulo256();

        var trickleTime = PacketParser.ParseSettings(response).Settings.TrickleTime;

        ((byte)trickleTime).Should().Be(raw);
        trickleTime.IsKnown.Should().Be(known);
    }

    [Theory]
    [InlineData(Type, 9, "Battery type 9 is unknown.")]
    [InlineData(Mode, 5, "Mode 5 is unknown.")]
    [InlineData(CycleModeOffset, 4, "Cycle mode 4 is unknown.")]
    [InlineData(TrickleTimeOffset, 3, "Trickle time 3 is unknown.")]
    public void ParseWriteRequest_UnknownCode_ThrowsSettingsRejectedException(int offset, byte code, string reason)
    {
        var frame = PatchByte(CreateVector(), offset, code);

        var act = () => PacketParser.ParseWriteRequest(frame, TemperatureUnit.Celsius);

        act.Should().ThrowExactly<SettingsRejectedException>().Which.Reasons.Should().Equal(reason);
    }

    [Fact]
    public async Task UpdateSettingsAsync_UnknownTrickleTime_IsNotWrittenBack()
    {
        var charger = new SimulatedCharger();
        charger.Insert(0, null, TestData.VectorSettings with { TrickleTime = (TrickleTime)3 });
        await using var client = await Mc3000Client.ConnectAsync(charger);

        var act = client.Awaiting(x => x.UpdateSettingsAsync(0, settings => settings with { Cycles = 2 }));

        (await act.Should().ThrowExactlyAsync<SettingsRejectedException>())
            .Which.Reasons.Should().Equal("Trickle time 3 is unknown.");
        charger.WriteCount.Should().Be(0);

        var stored = await client.UpdateSettingsAsync(0, settings => settings with { TrickleTime = TrickleTime.End });

        stored.TrickleTime.Should().Be(TrickleTime.End);
    }

    #endregion

    #region Private Methods

    /// <summary>The transport refuses to write until it has received the temperature unit.</summary>
    private static async Task<SimulatedCharger> CreateChargerAsync(TemperatureUnit unit = TemperatureUnit.Celsius)
    {
        var charger = new SimulatedCharger { TemperatureUnit = unit };
        await ReadBackAsync(charger);

        return charger;
    }

    private static async Task AssertRefusedAsync<TException>(byte[] frame, TemperatureUnit unit = TemperatureUnit.Celsius)
        where TException : ChargerException
    {
        await using var charger = new SimulatedCharger { TemperatureUnit = unit };
        var before = await ReadBackAsync(charger);

        var act = charger.Awaiting(x => x.SendAsync(frame));

        await act.Should().ThrowExactlyAsync<TException>();
        charger.WriteCount.Should().Be(0);
        (await ReadBackAsync(charger)).Should().Be(before);
    }

    private static async Task<SlotSettings> ReadBackAsync(SimulatedCharger charger)
    {
        charger.DiscardPending();
        await charger.SendAsync(PacketBuilder.ReadSettings(0));

        return PacketParser.ParseSettings(await charger.ReceiveAsync()).Settings;
    }

    /// <summary>The documented write request, spelled out so that it does not depend on the packet builder.</summary>
    private static byte[] CreateVector()
    {
        var frame = new byte[64];
        Convert.FromHexString("0F2011000000" + "07D00003E801F40BB81068006400FA010A0A000300002D00B41036A0FFFF").CopyTo(frame, 0);

        return frame;
    }

    private static byte[] CreateWithDataLength(int length)
    {
        var frame = new byte[64];
        CreateVector().AsSpan(0, 4 + Math.Min(length, 29)).CopyTo(frame);
        frame[1] = (byte)(length + 3);
        frame[4 + length] = frame.AsSpan(2, length + 2).SumModulo256();
        frame[5 + length] = 0xFF;
        frame[6 + length] = 0xFF;

        return frame;
    }

    private static byte[] Patch(byte[] source, params (int Offset, int Value)[] words)
    {
        var frame = source.ToArray();

        foreach (var (offset, value) in words)
        {
            BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(offset), (ushort)value);
        }

        frame[Checksum] = frame.AsSpan(2, Checksum - 2).SumModulo256();

        return frame;
    }

    private static byte[] PatchByte(byte[] source, int offset, byte value)
    {
        var frame = source.ToArray();
        frame[offset] = value;
        frame[Checksum] = frame.AsSpan(2, Checksum - 2).SumModulo256();

        return frame;
    }

    #endregion
}
