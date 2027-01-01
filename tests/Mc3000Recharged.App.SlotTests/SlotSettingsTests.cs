using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Mc3000Recharged.App.Controls;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Presets;
using Mc3000Recharged.App.Recordings;
using Mc3000Recharged.App.Settings;
using Mc3000Recharged.App.TestSupport;
using Mc3000Recharged.App.ViewModels;
using Mc3000Recharged.App.Views;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Protocol;
using Mc3000Recharged.Core.Simulation;

namespace Mc3000Recharged.App.SlotTests;

/// <summary>Tests the selection of slots, the sidebar, and starting and stopping in the whole window.</summary>
public sealed class SlotSettingsTests
{
    #region Public Methods

    [Fact]
    public Task Card_ClickedOnCardAndCheckBox_SelectsAndClears()
    {
        return RunAsync(new TestConnector(), async (session, window) =>
        {
            var monitor = session.MainViewModel.Monitor;
            var card = window.GetVisualDescendants().OfType<SlotCard>().First();
            var before = monitor.SlotSettings.IsOpen;

            Click(window, card, new Point(card.Bounds.Width / 2, card.Bounds.Height / 2));
            await TestApp.WaitUntilAsync(() => monitor.SlotSettings.IsOpen);
            await WaitUntilReadyAsync(session);
            var afterCard = monitor.Slots[0].IsSelected;
            var texts = FindTexts(window);
            var checkBox = card.GetVisualDescendants().OfType<CheckBox>().Single();
            Click(window, checkBox, new Point(10, checkBox.Bounds.Height / 2));
            await TestApp.WaitUntilAsync(() => !monitor.SlotSettings.IsOpen);

            before.Should().BeFalse();
            afterCard.Should().BeTrue();
            texts.Should().Contain(["1 of 4 slots selected", "Changes apply to this slot", "Charge current", "Write to slot 1"]);
            monitor.Slots[0].IsSelected.Should().BeFalse();
            monitor.SlotSettings.IsOpen.Should().BeFalse();
        });
    }

    [Fact]
    public Task Selection_EveryCombination_ShowsRealValuesAndChangesNothing()
    {
        return RunAsync(new TestConnector(), async (session, window) =>
        {
            var monitor = session.MainViewModel.Monitor;
            var changed = new List<string>();
            var wrong = new List<string>();

            // Every step adds or removes one slot, like a user does. The languages also replace the names of the options.
            foreach (var step in Enumerable.Range(0, 32))
            {
                var slot = int.TrailingZeroCount(step + 1) % 4;
                monitor.Slots[slot].IsSelected = !monitor.Slots[slot].IsSelected;
                await WaitUntilReadyAsync(session);
                session.Settings.Change(x => x with { Language = step % 3 == 0 ? AppLanguage.German : AppLanguage.English });
                Dispatcher.UIThread.RunJobs();

                if (monitor.SlotSettings.CanDiscard)
                {
                    changed.Add($"Step {step}: {monitor.SlotSettings.Title}");
                }

                // Without a selection, the sidebar keeps its last content until it is out of sight.
                wrong.AddRange(!monitor.SlotSettings.IsOpen ? [] : window.GetVisualDescendants()
                    .OfType<ComboBox>()
                    .Where(box => box.DataContext is ChoiceField field && box.SelectedItem != field.SelectedOption)
                    .Select(box => $"Step {step}: {monitor.SlotSettings.Title}, {((ChoiceField?)box.DataContext)?.Label}"));
            }

            changed.Should().BeEmpty();
            wrong.Should().BeEmpty();
        });
    }

    [Fact]
    public Task Sidebar_DifferentSlots_ShowsMixedValues()
    {
        return RunAsync(new TestConnector(), async (session, window) =>
        {
            await SelectAsync(session, 0, 2);

            var texts = FindTexts(window.GetVisualDescendants().OfType<SlotSettingsView>().Single());

            texts.Should().Contain(["Slots 1 and 3", "Changes apply to both slots", "Mixed"]);
            texts.Should().Contain(["4.20 V", "1.65 V"]);
            session.MainViewModel.Monitor.SlotSettings.WriteText.Should().Be("Write to 2 slots");
        });
    }

    [Fact]
    public Task Groups_FourSlots_ShowOneLineForEachValue()
    {
        var connector = new TestConnector();

        return RunAsync(connector, async (session, window) =>
        {
            var sidebar = session.MainViewModel.Monitor.SlotSettings;
            var settings = SimulatedCharger.CreateSettings(BatteryType.Eneloop);
            CycleMode[] modes =
            [
                CycleMode.DischargeCharge,
                CycleMode.ChargeDischargeCharge,
                CycleMode.DischargeCharge,
                CycleMode.ChargeDischarge,
            ];

            foreach (var slot in Enumerable.Range(0, modes.Length))
            {
                connector.Charger.Insert(slot, null, settings with { Mode = ChargeMode.Cycle, CycleMode = modes[slot], Cycles = slot + 1 });
            }

            await SelectAsync(session, 3, 2, 1, 0);
            var order = sidebar.ProgramFields.Single(field => field.Label == "Cycle order");
            var groups = order.Groups;
            var row = window.GetVisualDescendants().OfType<SettingRow>().First(x => x.DataContext == order && x.IsEffectivelyVisible);
            var values = row.GetVisualDescendants().OfType<TextBlock>().Where(x => groups.Any(group => group.Text == x.Text)).ToArray();

            groups.Select(group => string.Join(",", group.SlotNumbers)).Should().Equal("1,3", "2", "4");
            groups.Select(group => group.Text).Should().Equal(
                "Discharge → Charge",
                "Charge → Discharge → Charge",
                "Charge → Discharge");
            values.Select(AutomationProperties.GetName).Should().Equal(
                "Slots 1 and 3: Discharge → Charge",
                "Slot 2: Charge → Discharge → Charge",
                "Slot 4: Charge → Discharge");
            values.Select(x => x.TranslatePoint(default, row)?.X).Distinct().Should().ContainSingle();
            sidebar.ProgramFields.Where(field => !field.IsMixed).Should().OnlyContain(field => field.Groups.Count == 0);
        });
    }

    [Fact]
    public Task Groups_CommonValueEntered_ShowValuesBefore()
    {
        return RunAsync(new TestConnector(), async (session, _) =>
        {
            await SelectAsync(session, 0, 2);
            var cycles = Find(session.MainViewModel.Monitor.SlotSettings, "Cycles");

            cycles.Text = "5";
            var hint = cycles.Hint;
            var groups = cycles.Groups;
            var description = cycles.Description;
            cycles.Text = "500";

            hint.Should().Be("Changed from:");
            groups.Select(group => group.Text).Should().Equal("1", "2");
            description.Should().Be("Changed from:; Slot 1: 1; Slot 3: 2");
            cycles.Groups.Should().BeEmpty();
        });
    }

    [Fact]
    public Task Write_TwoSlots_ChangesOnlyTheEnteredValueAndOffersStart()
    {
        var connector = new TestConnector();

        return RunAsync(connector, async (session, window) =>
        {
            var monitor = session.MainViewModel.Monitor;
            var before = await ReadAsync(session, 0, 1, 2);
            await StopAsync(session);
            await SelectAsync(session, 0, 2);

            Find(monitor.SlotSettings, "Charge current").Text = "0,8";
            var changes = monitor.SlotSettings.FooterText;
            await WriteAsync(session);
            var after = await ReadAsync(session, 0, 1, 2);
            var footer = FindTexts(window);
            monitor.ProgramControl.StartAllCommand.Execute(null);
            await TestApp.WaitUntilAsync(() => monitor.Slots.All(slot => slot.IsRunning));

            changes.Should().Be("1 change. Mixed values stay as they are.");
            after.Should().Equal(before[0] with { ChargeCurrentMa = 800 }, before[1], before[2] with { ChargeCurrentMa = 800 });
            footer.Should().Contain(["Settings written, not started yet", "Start all runs every slot, not just 1 and 3."]);
            connector.Charger.WriteCount.Should().Be(2);
            monitor.SlotSettings.IsStartOffered.Should().BeFalse();
        });
    }

    [Fact]
    public Task Write_RunningSlot_IsNotOffered()
    {
        return RunAsync(new TestConnector(), async (session, _) =>
        {
            var sidebar = session.MainViewModel.Monitor.SlotSettings;
            await SelectAsync(session, 0);

            Find(sidebar, "Charge current").Text = "0.8";

            sidebar.CanWrite.Should().BeFalse();
            sidebar.FooterText.Should().StartWith("Still running: Slot 1.");
        });
    }

