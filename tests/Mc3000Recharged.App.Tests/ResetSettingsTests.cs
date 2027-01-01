using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Presets;
using Mc3000Recharged.App.Recordings;
using Mc3000Recharged.App.Settings;
using Mc3000Recharged.App.TestSupport;
using Mc3000Recharged.App.ViewModels;
using Mc3000Recharged.App.Views;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.App.Tests;

/// <summary>Tests the button that resets all settings of the app, together with its warning.</summary>
public sealed class ResetSettingsTests
{
    #region Fields

    /// <summary>Every setting has another value than after the first start.</summary>
    private static readonly AppSettings Changed = new()
    {
        Language = AppLanguage.German,
        Theme = AppTheme.Dark,
        PollingRate = PollingRate.HighResolution,
        TimeRange = TimeRange.OneHour,
        SlotChart = new ChartOptions(Quantity.Capacity, ChartLayout.ByQuantity),
        OverviewChart = new ChartOptions(Quantity.Current | Quantity.Temperature, ChartLayout.BySlot),
        RecordingChart = new ChartOptions(Quantity.Temperature, ChartLayout.ByQuantity),
        ComparisonChart = new ChartOptions(Quantity.Capacity, ChartLayout.BySlot),
        ChartMemory = ChartMemory.EightGigabytes,
    };

    #endregion

    #region Properties

    public static TheoryData<string> SettingNames => [.. GetProperties(typeof(AppSettings)).Select(property => property.Name)];

    #endregion

    #region Public Methods

    /// <summary>If this fails, there is a new setting. Add it above, and check that the app applies its default after a reset.</summary>
    [Fact]
    public void Changed_EverySetting_DiffersFromItsDefault()
    {
        var defaults = new AppSettings();

        var same = FindSame(Changed, defaults)
            .Concat(FindSame(Changed.SlotChart, defaults.SlotChart))
            .Concat(FindSame(Changed.OverviewChart, defaults.OverviewChart))
            .Concat(FindSame(Changed.RecordingChart, defaults.RecordingChart))
            .Concat(FindSame(Changed.ComparisonChart, defaults.ComparisonChart));

        SettingNames.Should().HaveCountGreaterThan(1);
        same.Should().BeEmpty();
    }

    [Theory]
    [MemberData(nameof(SettingNames))]
    public Task Reset_OnlyOneSettingChanged_ResetsIt(string name)
    {
        return RunAsync((session, window, _) =>
        {
            var changed = new AppSettings();
            var property = GetProperties(typeof(AppSettings)).Single(property => property.Name == name);
            property.SetValue(changed, property.GetValue(Changed));
            session.Settings.Change(_ => changed);
            OpenAdvanced(session, window);

            var isEnabled = Find<Button>(window, "RequestResetButton").IsEffectivelyEnabled;
            Click(window, Find<Button>(window, "RequestResetButton"));
            Click(window, Find<Button>(window, "ResetButton"));

            changed.Should().NotBe(new AppSettings());
            isEnabled.Should().BeTrue();
            session.Settings.Current.Should().Be(new AppSettings());
        });
    }

    [Fact]
    public Task Reset_Confirmed_AppliesAllDefaults()
    {
        return RunAsync((session, window, _) =>
        {
            session.Settings.Change(_ => Changed);
            var monitor = session.MainViewModel.Monitor;
            OpenAdvanced(session, window);

            Click(window, Find<Button>(window, "RequestResetButton"));
            Click(window, Find<Button>(window, "ResetButton"));

            session.Settings.Current.Should().Be(new AppSettings());
            FindTexts(window).Should().Contain(["Reset settings", "All settings already have their defaults."]);
            Application.Current?.RequestedThemeVariant.Should().Be(ThemeVariant.Default);
            session.Monitor.PollingRate.Should().Be(PollingRate.Standard);
            session.HistoryLimiter.MaximumBytes.Should().Be(ChartMemory.OneGigabyte.Bytes);
            (monitor.SlotChart.Chart.Quantities, monitor.SlotChart.Chart.Layout).Should().Be((Quantity.All, ChartLayout.Mixed));
            (monitor.OverviewChart.Chart.Quantities, monitor.OverviewChart.Chart.Layout).Should().Be((Quantity.Voltage, ChartLayout.Mixed));
            monitor.SlotChart.Chart.Range.Should().Be(TimeRange.ThreeHours.Duration);
            monitor.OverviewChart.Chart.Range.Should().Be(TimeRange.ThreeHours.Duration);
            Find<Button>(window, "RequestResetButton").IsEffectivelyEnabled.Should().BeFalse();
            Find<Button>(window, "DoneButton").IsFocused.Should().BeTrue();
        });
    }

