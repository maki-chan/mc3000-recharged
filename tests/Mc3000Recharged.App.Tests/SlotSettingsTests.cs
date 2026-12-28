using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Settings;
using Mc3000Recharged.App.Tests.Support;
using Mc3000Recharged.App.ViewModels;
using Mc3000Recharged.App.Views;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Protocol;
using Mc3000Recharged.Core.Simulation;

namespace Mc3000Recharged.App.Tests;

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
            await WaitUntilReadyAsync(session);
            var afterCard = monitor.Slots[0].IsSelected;
            var texts = FindTexts(window);
            var checkBox = card.GetVisualDescendants().OfType<CheckBox>().Single();
            Click(window, checkBox, new Point(10, checkBox.Bounds.Height / 2));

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

                wrong.AddRange(window.GetVisualDescendants()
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
            monitor.ProgramControl.Explanation.Should().Contain("cannot start or stop a real charger yet");
            connector.Charger.WriteCount.Should().Be(0);
            monitor.Slots[0].IsRunning.Should().BeTrue();
        });
    }

    [Fact]
    public Task Write_RealChargerInTestMode_WritesButCannotStartOrStop()
    {
        // The simulator only stands in for the real charger here.
        var connector = new TestConnector { IsSimulated = false, AllowsWriting = true };

        return RunAsync(connector, async (session, window) =>
        {
            var monitor = session.MainViewModel.Monitor;
            var settings = SimulatedCharger.CreateSettings(BatteryType.LiIon);
            connector.Charger.Insert(1, null, settings);
            await TestApp.WaitUntilAsync(() => !monitor.Slots[1].IsRunning);
            await SelectAsync(session, 1);

            Find(monitor.SlotSettings, "Charge current").Text = "0.8";
            await WriteAsync(session);
            var stored = await ReadAsync(session, 1);
            monitor.ProgramControl.StopAllCommand.Execute(null);
            monitor.ProgramControl.StartAllCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();

            stored.Should().Equal(settings with { ChargeCurrentMa = 800 });
            connector.Charger.WriteCount.Should().Be(1);
            FindTexts(window).Should().Contain("Test mode: the app can write settings to this charger.");
            monitor.SlotSettings.FooterText.Should().StartWith("The charger reports exactly these values.");
            monitor.SlotSettings.IsStartOffered.Should().BeFalse();
            monitor.ProgramControl.CanStart.Should().BeFalse();
            monitor.ProgramControl.CanStop.Should().BeFalse();
            monitor.Slots[0].IsRunning.Should().BeTrue();
            monitor.Slots[1].IsRunning.Should().BeFalse();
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
            session.MainViewModel.Notices.Single(notice => notice.ActionText is not null).ActionCommand?.Execute(null);
            await WaitUntilReadyAsync(session);

            texts.Should().Contain("Nothing was started.");
            monitor.Slots.Select(slot => slot.IsSelected).Should().Equal(false, true, false, false);
            monitor.SlotSettings.FooterTitle.Should().Be("Battery type not supported yet");
            monitor.Slots.Should().OnlyContain(slot => !slot.IsRunning);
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
            connector.Charger.Insert(1, null, SimulatedCharger.CreateSettings(BatteryType.Ram));
            session.MainViewModel.Monitor.ProgramControl.StartAllCommand.Execute(null);
            await TestApp.WaitUntilAsync(() => session.MainViewModel.Notices.Any(notice => notice.IsVisible));

            await SelectAsync(session, 0, 1, 2, 3);
            Dispatcher.UIThread.RunJobs();
            var cards = window.GetVisualDescendants().OfType<SlotCard>().ToArray();
            var scrollViewer = window.GetVisualDescendants().OfType<ScrollViewer>().Single(viewer => viewer.IsVisualAncestorOf(cards[0]));

            cards.Select(card => card.Bounds.Top).Distinct().Should().HaveCount(2);
            scrollViewer.Extent.Height.Should().BeLessThanOrEqualTo(scrollViewer.Viewport.Height);
        });
    }

    [Fact]
    public Task Sidebar_ChargerDoesNotAnswer_OffersToTryAgain()
    {
        var connector = new TestConnector();

        return RunAsync(connector, async (session, _) =>
        {
            var sidebar = session.MainViewModel.Monitor.SlotSettings;
            connector.Unplug();
            await TestApp.WaitUntilAsync(() => session.Monitor.State == ConnectionState.Lost);

            await SelectAsync(session, 0);
            var hasFailed = sidebar.HasLoadFailed;
            connector.IsPluggedIn = true;
            await TestApp.WaitUntilAsync(() => sidebar.HasSettings);

            hasFailed.Should().BeTrue();
            sidebar.HasLoadFailed.Should().BeFalse();
        });
    }

    #endregion

    #region Private Methods

    private static Task RunAsync(TestConnector connector, Func<AppSession, MainWindow, Task> test)
    {
        return TestApp.RunAsync(async () =>
        {
            using var folder = new TemporaryFolder();
            using var stop = new CancellationTokenSource();
            var session = new AppSession(new SettingsStore(folder.SettingsFile), connector);
            session.Settings.Change(settings => settings with { PollingRate = PollingRate.HighestResolution });
            ((RechargedApp?)Application.Current)?.Attach(session);
            var window = new MainWindow { DataContext = session.MainViewModel };
            window.Show();
            var monitoring = session.Monitor.RunAsync(stop.Token);

            try
            {
                await TestApp.WaitUntilAsync(() => session.MainViewModel.Monitor.Slots.All(slot => slot.HasResistance));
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

        return TestApp.WaitUntilAsync(() => !monitor.ProgramControl.IsRunning);
    }

    private static Task WriteAsync(AppSession session)
    {
        session.MainViewModel.Monitor.SlotSettings.WriteCommand.Execute(null);

        return WaitUntilReadyAsync(session);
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

    private static void Click(MainWindow window, Control control, Point position)
    {
        var point = control.TranslatePoint(position, window) ?? default;
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>Returns only the texts that can be seen.</summary>
    private static string?[] FindTexts(Visual visual)
    {
        return [.. visual.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible).Select(text => text.Text)];
    }

    #endregion
}