    [Fact]
    public Task Fahrenheit_ChosenAtCharger_IsUsedForShowingAndWriting()
    {
        var connector = new TestConnector();

        return RunAsync(connector, async (session, window) =>
        {
            var sidebar = session.MainViewModel.Monitor.SlotSettings;
            var field = Find(sidebar, "Cut-off temperature");
            await StopAsync(session);
            await SelectAsync(session, 0);
            field.Text = "65";

            connector.Charger.TemperatureUnit = TemperatureUnit.Fahrenheit;
            await TestApp.WaitUntilAsync(() => field.Unit == "°F" && sidebar.IsReady);
            var textAfterChange = field.Text;
            field.Text = "159";
            var error = field.Error;
            field.Text = "120";
            await WriteAsync(session);
            var stored = await ReadAsync(session, 0);

            // Each slot shows the new unit with its next reading.
            await TestApp.WaitUntilAsync(() => session.MainViewModel.Monitor.Slots.All(slot => slot.TemperatureUnit == TemperatureUnit.Fahrenheit));

            textAfterChange.Should().Be("113");
            error.Should().Be("Allowed: 68 to 158 °F");
            sidebar.IsStartOffered.Should().BeTrue();
            stored.Single().Should().Match<SlotSettings>(x => x.CutTemperature == 120 && x.TemperatureUnit == TemperatureUnit.Fahrenheit);
            session.MainViewModel.Monitor.Slots.Should().OnlyContain(slot => slot.Temperature.EndsWith("°F", StringComparison.Ordinal));
            session.MainViewModel.ChargerTemperatureText.Should().Contain("°F");
            FindTexts(window).Should().NotContain(text => text != null && text.Contains("°C"));
        });
    }

    [Fact]
    public Task Fahrenheit_ChosenAfterSettingsWereShown_StartsOnlyAfterTheyWereShownAgain()
    {
        var connector = new TestConnector();

        return RunAsync(connector, async (session, _) =>
        {
            var monitor = session.MainViewModel.Monitor;
            await StopAsync(session);
            await SelectAsync(session, 0);

            connector.Charger.TemperatureUnit = TemperatureUnit.Fahrenheit;
            monitor.ProgramControl.StartAllCommand.Execute(null);
            await TestApp.WaitUntilAsync(() => monitor.ProgramControl.Rejection is not null);
            var reason = monitor.ProgramControl.Rejection?.Reason;
            await SelectAsync(session, 0, 1, 2, 3);
            await TestApp.WaitUntilAsync(() => monitor.ProgramControl.CanStart);
            monitor.ProgramControl.StartAllCommand.Execute(null);
            await TestApp.WaitUntilAsync(() => monitor.ProgramControl.IsRunning);

            reason.Should().Be(StartRejectionReason.SettingsChanged);
            monitor.ProgramControl.Rejection.Should().BeNull();
        });
    }

    [Fact]
    public Task Fahrenheit_ChosenInMenu_ShowsResetSettingsAndDropsAllChanges()
    {
        var connector = new TestConnector();

        return RunAsync(connector, async (session, _) =>
        {
            var sidebar = session.MainViewModel.Monitor.SlotSettings;
            var temperature = Find(sidebar, "Cut-off temperature");
            var current = Find(sidebar, "Charge current");
            await StopAsync(session);
            await SelectAsync(session, 2);
            temperature.Text = "65";
            current.Text = "0.80";

            connector.Charger.ChooseUnitInMenu(TemperatureUnit.Fahrenheit);
            await TestApp.WaitUntilAsync(() => temperature.Unit == "°F" && sidebar.IsReady);
            var (textInMenu, errorInMenu) = (temperature.Text, temperature.Error);
            connector.Charger.LeaveMenu();
            await TestApp.WaitUntilAsync(() => temperature.Text == "113" && sidebar.IsReady);

            (textInMenu, errorInMenu).Should().Be(("45", "Allowed: 68 to 158 °F"));
            temperature.Error.Should().BeNull();
            current.Text.Should().Be("1.00");
            sidebar.CanDiscard.Should().BeFalse();
            sidebar.BatteryFields.OfType<ChoiceField>().Single().ReadOnlyText.Should().Be("Li-ion");
        });
    }

    [Fact]
    public Task Fahrenheit_ChosenInMenu_StartsNothingUntilAllSlotsWereShown()
    {
        var connector = new TestConnector();

        return RunAsync(connector, async (session, _) =>
        {
            var control = session.MainViewModel.Monitor.ProgramControl;
            var notice = session.MainViewModel.Notices.Single(x => x.Title == "The charger has reset the settings of all slots.");
            await StopAsync(session);
            var wasVisible = notice.IsVisible;

            connector.Charger.ChooseUnitInMenu(TemperatureUnit.Fahrenheit);
            connector.Charger.LeaveMenu();
            await TestApp.WaitUntilAsync(() => notice.IsVisible && control.CanStart);
            control.StartAllCommand.Execute(null);
            await TestApp.WaitUntilAsync(() => control is { Rejection: not null, IsWaiting: false });
            var (rejection, isRunning) = (control.Rejection, control.IsRunning);
            control.ForgetProblems();
            notice.ActionCommand?.Execute(null);
            await WaitUntilReadyAsync(session);
            var isVisibleAfterwards = notice.IsVisible;
            await TestApp.WaitUntilAsync(() => control.CanStart);
            control.StartAllCommand.Execute(null);
            await TestApp.WaitUntilAsync(() => control.IsRunning);

            wasVisible.Should().BeFalse();
            rejection?.Reason.Should().Be(StartRejectionReason.SettingsChanged);
            (rejection?.Slots).Should().Equal(0, 1, 2, 3);
            isRunning.Should().BeFalse();
            isVisibleAfterwards.Should().BeFalse();
        });
    }

    [Fact]
    public Task Notices_StartRefusedAfterReset_OneClickSettlesBoth()
    {
        var connector = new TestConnector();

        return RunAsync(connector, async (session, window) =>
        {
            var control = session.MainViewModel.Monitor.ProgramControl;
            await StopAsync(session);
            connector.Charger.Insert(3, null);

            connector.Charger.ChooseUnitInMenu(TemperatureUnit.Fahrenheit);
            connector.Charger.LeaveMenu();
            await TestApp.WaitUntilAsync(() => control is { ResetSlots.Count: 4, CanStart: true } && session.MainViewModel.Monitor.Slots[3].IsEmpty);
            control.StartAllCommand.Execute(null);
            await TestApp.WaitUntilAsync(() => control is { Rejection: not null, IsWaiting: false });
            var rejectedSlots = control.RejectedSlots;
            var titles = FindNotices(window).Select(notice => notice.Title).ToArray();
            ShowRejectedSlots(session);
            await WaitUntilReadyAsync(session);

            rejectedSlots.Should().Equal(0, 1, 2);
            titles.Should().Equal("Nothing was started.");
            FindNotices(window).Should().BeEmpty();
        });
    }

    [Fact]
    public Task Notices_ResetAndOtherReason_AreStackedWithErrorOnTop()
    {
        var connector = new TestConnector();

        return RunAsync(connector, async (session, window) =>
        {
            var control = session.MainViewModel.Monitor.ProgramControl;
            await StopAsync(session);
            var settings = (await ReadAsync(session, 0)).Single();

            connector.Charger.ChooseUnitInMenu(TemperatureUnit.Fahrenheit);
            connector.Charger.LeaveMenu();
            connector.Charger.Insert(0, CreateBattery(), settings with { Cycles = 0 });
            await TestApp.WaitUntilAsync(() => control is { ResetSlots.Count: 4, CanStart: true });
            control.StartAllCommand.Execute(null);
            await TestApp.WaitUntilAsync(() => control is { Rejection: not null, IsWaiting: false });
            var notices = FindNotices(window);
            var areas = FindNoticeBars(window).Select(bar => new Rect(bar.Bounds.Size).TransformToAABB(bar.TransformToVisual(window) ?? default)).ToArray();

            notices.Select(notice => notice.Kind).Should().Equal(NoticeKind.Error, NoticeKind.Warning);
            areas.Should().HaveCount(2).And.OnlyContain(area => area.Height > 0);
            areas[1].Top.Should().BeGreaterThanOrEqualTo(areas[0].Bottom);
        });
    }