    [Fact]
    public Task Reset_Confirmed_SavesDefaultsForTheNextStart()
    {
        return RunAsync((session, window, folder) =>
        {
            using var otherFolder = new TemporaryFolder();
            new SettingsStore(otherFolder.SettingsFile).TrySave(new AppSettings());
            session.Settings.Change(_ => Changed);
            var before = new AppSession(new SettingsStore(folder.SettingsFile), new PresetStore(folder.PresetsFile), new RecordingStore(folder.RecordingsFile), new TestConnector());
            OpenAdvanced(session, window);

            Click(window, Find<Button>(window, "RequestResetButton"));
            Click(window, Find<Button>(window, "ResetButton"));
            var after = new AppSession(new SettingsStore(folder.SettingsFile), new PresetStore(folder.PresetsFile), new RecordingStore(folder.RecordingsFile), new TestConnector());

            before.Settings.Current.Should().Be(Changed);
            after.Settings.Current.Should().Be(new AppSettings());

            // A missing or damaged file would lead to the defaults as well.
            File.ReadAllText(folder.SettingsFile).Should().Be(File.ReadAllText(otherFolder.SettingsFile));
        });
    }

    [Fact]
    public Task Reset_FileNotWritable_AppliesDefaultsAndTellsTheUser()
    {
        return RunAsync((session, window, folder) =>
        {
            session.Settings.Change(_ => Changed);

            // A folder with the name of the new file, which only replaces the old one when it is complete.
            Directory.CreateDirectory(folder.SettingsFile + ".new");
            OpenAdvanced(session, window);

            Click(window, Find<Button>(window, "RequestResetButton"));
            Click(window, Find<Button>(window, "ResetButton"));

            session.Settings.Current.Should().Be(new AppSettings());
            FindTexts(window).Should().Contain("Changes apply at once, but could not be saved.");
            new SettingsStore(folder.SettingsFile).Load().Should().Be(Changed);
        });
    }

    /// <summary>
    /// The most important test of this feature: resetting the app must never write to the charger, and never start or stop it. This is
    /// checked where the requests leave the app. Every command that does not only read is forbidden, even an unknown one. Never weaken
    /// this test to make a change pass.
    /// </summary>
    /// <param name="isRunning">A running slot cannot be written, and an idle one cannot be stopped, so both have to be checked.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task Reset_ChargerCanBeWritten_OnlyReadsFromIt(bool isRunning)
    {
        // The simulator stands in for a real charger that may be written.
        var connector = new TestConnector { IsSimulated = false, AllowsWriting = true };

        return RunAsync(connector, async (session, window, _) =>
        {
            session.Settings.Change(_ => Changed with { Language = AppLanguage.English });
            var monitor = session.MainViewModel.Monitor;
            await TestApp.WaitUntilAsync(() => monitor.Slots.All(slot => slot.HasResistance) && !monitor.ProgramControl.IsWaiting);

            if (!isRunning)
            {
                monitor.ProgramControl.StopAllCommand.Execute(null);
                await TestApp.WaitUntilAsync(() => monitor.ProgramControl is { IsRunning: false, IsWaiting: false });

                // Settings that already have the wanted values are not sent, so no slot may have the usual ones.
                foreach (var (slot, settings) in (await ReadSlotsAsync(session)).Index())
                {
                    await session.Monitor.WriteSettingsAsync(slot, settings, settings with { ChargeCurrentMa = settings.ChargeCurrentMa + 100 });
                }
            }

            // The user is just changing a slot behind the dialog, but has not written it yet.
            monitor.Select([monitor.Slots[0]]);
            await TestApp.WaitUntilAsync(() => monitor.SlotSettings.IsReady);
            var field = monitor.SlotSettings.BatteryFields.Concat(monitor.SlotSettings.MoreFields).OfType<NumberField>()
                .Single(field => field.Label == "Charge current");
            field.Text = "0.8";
            var before = await ReadSlotsAsync(session);
            var counts = monitor.Slots.Select(slot => slot.Readings.Count).ToArray();
            var writeCount = connector.Charger.WriteCount;
            connector.Commands.Clear();

            OpenAdvanced(session, window);
            Click(window, Find<Button>(window, "RequestResetButton"));
            Click(window, Find<Button>(window, "CancelResetButton"));
            Click(window, Find<Button>(window, "RequestResetButton"));
            Click(window, Find<Button>(window, "ResetButton"));
            Click(window, Find<Button>(window, "DoneButton"));

            // Every slot is read twice, so a request that is sent a little later is found as well.
            var readingCount = 0;
            session.Monitor.ReadingReceived += (_, _) => readingCount++;
            await TestApp.WaitUntilAsync(() => readingCount >= 8);
            var after = await ReadSlotsAsync(session);
            var commands = connector.Commands.ToArray();

            session.Settings.Current.Should().Be(new AppSettings());
            commands.Should().Contain(ChargerCommand.ReadLive);
            commands.Should().BeSubsetOf([ChargerCommand.ReadLive, ChargerCommand.ReadSettings, ChargerCommand.ReadSystem]);
            connector.Charger.WriteCount.Should().Be(writeCount);
            after.Should().Equal(before);
            monitor.ProgramControl.IsRunning.Should().Be(isRunning);
            monitor.SlotSettings.CanDiscard.Should().BeTrue();
            field.Text.Should().Be("0.8");
            monitor.Slots.Select((slot, index) => slot.Readings.Count >= counts[index]).Should().OnlyContain(isKept => isKept);

            // The charger would have accepted a request, and it would have been found. Otherwise, this test would prove nothing.
            if (isRunning)
            {
                await session.Monitor.StopAllAsync();
            }
            else
            {
                await session.Monitor.WriteSettingsAsync(0, before[0], before[0] with { ChargeCurrentMa = 800 });
            }

            connector.Commands.Should().Contain(isRunning ? ChargerCommand.StopAll : ChargerCommand.WriteSettings);
        });
    }

    /// <summary>Resetting the app must never delete the presets, neither in the app nor in their file.</summary>
    [Fact]
    public Task Reset_WithPresets_KeepsAllOfThem()
    {
        return RunAsync((session, window, folder) =>
        {
            session.Settings.Change(_ => Changed with { Language = AppLanguage.English });
            session.Presets.Add(new Preset("Eneloop AA", 2000, PresetDefaults.Create(TemperatureUnit.Celsius)));
            session.Presets.Add(new Preset("Eneloop AAA", 800, PresetDefaults.Create(TemperatureUnit.Fahrenheit)));
            var before = session.Presets.Presets.ToArray();
            var content = File.ReadAllText(folder.PresetsFile);
            OpenAdvanced(session, window);

            Click(window, Find<Button>(window, "RequestResetButton"));
            var warning = FindTexts(window);
            Click(window, Find<Button>(window, "ResetButton"));

            warning.Should().Contain(text => text != null && text.Contains("your presets are kept"));
            session.Settings.Current.Should().Be(new AppSettings());
            session.Presets.Presets.Should().Equal(before);
            File.ReadAllText(folder.PresetsFile).Should().Be(content);
            new PresetStore(folder.PresetsFile).Load().Should().Equal(before);
        });
    }