    [Fact]
    public Task Settings_ChangedAtCharger_AreShownWithoutLosingTheInput()
    {
        var connector = new TestConnector();

        return RunAsync(connector, async (session, _) =>
        {
            var sidebar = session.MainViewModel.Monitor.SlotSettings;
            var capacity = Find(sidebar, "Capacity limit");
            var current = Find(sidebar, "Charge current");
            await StopAsync(session);
            await SelectAsync(session, 0);
            var settings = (await ReadAsync(session, 0)).Single();
            capacity.Text = "1500";

            connector.Charger.Insert(0, CreateBattery(), settings with { ChargeCurrentMa = 700 });
            await TestApp.WaitUntilAsync(() => current.Text == "0.70" && sidebar.IsReady);

            capacity.Text.Should().Be("1500");
            capacity.IsChanged.Should().BeTrue();
        });
    }

    [Theory]
    [InlineData("3.01", "Allowed: 0.05 to 3.00 A")]
    [InlineData("abc", "Enter a number")]
    [InlineData("", "Enter a number")]
    public Task Write_InvalidValue_IsNotOfferedUntilDiscarded(string text, string error)
    {
        return RunAsync(new TestConnector(), async (session, window) =>
        {
            var sidebar = session.MainViewModel.Monitor.SlotSettings;
            await StopAsync(session);
            await SelectAsync(session, 0);
            var field = Find(sidebar, "Charge current");

            field.Text = text;
            Dispatcher.UIThread.RunJobs();
            var texts = FindTexts(window);
            var canWrite = sidebar.CanWrite;
            sidebar.DiscardCommand.Execute(null);

            texts.Should().Contain([error, "Some values are not allowed"]);
            canWrite.Should().BeFalse();
            field.Text.Should().Be("1.00");
            sidebar.CanDiscard.Should().BeFalse();
        });
    }

    [Fact]
    public Task Write_ErrorInHiddenSetting_OpensMoreSettings()
    {
        return RunAsync(new TestConnector(), async (session, _) =>
        {
            var sidebar = session.MainViewModel.Monitor.SlotSettings;
            await SelectAsync(session, 0);

            Find(sidebar, "Charge current").Text = "0.05";

            sidebar.IsMoreOpen.Should().BeTrue();
            Find(sidebar, "Charge end current").Error.Should().Be("Allowed: 0.00 to 0.05 A");
        });
    }

    [Fact]
    public Task Write_MixedBatteryTypes_NamesSlotWithOtherLimits()
    {
        return RunAsync(new TestConnector(), async (session, _) =>
        {
            var sidebar = session.MainViewModel.Monitor.SlotSettings;
            await SelectAsync(session, 0, 2);

            Find(sidebar, "Charge current").Text = "2.5";

            Find(sidebar, "Charge current").Error.Should().Be("Slot 3 allows 0.05 to 2.00 A");
            sidebar.CanWrite.Should().BeFalse();
        });
    }

    [Fact]
    public Task Write_ChangedAtCharger_WritesNothing()
    {
        var connector = new TestConnector();

        return RunAsync(connector, async (session, _) =>
        {
            var sidebar = session.MainViewModel.Monitor.SlotSettings;
            await StopAsync(session);
            await SelectAsync(session, 0);
            Find(sidebar, "Charge current").Text = "0.8";
            var other = SimulatedCharger.CreateSettings(BatteryType.LiIon) with { Cycles = 7 };
            connector.Charger.Insert(0, null, other);

            await WriteAsync(session);

            connector.Charger.WriteCount.Should().Be(0);
            sidebar.FooterTitle.Should().Be("Not written: Slot 1");
            sidebar.FooterText.Should().Contain("changed on the charger");
            (await ReadAsync(session, 0)).Should().Equal(other);
        });
    }

    [Fact]
    public Task Write_NotStoredByCharger_IsReportedAsUncertain()
    {
        var connector = new TestConnector();

        return RunAsync(connector, async (session, _) =>
        {
            var sidebar = session.MainViewModel.Monitor.SlotSettings;
            await StopAsync(session);
            await SelectAsync(session, 0);
            Find(sidebar, "Charge current").Text = "0.8";
            connector.Charger.IgnoresWrites = true;

            await WriteAsync(session);

            sidebar.FooterTitle.Should().Be("Uncertain: Slot 1");
            sidebar.FooterDetails.Should().Be("Slot 1, Charge current: 1.00 A instead of 0.80 A");
            sidebar.IsStartOffered.Should().BeFalse();
            sidebar.CanWrite.Should().BeTrue();
        });
    }

    [Fact]
    public Task Write_BatteryTypeAndModeChosen_StoresThemWithTheirVoltages()
    {
        var connector = new TestConnector();

        return RunAsync(connector, async (session, window) =>
        {
            var sidebar = session.MainViewModel.Monitor.SlotSettings;
            connector.Charger.Insert(0, null, SimulatedCharger.CreateSettings(BatteryType.LiIon));
            connector.Charger.Insert(1, null, SimulatedCharger.CreateSettings(BatteryType.LiFe));
            await TestApp.WaitUntilAsync(() => !session.MainViewModel.Monitor.Slots.Take(2).Any(slot => slot.IsRunning));
            await SelectAsync(session, 0, 1);

            Choose(window, "Battery type", "NiMH");
            Choose(window, "Mode", "Discharge");
            await WriteAsync(session);

            var expected = SimulatedCharger.CreateSettings(BatteryType.NiMh) with { Mode = ChargeMode.Discharge };
            var stored = await ReadAsync(session, 0, 1);
            stored.Should().OnlyContain(settings => SettingsValidator.Validate(settings).Count == 0);
            stored.Select(settings => (settings.BatteryType, settings.Mode, settings.ChargeCutoffMv, settings.DischargeCutoffMv, settings.RestartVoltageMv))
                .Should().AllBeEquivalentTo(
                    (expected.BatteryType, expected.Mode, expected.ChargeCutoffMv, expected.DischargeCutoffMv, expected.RestartVoltageMv));
            sidebar.FooterKind.Should().Be(FooterKind.Success);
        });
    }

    [Fact]
    public Task Write_SlotStartedInTheMeantime_WritesNothing()
    {
        var connector = new TestConnector();

        return RunAsync(connector, async (session, _) =>
        {
            var sidebar = session.MainViewModel.Monitor.SlotSettings;
            await StopAsync(session);
            await SelectAsync(session, 0);
            Find(sidebar, "Charge current").Text = "0.8";

            // Sent directly, like someone who starts the slots at the charger. The app does not know it yet.
            await connector.Charger.SendAsync(PacketBuilder.StartAll());
            await WriteAsync(session);

            connector.Charger.WriteCount.Should().Be(0);
            sidebar.FooterTitle.Should().Be("Not written: Slot 1");
            sidebar.FooterText.Should().Contain("refused before anything was sent");
            sidebar.IsStartOffered.Should().BeFalse();
        });
    }

    [Fact]
    public Task Write_NoAnswer_WritesNothingAndKeepsChangesForAnotherAttempt()
    {
        var connector = new TestConnector();

        return RunAsync(connector, async (session, _) =>
        {
            var sidebar = session.MainViewModel.Monitor.SlotSettings;
            await StopAsync(session);
            await SelectAsync(session, 0);
            Find(sidebar, "Charge current").Text = "0.8";

            // Two, because the app may be reading a slot at the moment. Nothing is sent to be written before the first answers.
            connector.Charger.DropNextResponses(2);
            await WriteAsync(session);
            var footer = (sidebar.FooterTitle, sidebar.FooterText);
            var writeCount = connector.Charger.WriteCount;
            await WriteAsync(session);

            footer.Should().Be(("Not written: Slot 1", "The charger did not answer. Try again."));
            writeCount.Should().Be(0);
            (await ReadAsync(session, 0)).Single().ChargeCurrentMa.Should().Be(800);
            sidebar.FooterKind.Should().Be(FooterKind.Success);
        });
    }

    [Fact]
    public Task Sidebar_Closed_ClearsSelectionAndForgetsChanges()
    {
        var connector = new TestConnector();

        return RunAsync(connector, async (session, _) =>
        {
            var monitor = session.MainViewModel.Monitor;
            await StopAsync(session);
            await SelectAsync(session, 0, 2);
            Find(monitor.SlotSettings, "Charge current").Text = "0.8";
            var couldWrite = monitor.SlotSettings.CanWrite;

            monitor.SlotSettings.CloseCommand.Execute(null);
            var wasOpen = monitor.SlotSettings.IsOpen;
            var selected = monitor.Slots.Count(slot => slot.IsSelected);
            await SelectAsync(session, 0, 2);

            couldWrite.Should().BeTrue();
            Find(monitor.SlotSettings, "Charge current").Text.Should().NotBe("0.8");
            wasOpen.Should().BeFalse();
            selected.Should().Be(0);
            monitor.SlotSettings.CanWrite.Should().BeFalse();
            connector.Charger.WriteCount.Should().Be(0);
        });
    }

    [Fact]
    public Task Sidebar_RealCharger_ShowsValuesButCannotWriteStartOrStop()
    {
        // The simulator only stands in for the real charger here.
        var connector = new TestConnector { IsSimulated = false };

        return RunAsync(connector, async (session, window) =>
        {
            var monitor = session.MainViewModel.Monitor;
            await SelectAsync(session, 0);

            Find(monitor.SlotSettings, "Charge current").Text = "0.8";
            monitor.SlotSettings.WriteCommand.Execute(null);
            monitor.ProgramControl.StopAllCommand.Execute(null);
            monitor.ProgramControl.StartAllCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            var sidebar = window.GetVisualDescendants().OfType<SlotSettingsView>().Single();
            var editors = sidebar.GetVisualDescendants().Where(x => x is TextBox or ComboBox).Where(x => x.IsEffectivelyVisible);
            var buttons = window.GetVisualDescendants().OfType<Button>().Where(x => x.Name is "StartAllButton" or "StopAllButton");

            FindTexts(sidebar).Should().Contain(["Slot 1", "1.00 A", "Read-only for now"]).And.NotContain("Write to slot 1");
            editors.Should().BeEmpty();
            buttons.Should().HaveCount(2).And.OnlyContain(button => !button.IsEffectivelyEnabled);
            monitor.ProgramControl.StartExplanation.Should().Contain("only reads from this charger");
            monitor.ProgramControl.StopExplanation.Should().Be(monitor.ProgramControl.StartExplanation);
            connector.Charger.WriteCount.Should().Be(0);
            monitor.Slots[0].IsRunning.Should().BeTrue();
        });
    }