    [Fact]
    public Task Reset_ClickedOnce_OnlyWarns()
    {
        return RunAsync((session, window, _) =>
        {
            session.Settings.Change(_ => Changed);
            OpenAdvanced(session, window);
            var done = Find<Button>(window, "DoneButton");
            var position = done.TranslatePoint(default, window);

            Click(window, Find<Button>(window, "RequestResetButton"));
            var warning = FindTexts(window);
            var positionWithWarning = done.TranslatePoint(default, window);
            var isCancelFocused = Find<Button>(window, "CancelResetButton").IsFocused;
            var settings = session.Settings.Current;
            Click(window, Find<Button>(window, "CancelResetButton"));

            settings.Should().Be(Changed);
            warning.Should().Contain("Alle Einstellungen der App zurücksetzen?");
            warning.Should().Contain(text => text != null && text.Contains("von 8\u00A0GB auf 1\u00A0GB") && text.Contains("Englisch"));
            isCancelFocused.Should().BeTrue();

            // The dialog keeps its size.
            positionWithWarning.Should().Be(position);
            FindTexts(window).Should().NotContain("Alle Einstellungen der App zurücksetzen?");
            session.Settings.Current.Should().Be(Changed);
        });
    }

    [Fact]
    public Task Warning_LowerLimitAndEnglish_DoesNotMentionThem()
    {
        return RunAsync((session, window, _) =>
        {
            session.Settings.Change(settings => settings with { ChartMemory = ChartMemory.HalfGigabyte });
            OpenAdvanced(session, window);

            Click(window, Find<Button>(window, "RequestResetButton"));

            FindTexts(window).Should().Contain("Your current settings will be lost, but your presets are kept. This cannot be undone.");
        });
    }

    [Fact]
    public Task Escape_WarningVisible_OnlyClosesTheWarning()
    {
        return RunAsync((session, window, _) =>
        {
            session.Settings.Change(_ => Changed);
            OpenAdvanced(session, window);
            Click(window, Find<Button>(window, "RequestResetButton"));

            Press(window, PhysicalKey.Escape);
            var (isOpen, isWarning) = (session.MainViewModel.IsSettingsOpen, session.MainViewModel.Settings.IsResetWarningVisible);
            Press(window, PhysicalKey.Escape);

            // The second one only works if the dialog still has the focus.
            (isOpen, isWarning).Should().Be((true, false));
            session.MainViewModel.IsSettingsOpen.Should().BeFalse();
            session.Settings.Current.Should().Be(Changed);
        });
    }

    [Fact]
    public Task Close_WarningVisible_IsGoneTheNextTime()
    {
        return RunAsync((session, window, _) =>
        {
            session.Settings.Change(_ => Changed);
            OpenAdvanced(session, window);
            Click(window, Find<Button>(window, "RequestResetButton"));

            Click(window, Find<Button>(window, "DoneButton"));
            OpenAdvanced(session, window);

            session.MainViewModel.Settings.IsResetWarningVisible.Should().BeFalse();
            session.Settings.Current.Should().Be(Changed);
        });
    }

    [Fact]
    public Task Enter_PressedTwice_DoesNotReset()
    {
        return RunAsync((session, window, _) =>
        {
            session.Settings.Change(_ => Changed);
            OpenAdvanced(session, window);
            Find<Button>(window, "RequestResetButton").Focus();

            Press(window, PhysicalKey.Enter);
            var isWarning = session.MainViewModel.Settings.IsResetWarningVisible;
            Press(window, PhysicalKey.Enter);

            isWarning.Should().BeTrue();
            session.MainViewModel.Settings.IsResetWarningVisible.Should().BeFalse();
            session.MainViewModel.IsSettingsOpen.Should().BeTrue();
            session.Settings.Current.Should().Be(Changed);
        });
    }

    [Fact]
    public Task Category_LeftWithWarning_WithdrawsIt()
    {
        return RunAsync((session, window, _) =>
        {
            session.Settings.Change(_ => Changed);
            OpenAdvanced(session, window);
            Click(window, Find<Button>(window, "RequestResetButton"));

            var general = Find<RadioButton>(window, "GeneralCategory");
            Click(window, general);
            var isFocused = general.IsFocused;
            Click(window, Find<RadioButton>(window, "AdvancedCategory"));

            isFocused.Should().BeTrue();
            session.MainViewModel.Settings.IsResetWarningVisible.Should().BeFalse();
            session.Settings.Current.Should().Be(Changed);
        });
    }

    [Fact]
    public Task Warning_SettingsChangedMeanwhile_DoesNotComeBack()
    {
        return RunAsync((session, _, _) =>
        {
            var settings = session.MainViewModel.Settings;
            session.Settings.Change(_ => Changed);
            settings.RequestResetCommand.Execute(null);

            session.Settings.Change(_ => new AppSettings());
            session.Settings.Change(_ => Changed);

            settings.IsResetWarningVisible.Should().BeFalse();
        });
    }

    #endregion

    #region Private Methods

    private static Task RunAsync(Action<AppSession, MainWindow, TemporaryFolder> test)
    {
        // Without a charger, because these tests only concern the app.
        return RunAsync(new TestConnector { IsPluggedIn = false }, (session, window, folder) =>
        {
            test(session, window, folder);

            return Task.CompletedTask;
        });
    }

    private static Task RunAsync(TestConnector connector, Func<AppSession, MainWindow, TemporaryFolder, Task> test)
    {
        return TestApp.RunAsync(async () =>
        {
            using var folder = new TemporaryFolder();
            using var stop = new CancellationTokenSource();
            var session = new AppSession(new SettingsStore(folder.SettingsFile), new PresetStore(folder.PresetsFile), new RecordingStore(folder.RecordingsFile), connector);
            ((RechargedApp?)Application.Current)?.Attach(session);
            var window = new MainWindow { DataContext = session.MainViewModel };
            window.Show();
            var monitoring = session.Monitor.RunAsync(stop.Token);

            try
            {
                await test(session, window, folder);
            }
            finally
            {
                await stop.CancelAsync();
                await monitoring;
                window.Close();
            }
        });
    }

    private static PropertyInfo[] GetProperties(Type type)
    {
        return
        [
            .. type.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .Where(property => property.Name != "EqualityContract"),
        ];
    }

    private static IEnumerable<string> FindSame<T>(T first, T second)
    {
        return GetProperties(typeof(T))
            .Where(property => Equals(property.GetValue(first), property.GetValue(second)))
            .Select(property => property.Name);
    }

    private static async Task<SlotSettings[]> ReadSlotsAsync(AppSession session)
    {
        var settings = new List<SlotSettings>();

        foreach (var slot in Enumerable.Range(0, session.MainViewModel.Monitor.Slots.Count))
        {
            settings.Add(await session.Monitor.ReadSettingsAsync(slot));
        }

        return [.. settings];
    }

    private static void Press(MainWindow window, PhysicalKey key)
    {
        window.KeyPressQwerty(key, RawInputModifiers.None);
        window.KeyReleaseQwerty(key, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();
    }

    private static void OpenAdvanced(AppSession session, MainWindow window)
    {
        session.MainViewModel.OpenSettingsCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        Click(window, Find<RadioButton>(window, "AdvancedCategory"));
    }

    private static T Find<T>(MainWindow window, string name)
        where T : Control
    {
        return window.GetVisualDescendants().OfType<SettingsDialog>().Single().GetVisualDescendants().OfType<T>().Single(control => control.Name == name);
    }

    /// <summary>Returns only the texts of the dialog that can be seen.</summary>
    private static string?[] FindTexts(MainWindow window)
    {
        return
        [
            .. window.GetVisualDescendants().OfType<SettingsDialog>().Single().GetVisualDescendants().OfType<TextBlock>()
                .Where(text => text.IsEffectivelyVisible)
                .Select(text => text.Text),
        ];
    }

    private static void Click(MainWindow window, Control control)
    {
        var center = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window) ?? default;
        window.MouseDown(center, MouseButton.Left);
        window.MouseUp(center, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    #endregion
}