    [Fact]
    public Task Write_RealChargerInTestMode_WritesStartsAndStops()
    {
        // The simulator only stands in for the real charger here.
        var connector = new TestConnector { IsSimulated = false, AllowsWriting = true };

        return RunAsync(connector, async (session, window) =>
        {
            var monitor = session.MainViewModel.Monitor;
            var settings = SimulatedCharger.CreateSettings(BatteryType.Eneloop);
            connector.Charger.Insert(1, CreateBattery(), settings);
            await TestApp.WaitUntilAsync(() => !monitor.Slots[1].IsRunning);
            await SelectAsync(session, 1);

            Find(monitor.SlotSettings, "Charge current").Text = "0.8";
            await WriteAsync(session);
            var stored = await ReadAsync(session, 1);
            var texts = FindTexts(window);
            var footer = monitor.SlotSettings.FooterText;
            var isStartOfferedWhileOthersRun = monitor.SlotSettings.IsStartOffered;
            await StopAsync(session);
            var isStartOffered = monitor.SlotSettings.IsStartOffered;
            monitor.ProgramControl.StartAllCommand.Execute(null);
            await TestApp.WaitUntilAsync(() => monitor.Slots.All(slot => slot.IsRunning));

            stored.Should().Equal(settings with { ChargeCurrentMa = 800 });
            texts.Should().Contain("Test mode: the app can write to, start and stop this charger.");
            footer.Should().Be(
                "The charger reports exactly these values. Compare them with its display before you start. Start all runs every slot, not just 2.");
            isStartOfferedWhileOthersRun.Should().BeFalse();
            isStartOffered.Should().BeTrue();
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task StartAllAndStopAll_NoAnswersForAWhile_OnlyStoppingStaysPossible(bool isStart)
    {
        var connector = new TestConnector();

        return RunAsync(connector, async (session, _) =>
        {
            var control = session.MainViewModel.Monitor.ProgramControl;

            if (isStart)
            {
                await StopAsync(session);
            }

            connector.Charger.UnansweredAfterStartAndStop = 4;

            (isStart ? control.StartAllCommand : control.StopAllCommand).Execute(null);
            await TestApp.WaitUntilAsync(() => session.MainViewModel.Monitor.Slots.Any(slot => slot.HasError));
            var canStart = control.CanStart;
            var canStop = control.CanStop;
            var explanation = control.StartExplanation;
            var warning = session.MainViewModel.WarningText;
            await TestApp.WaitUntilAsync(() => !control.IsWaiting);

            canStart.Should().BeFalse();
            canStop.Should().BeTrue();
            explanation.Should().StartWith("It is not clear yet");
            warning.Should().Be("Waiting for the charger …");
            control.IsRunning.Should().Be(isStart);
            control.HasStartFailed.Should().BeFalse();
            control.IsStartUnconfirmed.Should().BeFalse();
            control.IsStopUnconfirmed.Should().BeFalse();
        });
    }

    [Fact]
    public Task StopAll_DirectlyAfterStart_StopsAllSlots()
    {
        return RunAsync(new TestConnector(), async (session, _) =>
        {
            var control = session.MainViewModel.Monitor.ProgramControl;
            control.DoubleClickTime = TimeSpan.Zero;
            await StopAsync(session);

            // The slots are still being checked when the user changes their mind.
            control.StartAllCommand.Execute(null);
            control.StopAllCommand.Execute(null);
            await TestApp.WaitUntilAsync(() => control.CanStart);

            control.IsRunning.Should().BeFalse();
            control.CanStop.Should().BeFalse();
            control.IsStopUnconfirmed.Should().BeFalse();
        });
    }

    [Fact]
    public Task StopAll_DoubleClickWithoutAnswers_SendsOnlyOneRequest()
    {
        var connector = new TestConnector();

        return RunAsync(connector, async (session, _) =>
        {
            var control = session.MainViewModel.Monitor.ProgramControl;
            control.DoubleClickTime = TimeSpan.FromMinutes(1);
            connector.Charger.UnansweredAfterStartAndStop = 4;

            control.StopAllCommand.Execute(null);
            await TestApp.WaitUntilAsync(() => session.MainViewModel.Monitor.Slots.Any(slot => slot.HasError));
            control.StopAllCommand.Execute(null);
            await TestApp.WaitUntilAsync(() => control.CanStart);

            connector.Charger.IsSetupMenuOpen.Should().BeFalse();
        });
    }

    [Fact]
    public Task StopAll_NotAcceptedInTime_IsReportedAndCanBeTriedAgain()
    {
        var connector = new TestConnector();

        return RunAsync(connector, async (session, window) =>
        {
            var control = session.MainViewModel.Monitor.ProgramControl;
            control.DoubleClickTime = TimeSpan.Zero;
            connector.Charger.StartsAndStopsToRefuse = 1;

            control.StopAllCommand.Execute(null);
            await TestApp.WaitUntilAsync(() => control.IsStopUnconfirmed);
            var texts = FindTexts(window);
            var canStop = control.CanStop;
            await StopAsync(session);

            texts.Should().Contain("The stop is not confirmed.");
            canStop.Should().BeTrue();
            control.IsStopUnconfirmed.Should().BeFalse();
        });
    }

    [Fact]
    public Task StopAll_NotAcceptedDuringStart_StaysPossibleAlthoughNoSlotIsRunning()
    {
        var connector = new TestConnector();

        return RunAsync(connector, async (session, _) =>
        {
            var monitor = session.MainViewModel.Monitor;
            var control = monitor.ProgramControl;
            control.DoubleClickTime = TimeSpan.Zero;
            await StopAsync(session);

            // Neither is accepted, and all slots keep reporting that they are not running.
            connector.Charger.StartsAndStopsToRefuse = 2;
            control.StartAllCommand.Execute(null);
            control.StopAllCommand.Execute(null);
            await TestApp.WaitUntilAsync(() => control.IsStopUnconfirmed);
            var readingCount = 0;
            session.Monitor.ReadingReceived += (_, _) => readingCount++;
            await TestApp.WaitUntilAsync(() => readingCount >= 8);
            var canStop = control.CanStop;
            var canStart = control.CanStart;
            control.StopAllCommand.Execute(null);
            await TestApp.WaitUntilAsync(() => control.CanStart);

            canStop.Should().BeTrue();
            canStart.Should().BeFalse();
            control.HasStartFailed.Should().BeFalse();
            control.IsStopUnconfirmed.Should().BeFalse();

            // Nothing was running, so this shows that the last request was sent.
            connector.Charger.IsSetupMenuOpen.Should().BeTrue();
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task StartAllAndStopAll_ConnectionJustLost_OnlySaysThatItIsLost(bool isStart)
    {
        var connector = new TestConnector();

        return RunAsync(connector, async (session, _) =>
        {
            var control = session.MainViewModel.Monitor.ProgramControl;

            if (isStart)
            {
                await StopAsync(session);
            }

            // The app does not know it yet, because the test does not wait.
            connector.Unplug();
            var isKnown = session.Monitor.State != ConnectionState.Connected;
            (isStart ? control.StartAllCommand : control.StopAllCommand).Execute(null);
            await TestApp.WaitUntilAsync(() => session.Monitor.State == ConnectionState.Lost);

            isKnown.Should().BeFalse();
            control.Rejection.Should().BeNull();
            control.HasStartFailed.Should().BeFalse();
            control.IsStopRejected.Should().BeFalse();
            control.IsStartUnconfirmed.Should().BeFalse();
            control.IsStopUnconfirmed.Should().BeFalse();
            (control.CanStart, control.CanStop).Should().Be((false, false));
        });
    }

    [Fact]
    public Task StartAll_NoAnswerToTheChecks_StartsNothingAndCanBeTriedAgain()
    {
        var connector = new TestConnector();

        return RunAsync(connector, async (session, window) =>
        {
            var control = session.MainViewModel.Monitor.ProgramControl;
            await StopAsync(session);

            // Two, because the app may be reading a slot at the moment.
            connector.Charger.DropNextResponses(2);
            control.StartAllCommand.Execute(null);
            await TestApp.WaitUntilAsync(() => control.HasStartFailed);
            var texts = FindTexts(window);
            await TestApp.WaitUntilAsync(() => control.CanStart);
            var wasRunning = control.IsRunning;
            control.StartAllCommand.Execute(null);
            await TestApp.WaitUntilAsync(() => control.IsRunning);

            texts.Should().Contain(["Nothing was started.", "The charger did not answer when its settings were checked. Try again."]);
            wasRunning.Should().BeFalse();
            control.HasStartFailed.Should().BeFalse();
        });
    }

    [Fact]
    public Task StartAndStop_ConnectedAgain_OnlyStoppingIsPossibleUntilEverySlotHasAnswered()
    {
        var connector = new TestConnector();

        return RunAsync(connector, async (session, _) =>
        {
            var control = session.MainViewModel.Monitor.ProgramControl;
            var states = new List<(bool CanStop, bool IsWaiting)>();
            connector.Unplug();
            await TestApp.WaitUntilAsync(() => session.Monitor.State == ConnectionState.Lost);
            var whileLost = (control.CanStart, control.CanStop);
            session.Monitor.ReadingReceived += (_, _) => states.Add((control.CanStop, control.IsWaiting));

            connector.IsPluggedIn = true;
            await TestApp.WaitUntilAsync(() => states.Count >= 4);

            whileLost.Should().Be((false, false));
            states.Take(4).Should().Equal((true, true), (true, true), (true, true), (true, false));
        });
    }

    [Fact]
    public Task StartAllAndStopAll_WithoutEffect_AreReportedUntilTheyWork()
    {
        var connector = new TestConnector();

        return RunAsync(connector, async (session, window) =>
        {
            var control = session.MainViewModel.Monitor.ProgramControl;
            control.ConfirmationTime = TimeSpan.FromMilliseconds(500);
            control.DoubleClickTime = TimeSpan.Zero;
            connector.Charger.IgnoresStartAndStop = true;

            control.StopAllCommand.Execute(null);
            await TestApp.WaitUntilAsync(() => control.IsStopUnconfirmed);
            var textsAfterStop = FindTexts(window);
            connector.Charger.IgnoresStartAndStop = false;
            await StopAsync(session);
            var isStopUnconfirmed = control.IsStopUnconfirmed;
            connector.Charger.IgnoresStartAndStop = true;
            control.StartAllCommand.Execute(null);
            await TestApp.WaitUntilAsync(() => control.IsStartUnconfirmed);
            var textsAfterStart = FindTexts(window);
            connector.Charger.IgnoresStartAndStop = false;
            control.StartAllCommand.Execute(null);
            await TestApp.WaitUntilAsync(() => control.IsRunning);

            textsAfterStop.Should().Contain("The stop is not confirmed.");
            isStopUnconfirmed.Should().BeFalse();
            textsAfterStart.Should().Contain("The start is not confirmed.");
            control.IsStartUnconfirmed.Should().BeFalse();
        });
    }

    [Fact]
    public Task Write_ConnectionLostAfterwards_IsNoLongerConfirmed()
    {
        var connector = new TestConnector { IsSimulated = false, AllowsWriting = true };

        return RunAsync(connector, async (session, _) =>
        {
            var sidebar = session.MainViewModel.Monitor.SlotSettings;
            connector.Charger.Insert(1, null, SimulatedCharger.CreateSettings(BatteryType.LiIon));
            await TestApp.WaitUntilAsync(() => !session.MainViewModel.Monitor.Slots[1].IsRunning);
            await SelectAsync(session, 1);
            Find(sidebar, "Charge current").Text = "0.8";
            await WriteAsync(session);
            var whileConnected = sidebar.FooterKind;

            connector.Unplug();
            await TestApp.WaitUntilAsync(() => session.Monitor.State == ConnectionState.Lost);
            var afterwards = sidebar.FooterKind;

            whileConnected.Should().Be(FooterKind.Success);
            afterwards.Should().Be(FooterKind.Information);
        });
    }

    [Fact]
    public Task StartAndStop_RunningAndStopped_FillTheUsefulButton()
    {
        return RunAsync(new TestConnector(), async (session, window) =>
        {
            var buttons = window.GetVisualDescendants().OfType<Button>().Where(x => x.Name is "StartAllButton" or "StopAllButton").ToArray();

            var whileRunning = buttons.Where(x => x.Classes.Contains("filled")).Select(x => x.Name).ToArray();
            await StopAsync(session);
            var whileStopped = buttons.Where(x => x.Classes.Contains("filled")).Select(x => x.Name).ToArray();

            whileRunning.Should().Equal("StopAllButton");
            whileStopped.Should().Equal("StartAllButton");
        });
    }

    [Fact]
    public Task StartAll_SettingsThatCannotBeChecked_StartsNothingAndShowsSlot()
    {
        var connector = new TestConnector();

        return RunAsync(connector, async (session, window) =>
        {
            var monitor = session.MainViewModel.Monitor;
            await StopAsync(session);
            connector.Charger.Insert(1, null, SimulatedCharger.CreateSettings(BatteryType.Ram));

            monitor.ProgramControl.StartAllCommand.Execute(null);
            await TestApp.WaitUntilAsync(() => monitor.ProgramControl.RejectedSlots.Count > 0);
            var texts = FindTexts(window);
            ShowRejectedSlots(session);
            await WaitUntilReadyAsync(session);

            texts.Should().Contain("Nothing was started.");
            monitor.Slots.Select(slot => slot.IsSelected).Should().Equal(false, true, false, false);
            monitor.SlotSettings.FooterTitle.Should().Be("Battery type not supported yet");
            monitor.Slots.Should().OnlyContain(slot => !slot.IsRunning);
        });
    }

    [Fact]
    public Task StartAll_SettingsReplacedAtChargerAfterWriting_StartsOnlyAfterTheyWereShown()
    {
        var connector = new TestConnector();

        return RunAsync(connector, async (session, window) =>
        {
            var monitor = session.MainViewModel.Monitor;
            await StopAsync(session);
            await SelectAsync(session, 2);
            Find(monitor.SlotSettings, "Charge current").Text = "0.8";
            await WriteAsync(session);
            var wasStartOffered = monitor.SlotSettings.IsStartOffered;

            // The sidebar notices the other battery type and shows the new settings by itself.
            connector.Charger.Insert(2, CreateBattery(), SimulatedCharger.CreateSettings(BatteryType.LiIon));
            await TestApp.WaitUntilAsync(() => Find(monitor.SlotSettings, "Charge current").Text == "1.00");
            var isStartOffered = monitor.SlotSettings.IsStartOffered;
            monitor.ProgramControl.StartAllCommand.Execute(null);
            await TestApp.WaitUntilAsync(() => monitor.ProgramControl.Rejection is not null);
            var texts = FindTexts(window);
            var running = monitor.Slots.Count(slot => slot.IsRunning);
            ShowRejectedSlots(session);
            await WaitUntilReadyAsync(session);
            var rejection = monitor.ProgramControl.Rejection;
            await TestApp.WaitUntilAsync(() => monitor.ProgramControl.CanStart);
            monitor.ProgramControl.StartAllCommand.Execute(null);
            await TestApp.WaitUntilAsync(() => monitor.Slots.All(slot => slot.IsRunning));

            wasStartOffered.Should().BeTrue();
            isStartOffered.Should().BeFalse();
            texts.Should().Contain(
                ["Nothing was started.", "The charger has other settings than those shown or written last: Slot 3. Check them before you start."]);
            running.Should().Be(0);
            rejection.Should().BeNull();
        });
    }

    [Fact]
    public Task StartAll_SettingsReplacedWithoutConnection_StartsNothing()
    {
        var connector = new TestConnector();

        return RunAsync(connector, async (session, _) =>
        {
            var monitor = session.MainViewModel.Monitor;
            await SelectAsync(session, 0);
            connector.Unplug();
            await TestApp.WaitUntilAsync(() => session.Monitor.State == ConnectionState.Lost);
            connector.IsPluggedIn = true;
            await TestApp.WaitUntilAsync(() => session.Monitor.State == ConnectionState.Connected);
            connector.Charger.Insert(0, CreateBattery(), SimulatedCharger.CreateSettings(BatteryType.LiFe));
            await StopAsync(session);

            monitor.ProgramControl.StartAllCommand.Execute(null);
            await TestApp.WaitUntilAsync(() => monitor.ProgramControl.Rejection is not null);

            (monitor.ProgramControl.Rejection?.Reason).Should().Be(StartRejectionReason.SettingsChanged);
            monitor.ProgramControl.RejectedSlots.Should().Equal(0);
        });
    }

    [Fact]
    public Task StartAll_SettingsNeverShown_StartsAllSlots()
    {
        return RunAsync(new TestConnector(), async (session, _) =>
        {
            var monitor = session.MainViewModel.Monitor;
            await StopAsync(session);

            var canStart = monitor.ProgramControl.CanStart;
            monitor.ProgramControl.StartAllCommand.Execute(null);
            await TestApp.WaitUntilAsync(() => monitor.Slots.All(slot => slot.IsRunning));

            canStart.Should().BeTrue();
            monitor.ProgramControl.Rejection.Should().BeNull();
        });
    }

    [Fact]
    public Task StartAll_NoSlotReady_IsNotOffered()
    {
        var connector = new TestConnector();

        return RunAsync(connector, async (session, _) =>
        {
            var control = session.MainViewModel.Monitor.ProgramControl;

            var whileRunning = (control.CanStart, control.StartExplanation);
            connector.Charger.Insert(1, CreateBattery());
            await TestApp.WaitUntilAsync(() => control.CanStart);
            var whileOneIsReady = (control.CanStop, control.StartExplanation);
            Enumerable.Range(0, 4).ToList().ForEach(slot => connector.Charger.Insert(slot, null));
            await TestApp.WaitUntilAsync(() => !control.CanStart && !control.IsRunning);

            whileRunning.Should().Be((false, "Every slot with a battery is already running."));
            whileOneIsReady.Should().Be((true, null));
            control.StartExplanation.Should().Be("There is no battery in the charger.");
        });
    }

    [Fact]
    public Task StartAll_BatteriesRemovedInTheMeantime_IsReportedUntilOneIsInserted()
    {
        var connector = new TestConnector();

        return RunAsync(connector, async (session, window) =>
        {
            var control = session.MainViewModel.Monitor.ProgramControl;
            await StopAsync(session);

            // Nothing is read in between, because the test does not wait.
            Enumerable.Range(0, 4).ToList().ForEach(slot => connector.Charger.Insert(slot, null));
            control.StartAllCommand.Execute(null);
            await TestApp.WaitUntilAsync(() => control.Rejection is not null && !control.IsWaiting);
            var texts = FindTexts(window);
            connector.Charger.Insert(1, CreateBattery());
            await TestApp.WaitUntilAsync(() => control.CanStart);

            texts.Should().Contain(["Nothing was started.", "There is no battery in the charger."]).And.NotContain("Show settings");
            control.Rejection.Should().BeNull();
        });
    }

    [Fact]
    public Task StartAll_SlotWithError_IsNotOfferedUntilErrorIsCleared()
    {
        var connector = new TestConnector();

        return RunAsync(connector, async (session, _) =>
        {
            var control = session.MainViewModel.Monitor.ProgramControl;
            await StopAsync(session);

            connector.Charger.SetError(1, SlotStatus.CheckVoltage);
            await TestApp.WaitUntilAsync(() => !control.CanStart);
            var explanation = control.StartExplanation;
            connector.Charger.ClearError(1);
            await TestApp.WaitUntilAsync(() => control.CanStart);

            explanation.Should().StartWith("There is still an error: Slot 2.");
            control.StartExplanation.Should().BeNull();
        });
    }

    [Theory]
    [InlineData(nameof(AppLanguage.English), "Slot 2. Take the battery out until “No battery” is shown", "There is still an error: Slot 4.")]
    [InlineData(nameof(AppLanguage.German), "Slot 2. Nimm den Akku heraus, bis „Kein Akku“ erscheint", "Es steht noch ein Fehler an: Slot 4.")]
    public Task StartAll_ConnectionToBatteryInterrupted_ExplainsWhatToDo(string language, string expected, string expectedForOthers)
    {
        var connector = new TestConnector();

        return RunAsync(connector, async (session, _) =>
        {
            var monitor = session.MainViewModel.Monitor;
            session.Settings.Change(settings => settings with { Language = Enum.Parse<AppLanguage>(language) });
            await StopAsync(session);

            connector.Charger.SetError(1, SlotStatus.BatteryBreak);
            await TestApp.WaitUntilAsync(() => monitor.Slots[1].IsFaulty);
            var explanation = monitor.ProgramControl.StartExplanation;
            connector.Charger.SetError(3, SlotStatus.CheckVoltage);
            await TestApp.WaitUntilAsync(() => monitor.Slots[3].IsFaulty);
            var explanationForBoth = monitor.ProgramControl.StartExplanation;
            connector.Charger.ClearError(1);
            connector.Charger.ClearError(3);
            await TestApp.WaitUntilAsync(() => monitor.ProgramControl.CanStart);

            explanation.Should().Contain(expected).And.NotContain(expectedForOthers);
            explanationForBoth.Should().Contain(expected).And.Contain(expectedForOthers);
        });
    }

    [Fact]
    public Task StartAll_ErrorNotKnownToTheAppYet_IsReportedUntilItIsCleared()
    {
        var connector = new TestConnector();

        return RunAsync(connector, async (session, window) =>
        {
            var monitor = session.MainViewModel.Monitor;
            await StopAsync(session);

            // Nothing is read in between, because the test does not wait.
            connector.Charger.SetError(1, SlotStatus.CheckVoltage);
            monitor.ProgramControl.StartAllCommand.Execute(null);
            await TestApp.WaitUntilAsync(() => monitor.ProgramControl.Rejection is not null);
            var texts = FindTexts(window);
            connector.Charger.ClearError(1);
            await TestApp.WaitUntilAsync(() => monitor.ProgramControl.Rejection is null);

            texts.Should().Contain("Nothing was started.").And.NotContain("Show settings");
            monitor.Slots.Should().OnlyContain(slot => !slot.IsRunning);
        });
    }

    [Fact]
    public Task StopAll_NothingRunning_IsNotOffered()
    {
        return RunAsync(new TestConnector(), async (session, _) =>
        {
            var control = session.MainViewModel.Monitor.ProgramControl;
            var whileRunning = control.CanStop;

            await StopAsync(session);

            whileRunning.Should().BeTrue();
            control.CanStop.Should().BeFalse();
            control.StopExplanation.Should().StartWith("No slot is running.");
        });
    }

    [Fact]
    public Task StopAll_FinishedInTheMeantime_SendsNothingAndSaysSo()
    {
        var connector = new TestConnector();

        return RunAsync(connector, async (session, window) =>
        {
            var control = session.MainViewModel.Monitor.ProgramControl;

            // Nothing is read in between, because the test does not wait.
            Enumerable.Range(0, 4).ToList().ForEach(slot => connector.Charger.Insert(slot, CreateBattery()));
            control.StopAllCommand.Execute(null);
            await TestApp.WaitUntilAsync(() => control.IsStopRejected);
            var texts = FindTexts(window);

            texts.Should().Contain("Nothing was stopped.");
            connector.Charger.IsSetupMenuOpen.Should().BeFalse();
        });
    }

    [Fact]
    public Task StopAll_OlderReadingArrivesAfterwards_StillSaysThatNothingWasStopped()
    {
        var connector = new TestConnector();

        return RunAsync(connector, async (session, window) =>
        {
            var control = session.MainViewModel.Monitor.ProgramControl;
            await connector.Readings.HoldNextAsync();
            Enumerable.Range(0, 4).ToList().ForEach(slot => connector.Charger.Insert(slot, CreateBattery()));
            control.StopAllCommand.Execute(null);
            await TestApp.WaitUntilAsync(() => control.IsStopRejected);

            connector.Readings.Release();
            await TestApp.WaitUntilAsync(() => !control.IsWaiting);

            control.IsStopRejected.Should().BeTrue();
            FindTexts(window).Should().Contain("Nothing was stopped.");
        });
    }

    [Fact]
    public Task StartAll_OlderReadingArrivesAfterwards_StillSaysThatNothingWasStarted()
    {
        var connector = new TestConnector();

        return RunAsync(connector, async (session, window) =>
        {
            var control = session.MainViewModel.Monitor.ProgramControl;
            await StopAsync(session);
            await connector.Readings.HoldNextAsync();
            Enumerable.Range(0, 4).ToList().ForEach(slot => connector.Charger.SetError(slot, SlotStatus.CheckVoltage));
            control.StartAllCommand.Execute(null);
            await TestApp.WaitUntilAsync(() => control.Rejection is not null);

            connector.Readings.Release();
            await TestApp.WaitUntilAsync(() => !control.IsWaiting);

            control.Rejection.Should().NotBeNull();
            FindTexts(window).Should().Contain("Nothing was started.");
        });
    }

    [Fact]
    public Task StopAll_ClickedTwice_SendsOneRequestAndReportsNothing()
    {
        var connector = new TestConnector();

        return RunAsync(connector, async (session, _) =>
        {
            var control = session.MainViewModel.Monitor.ProgramControl;

            control.StopAllCommand.Execute(null);
            await StopAsync(session);

            control.IsStopRejected.Should().BeFalse();
            connector.Charger.IsSetupMenuOpen.Should().BeFalse();
        });
    }

    [Theory]
    [InlineData(nameof(AppLanguage.English))]
    [InlineData(nameof(AppLanguage.German))]
    public Task Cards_SmallestWindowWithSidebarAndNotice_AreCompletelyVisible(string language)
    {
        var connector = new TestConnector();

        return RunAsync(connector, async (session, window) =>
        {
            session.Settings.Change(settings => settings with { Language = Enum.Parse<AppLanguage>(language) });
            window.Width = window.MinWidth;
            window.Height = window.MinHeight;
            await StopAsync(session);
            await SelectAsync(session, 0, 1, 2, 3);

            // This leads to the longest notice.
            Enumerable.Range(0, 4).ToList().ForEach(
                slot => connector.Charger.Insert(slot, CreateBattery(), SimulatedCharger.CreateSettings(BatteryType.LiHv)));
            session.MainViewModel.Monitor.ProgramControl.StartAllCommand.Execute(null);
            await TestApp.WaitUntilAsync(() => session.MainViewModel.Notices.Any(notice => notice.IsVisible));

            Dispatcher.UIThread.RunJobs();
            var cards = window.GetVisualDescendants().OfType<SlotCard>().ToArray();
            var scrollViewer = window.GetVisualDescendants().OfType<ScrollViewer>().Single(viewer => viewer.IsVisualAncestorOf(cards[0]));

            cards.Select(card => card.Bounds.Top).Distinct().Should().HaveCount(2);
            cards.Should().OnlyContain(card => GetBottom(card, scrollViewer) <= scrollViewer.Viewport.Height);
        });
    }

    [Theory]
    [InlineData(nameof(AppLanguage.English), 1100, 2)]
    [InlineData(nameof(AppLanguage.English), 1220, 1)]
    [InlineData(nameof(AppLanguage.German), 1100, 2)]
    [InlineData(nameof(AppLanguage.German), 1220, 1)]
    public Task Cards_OldVoltage_ShowAllTextsWithoutOverlap(string language, int width, int rowCount)
    {
        var connector = new TestConnector();

        return RunAsync(connector, async (session, window) =>
        {
            var monitor = session.MainViewModel.Monitor;
            session.Settings.Change(settings => settings with { Language = Enum.Parse<AppLanguage>(language) });

            // With the sidebar, these are the smallest cards in two rows and nearly the smallest ones side by side.
            window.Width = width;
            window.Height = window.MinHeight;

            // Eneloop is the longest name of a battery type.
            Enumerable.Range(0, 4).ToList().ForEach(
                slot => connector.Charger.Insert(slot, CreateBattery(), SimulatedCharger.CreateSettings(BatteryType.Eneloop)));
            await TestApp.WaitUntilAsync(() => monitor.ProgramControl.CanStart);
            monitor.ProgramControl.StartAllCommand.Execute(null);

            // The run time alone could still be the one of the previous program.
            await TestApp.WaitUntilAsync(() => monitor.Slots.All(slot => slot.IsRunning && slot.RunTime != "0:00:00"));
            await StopAsync(session);
            await TestApp.WaitUntilAsync(() => monitor.Slots.All(slot => slot.IsVoltageOld));
            await SelectAsync(session, 0);
            Dispatcher.UIThread.RunJobs();
            var cards = window.GetVisualDescendants().OfType<SlotCard>().ToArray();
            var texts = FindReadableTexts(cards[3]);

            cards.Select(card => card.Bounds.Top).Distinct().Should().HaveCount(rowCount);
            texts.Should().Contain("Eneloop").And.Contain(language == "German" ? "letzter Messwert" : "last reading");
        });
    }

    [Theory]
    [InlineData(nameof(AppLanguage.English), 1100, "Overload or short")]
    [InlineData(nameof(AppLanguage.English), 1220, "Overload or short")]
    [InlineData(nameof(AppLanguage.German), 1100, "Überlast, Kurzschluss")]
    [InlineData(nameof(AppLanguage.German), 1220, "Überlast, Kurzschluss")]
    public Task Cards_AbortedWithOldVoltage_ShowAllTextsWithoutOverlap(string language, int width, string error)
    {
        var connector = new TestConnector();

        return RunAsync(connector, async (session, window) =>
        {
            var monitor = session.MainViewModel.Monitor;
            session.Settings.Change(settings => settings with { Language = Enum.Parse<AppLanguage>(language) });
            window.Width = width;
            window.Height = window.MinHeight;
            Enumerable.Range(0, 4).ToList().ForEach(
                slot => connector.Charger.Insert(slot, CreateBattery(), SimulatedCharger.CreateSettings(BatteryType.Eneloop)));
            await TestApp.WaitUntilAsync(() => monitor.ProgramControl.CanStart);
            monitor.ProgramControl.StartAllCommand.Execute(null);

            // The run time alone could still be the one of the previous program.
            await TestApp.WaitUntilAsync(() => monitor.Slots.All(slot => slot.IsRunning && slot.RunTime != "0:00:00"));

            Enumerable.Range(0, 4).ToList().ForEach(slot => connector.Charger.SetError(slot, SlotStatus.OverloadOrShortCircuit));
            await TestApp.WaitUntilAsync(() => monitor.Slots.All(slot => slot.IsFaulty));
            Enumerable.Range(0, 4).ToList().ForEach(connector.Charger.ClearError);
            await TestApp.WaitUntilAsync(() => monitor.Slots.All(slot => slot.IsVoltageOld));
            await SelectAsync(session, 0);
            Dispatcher.UIThread.RunJobs();
            var cards = window.GetVisualDescendants().OfType<SlotCard>().ToArray();
            var scrollViewer = window.GetVisualDescendants().OfType<ScrollViewer>().Single(viewer => viewer.IsVisualAncestorOf(cards[0]));
            var texts = FindReadableTexts(cards[3]);

            texts.Should().Contain(["Eneloop", language == "German" ? "letzter Messwert" : "last reading"]);
            texts.Should().Contain(text => text.EndsWith(error));
            cards.Should().OnlyContain(card => GetBottom(card, scrollViewer) <= scrollViewer.Viewport.Height);
        });
    }

    [Fact]
    public Task AbortNotice_ConnectionLostAfterwards_StaysUntilItIsHidden()
    {
        var connector = new TestConnector();

        return RunAsync(connector, async (session, window) =>
        {
            var slot = session.MainViewModel.Monitor.Slots[1];
            var card = window.GetVisualDescendants().OfType<SlotCard>().ElementAt(1);
            var notice = card.GetVisualDescendants().OfType<Border>().Single(border => border.Name == "AbortNotice");

            // The simulated charger does not report an error then, as if it was missed.
            connector.Charger.Insert(1, null);
            await TestApp.WaitUntilAsync(() => slot.AbortText is not null);
            connector.Unplug();
            await TestApp.WaitUntilAsync(() => session.Monitor.State == ConnectionState.Lost);
            Dispatcher.UIThread.RunJobs();
            var text = slot.AbortText;
            var wasVisible = notice.IsVisible;
            var button = notice.GetVisualDescendants().OfType<Button>().Single();
            Click(window, button, button.Bounds.Center - button.Bounds.Position);

            text.Should().StartWith("Aborted at ").And.EndWith(": Connection break");
            wasVisible.Should().BeTrue();
            notice.IsVisible.Should().BeFalse();
            slot.IsSelected.Should().BeFalse();
        });
    }

    [Fact]
    public Task Sidebar_ChargerDoesNotAnswer_OffersToTryAgain()
    {
        var connector = new TestConnector();

        return RunAsync(connector, async (session, window) =>
        {
            var sidebar = session.MainViewModel.Monitor.SlotSettings;
            connector.Unplug();
            await TestApp.WaitUntilAsync(() => session.Monitor.State == ConnectionState.Lost);

            await SelectAsync(session, 0);
            Dispatcher.UIThread.RunJobs();
            var hasFailed = sidebar.HasLoadFailed;
            var button = window.GetVisualDescendants().OfType<Button>()
                .Single(button => button.IsEffectivelyVisible && button.Command == sidebar.RetryCommand);
            var iconCount = button.GetVisualDescendants().OfType<Icon>().Count();
            connector.IsPluggedIn = true;
            await TestApp.WaitUntilAsync(() => sidebar.HasSettings);

            hasFailed.Should().BeTrue();
            iconCount.Should().Be(1);
            sidebar.HasLoadFailed.Should().BeFalse();
        });
    }

    #endregion

    #region Private Methods

    private static double GetBottom(SlotCard card, ScrollViewer page)
    {
        return card.TranslatePoint(new Point(0, card.Bounds.Height), page)?.Y ?? double.PositiveInfinity;
    }

    private static Task RunAsync(TestConnector connector, Func<AppSession, MainWindow, Task> test)
    {
        return TestApp.RunAsync(async () =>
        {
            using var folder = new TemporaryFolder();
            using var stop = new CancellationTokenSource();
            var session = new AppSession(new SettingsStore(folder.SettingsFile), new PresetStore(folder.PresetsFile), new RecordingStore(folder.RecordingsFile), connector);
            session.Settings.Change(settings => settings with { PollingRate = PollingRate.HighestResolution });
            ((RechargedApp?)Application.Current)?.Attach(session);
            var window = new MainWindow { DataContext = session.MainViewModel };
            window.Show();
            var monitoring = session.Monitor.RunAsync(stop.Token);

            try
            {
                await TestApp.WaitForValuesAsync(session);
                await TestApp.WaitUntilAsync(() => !session.MainViewModel.Monitor.ProgramControl.IsWaiting);
                await test(session, window);
            }
            finally
            {
                await stop.CancelAsync();
                await monitoring;
                window.Close();
            }
        });
    }

    private static Task SelectAsync(AppSession session, params int[] slots)
    {
        var monitor = session.MainViewModel.Monitor;
        monitor.Select([.. slots.Select(slot => monitor.Slots[slot])]);

        return WaitUntilReadyAsync(session);
    }

    private static Task WaitUntilReadyAsync(AppSession session)
    {
        return TestApp.WaitUntilAsync(() => session.MainViewModel.Monitor.SlotSettings.IsReady);
    }

    private static Task StopAsync(AppSession session)
    {
        var monitor = session.MainViewModel.Monitor;
        monitor.ProgramControl.StopAllCommand.Execute(null);

        return TestApp.WaitUntilAsync(() => monitor.ProgramControl is { IsRunning: false, IsWaiting: false });
    }

    private static Task WriteAsync(AppSession session)
    {
        session.MainViewModel.Monitor.SlotSettings.WriteCommand.Execute(null);

        return WaitUntilReadyAsync(session);
    }

    /// <summary>Returns the visible texts of a card after checking that they are complete, inside the card, and not on top of each other.</summary>
    private static string[] FindReadableTexts(SlotCard card)
    {
        var texts = card.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible).ToArray();

        // The result is never null, because the texts belong to the card.
        var areas = texts.Select(text => new Rect(text.Bounds.Size).TransformToAABB(text.TransformToVisual(card)!.Value)).ToArray();
        var overlaps = areas.SelectMany((area, index) => areas.Skip(index + 1).Where(other => area.Intersects(other)));

        overlaps.Should().BeEmpty();
        areas.Should().OnlyContain(area => new Rect(card.Bounds.Size).Contains(area));

        // A text without enough room is still drawn completely, so it can cover others outside of its bounds.
        texts.Where(text => text.TextLayout.Width > text.Bounds.Width + 0.5).Select(text => text.Text).Should().BeEmpty();

        return [.. texts.Select(text => text.Text ?? "")];
    }

    private static SimulatedBattery CreateBattery() => new(BatteryType.Eneloop, 2000, 0.5);

    /// <summary>Clicks on the button in the notice that the slots were not started.</summary>
    private static void ShowRejectedSlots(AppSession session)
    {
        session.MainViewModel.Notices.Single(notice => notice.ActionText is not null && notice.IsVisible).ActionCommand?.Execute(null);
    }

    private static async Task<SlotSettings[]> ReadAsync(AppSession session, params int[] slots)
    {
        var settings = new List<SlotSettings>();

        foreach (var slot in slots)
        {
            settings.Add(await session.Monitor.ReadSettingsAsync(slot));
        }

        return [.. settings];
    }

    private static NumberField Find(SlotSettingsViewModel sidebar, string label)
    {
        return sidebar.BatteryFields
            .Concat(sidebar.MoreFields)
            .Concat(sidebar.ProtectionFields)
            .OfType<NumberField>()
            .Single(field => field.Label == label);
    }

    /// <summary>Selects an option in the combo box of a setting.</summary>
    private static void Choose(MainWindow window, string label, string text)
    {
        var box = window.GetVisualDescendants().OfType<ComboBox>().Single(box => box.DataContext is ChoiceField field && field.Label == label);
        box.SelectedItem = box.Items.OfType<SettingOption>().Single(option => option.Text == text);
        Dispatcher.UIThread.RunJobs();
    }

    private static void Click(MainWindow window, Control control, Point position)
    {
        var point = control.TranslatePoint(position, window) ?? default;
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>Returns the bars that can be seen, from top to bottom.</summary>
    private static NoticeBar[] FindNoticeBars(MainWindow window)
    {
        Dispatcher.UIThread.RunJobs();

        return [.. window.GetVisualDescendants().OfType<NoticeBar>().Where(bar => bar.IsEffectivelyVisible)];
    }

    private static Notice[] FindNotices(MainWindow window) => [.. FindNoticeBars(window).Select(bar => bar.DataContext).OfType<Notice>()];

    /// <summary>Returns only the texts that can be seen.</summary>
    private static string?[] FindTexts(Visual visual)
    {
        return [.. visual.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible).Select(text => text.Text)];
    }

    #endregion
}
