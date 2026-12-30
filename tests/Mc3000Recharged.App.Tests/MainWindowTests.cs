using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Mc3000Recharged.App.Connection;
using Mc3000Recharged.App.Controls;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Presets;
using Mc3000Recharged.App.Settings;
using Mc3000Recharged.App.Tests.Support;
using Mc3000Recharged.App.ViewModels;
using Mc3000Recharged.App.Views;
using Mc3000Recharged.Core;
using Mc3000Recharged.Core.Enums;

namespace Mc3000Recharged.App.Tests;

/// <summary>Tests the whole app with the simulated charger, but without real windows.</summary>
public sealed class MainWindowTests
{
    #region Public Methods

    [Fact]
    public Task Window_SimulatedCharger_ShowsLiveValuesOfAllSlots()
    {
        return RunAsync(new TestConnector(), async (_, window) =>
        {
            await WaitForValuesAsync(window);

            var cards = window.GetVisualDescendants().OfType<SlotCard>().Select(FindTexts).ToArray();

            cards.Should().HaveCount(4);
            cards[0].Should().Contain(["Slot 1", "Li-ion", "Charging", "1.00 A", "45 mΩ"]);
            cards[1].Should().Contain(["Slot 2", "Li-ion", "Discharging", "0.50 A"]);
            cards[2].Should().Contain(["Slot 3", "Eneloop", "Charging"]);
            cards[3].Should().Contain(["Slot 4", "LiFe", "Discharging"]);
            FindTexts(window).Should().Contain(["Simulated MC3000", "Firmware 1.25", "Polling rate: Standard"]);
        });
    }

    [Fact]
    public Task Window_WithoutCharger_ExplainsHowToConnect()
    {
        return RunAsync(new TestConnector { IsPluggedIn = false }, (_, window) =>
        {
            var texts = FindTexts(window);

            texts.Should().Contain(["No charger connected", "Not connected"]);
            texts.Should().Contain(text => text != null && text.StartsWith("Connect the MC3000 by USB"));
            texts.Should().NotContain("Slot 1");

            return Task.CompletedTask;
        });
    }

    [Fact]
    public Task Window_RealCharger_IsNotCalledSimulated()
    {
        // The simulator only stands in for the real charger here.
        return RunAsync(new TestConnector { IsSimulated = false }, async (_, window) =>
        {
            await WaitForValuesAsync(window);

            var texts = FindTexts(window);

            texts.Should().Contain("MC3000 connected by USB").And.NotContain("Simulated MC3000");
        });
    }

    [Fact]
    public Task Window_LanguageChanged_SwitchesTextsAndNumbersAtOnce()
    {
        return RunAsync(new TestConnector(), async (session, window) =>
        {
            await WaitForValuesAsync(window);

            session.MainViewModel.Settings.SelectedLanguage = session.MainViewModel.Settings.Languages[1];
            Dispatcher.UIThread.RunJobs();
            var texts = FindTexts(window);

            texts.Should().Contain(["Aufzeichnungen", "Lädt", "Innenwiderstand", "3 Stunden", "0,50 A", "Abfragerate: Standard"]);
            texts.Should().NotContain(["Recordings", "Charging", "3 hours", "0.50 A"]);
        });
    }

    [Fact]
    public Task Window_ThemeChanged_SwitchesColors()
    {
        return RunAsync(new TestConnector { IsPluggedIn = false }, (session, window) =>
        {
            session.Settings.Change(settings => settings with { Theme = AppTheme.Dark });
            var dark = window.ActualThemeVariant;
            session.Settings.Change(settings => settings with { Theme = AppTheme.Light });
            var light = window.ActualThemeVariant;
            session.Settings.Change(settings => settings with { Theme = AppTheme.System });
            var requested = Application.Current?.RequestedThemeVariant;

            dark.Should().Be(ThemeVariant.Dark);
            light.Should().Be(ThemeVariant.Light);
            requested.Should().Be(ThemeVariant.Default);

            return Task.CompletedTask;
        });
    }

    [Fact]
    public Task Window_PageSelected_ShowsPage()
    {
        return RunAsync(new TestConnector { IsPluggedIn = false }, (session, window) =>
        {
            session.MainViewModel.Pages[1].IsSelected = true;
            Dispatcher.UIThread.RunJobs();
            var recordings = FindTexts(window);
            session.MainViewModel.Pages[0].IsSelected = true;
            Dispatcher.UIThread.RunJobs();
            var monitor = FindTexts(window);

            recordings.Should().Contain("This page follows in a later version.").And.NotContain("No charger connected");
            monitor.Should().Contain("No charger connected").And.NotContain("This page follows in a later version.");

            return Task.CompletedTask;
        });
    }

    [Fact]
    public Task Window_Pages_HaveTextAndOwnIcon()
    {
        return RunAsync(new TestConnector { IsPluggedIn = false }, (_, window) =>
        {
            var pages = window.GetVisualDescendants().OfType<RadioButton>().Where(x => x.GroupName == "Pages").ToArray();
            var icons = pages.SelectMany(page => page.GetVisualDescendants().OfType<Icon>()).Select(icon => icon.Data).ToArray();

            pages.SelectMany(FindTexts).Should().Equal("Monitor", "Recordings", "Presets");
            icons.Should().HaveCount(3).And.OnlyHaveUniqueItems().And.NotContainNulls();

            return Task.CompletedTask;
        });
    }

    [Fact]
    public Task SettingsDialog_OptionClicked_SavesAndEscapeCloses()
    {
        return RunAsync(new TestConnector { IsPluggedIn = false }, (session, window) =>
        {
            session.MainViewModel.OpenSettingsCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();

            Click(window, FindRadioButtons(window).Single(x => x.Name == "ConnectionCategory"));
            Click(window, FindRadioButtons(window).Single(x => x.DataContext is Choice { IsNotRecommended: true }));
            var hint = session.MainViewModel.Settings.PollingRates[2].Hint;
            window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();

            session.Settings.Current.PollingRate.Should().Be(PollingRate.HighestResolution);
            session.Monitor.PollingRate.Should().Be(PollingRate.HighestResolution);
            session.MainViewModel.Settings.PollingRates.Count(rate => rate.IsSelected).Should().Be(1);
            hint.Should().Be("Every 50 ms, 5 values per slot and second");
            session.MainViewModel.IsSettingsOpen.Should().BeFalse();

            return Task.CompletedTask;
        });
    }

    [Fact]
    public Task SettingsDialog_ChartMemoryClicked_AppliesAtOnce()
    {
        return RunAsync(new TestConnector { IsPluggedIn = false }, (session, window) =>
        {
            var before = session.HistoryLimiter.MaximumBytes;
            session.MainViewModel.OpenSettingsCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();

            Click(window, FindRadioButtons(window).Single(x => x.Name == "ChartsCategory"));
            var options = FindRadioButtons(window).Where(x => x is { DataContext: Choice, IsEffectivelyVisible: true }).ToArray();
            Click(window, options[0]);

            before.Should().Be(1L << 30);
            options.SelectMany(FindTexts).Where(text => text?.EndsWith('B') == true).Should().Equal("64 MB", "128 MB", "256 MB", "512 MB", "1 GB", "2 GB", "4 GB", "8 GB");
            session.Settings.Current.ChartMemory.Should().Be(ChartMemory.SixteenthGigabyte);
            session.HistoryLimiter.MaximumBytes.Should().Be(1L << 26);

            return Task.CompletedTask;
        });
    }

    [Fact]
    public Task SettingsDialog_EachLanguage_ShowsVersion()
    {
        return RunAsync(new TestConnector { IsPluggedIn = false }, (session, window) =>
        {
            session.MainViewModel.OpenSettingsCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            var dialog = window.GetVisualDescendants().OfType<SettingsDialog>().Single();

            var english = FindTexts(dialog);
            session.MainViewModel.Settings.SelectedLanguage = session.MainViewModel.Settings.Languages[1];
            Dispatcher.UIThread.RunJobs();
            var german = FindTexts(dialog);

            english.Should().Contain($"Version {ProductVersion.Current}");
            german.Should().Contain($"Version {ProductVersion.Current}");

            return Task.CompletedTask;
        });
    }

    [Fact]
    public Task SettingsDialog_CategorySelected_ShowsOnlyItsSettings()
    {
        return RunAsync(new TestConnector { IsPluggedIn = false }, (session, window) =>
        {
            session.MainViewModel.OpenSettingsCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            var dialog = window.GetVisualDescendants().OfType<SettingsDialog>().Single();

            var general = FindTexts(dialog);
            Click(window, FindRadioButtons(dialog).Single(x => x.Name == "ConnectionCategory"));
            var connection = FindTexts(dialog);

            general.Should().Contain(["General", "Connection", "Appearance", "Language"]).And.NotContain("Polling rate");
            connection.Should().Contain(["General", "Connection", "Polling rate"]).And.NotContain(["Appearance", "Language"]);

            return Task.CompletedTask;
        });
    }

    [Fact]
    public Task SettingsDialog_HighestResolution_ExplainsWhyItIsNotRecommended()
    {
        return RunAsync(new TestConnector { IsPluggedIn = false }, (session, window) =>
        {
            session.MainViewModel.OpenSettingsCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            Click(window, FindRadioButtons(window).Single(x => x.Name == "ConnectionCategory"));

            var dialog = window.GetVisualDescendants().OfType<SettingsDialog>().Single();
            var tips = dialog.GetVisualDescendants()
                .OfType<StackPanel>()
                .Where(panel => panel.IsEffectivelyVisible)
                .Select(ToolTip.GetTip)
                .OfType<string>();

            tips.Should().ContainSingle().Which.Should().Contain("averages").And.EndWith("High Resolution is enough in almost all cases.");

            return Task.CompletedTask;
        });
    }

    [Fact]
    public Task Monitor_PollingRateChanged_GoesOnWithSameCharger()
    {
        var connector = new TestConnector();

        return RunAsync(connector, async (session, window) =>
        {
            await WaitForValuesAsync(window);
            var readings = 0;
            session.Monitor.ReadingReceived += (_, _) => readings++;

            session.Settings.Change(settings => settings with { PollingRate = PollingRate.HighestResolution });
            await TestApp.WaitUntilAsync(() => readings > 8);

            session.Monitor.State.Should().Be(ConnectionState.Connected);
            FindTexts(window).Should().Contain("Polling rate: Highest Resolution");
        });
    }

    [Fact]
    public Task Monitor_MissingAnswer_WarnsUntilNextAnswer()
    {
        var connector = new TestConnector();

        return RunAsync(connector, async (session, window) =>
        {
            await WaitForValuesAsync(window);

            connector.Charger.DropNextResponses(1);
            await TestApp.WaitUntilAsync(() => session.MainViewModel.WarningText is not null);
            var warning = session.MainViewModel.WarningText;
            await TestApp.WaitUntilAsync(() => session.MainViewModel.WarningText is null);

            warning.Should().MatchRegex("^Slot [1-4] did not answer$");
            session.Monitor.State.Should().Be(ConnectionState.Connected);
        });
    }

    [Fact]
    public Task Monitor_ConnectionLost_KeepsLastValuesButMarksThem()
    {
        var connector = new TestConnector();

        return RunAsync(connector, async (session, window) =>
        {
            await WaitForValuesAsync(window);

            var temperature = session.MainViewModel.ChargerTemperatureText;
            connector.Unplug();
            await TestApp.WaitUntilAsync(() => session.Monitor.State == ConnectionState.Lost);

            FindTexts(window).Should().Contain(["Connection lost", "Slot 1", "Charging"]);
            temperature.Should().NotBeNull();
            session.MainViewModel.ChargerTemperatureText.Should().BeNull();
            session.MainViewModel.Monitor.IsConnected.Should().BeFalse();
            session.MainViewModel.Monitor.HasCharger.Should().BeTrue();
        });
    }

    [Theory]
    [InlineData(true, false, "UsbIcon")]
    [InlineData(false, false, "UsbOffIcon")]
    [InlineData(true, true, "FlaskConicalIcon")]
    public Task StatusBar_EachConnection_HasOwnIcon(bool isPluggedIn, bool isSimulated, string expected)
    {
        var connector = new TestConnector { IsPluggedIn = isPluggedIn, IsSimulated = isSimulated };

        return RunAsync(connector, async (session, window) =>
        {
            await TestApp.WaitUntilAsync(() => connector.Attempts > 0 && session.MainViewModel.Monitor.IsConnected == isPluggedIn);

            var icon = window.GetVisualDescendants().OfType<Icon>().Single(x => x.Name == "ConnectionIcon");

            icon.Data.Should().NotBeNull().And.BeSameAs(window.FindResource(expected));
        });
    }

    [Fact]
    public Task Notice_ConnectionLost_StaysOnEveryPageUntilConnectedAgain()
    {
        const string title = "The connection to the charger was lost.";
        var connector = new TestConnector();

        return RunAsync(connector, async (session, window) =>
        {
            await WaitForValuesAsync(window);
            var before = FindTexts(window);

            connector.Unplug();
            await TestApp.WaitUntilAsync(() => session.Monitor.State == ConnectionState.Lost);
            var whileLost = FindTexts(window);
            session.MainViewModel.Pages[1].IsSelected = true;
            Dispatcher.UIThread.RunJobs();
            var onOtherPage = FindTexts(window);
            connector.IsPluggedIn = true;
            await TestApp.WaitUntilAsync(() => session.Monitor.State == ConnectionState.Connected);
            var after = FindTexts(window);

            before.Should().NotContain(title);
            whileLost.Should().Contain(title);
            onOtherPage.Should().Contain(title);
            after.Should().NotContain(title);
        });
    }

    #endregion

    #region Private Methods

    private static Task RunAsync(IChargerConnector connector, Func<AppSession, MainWindow, Task> test)
    {
        return TestApp.RunAsync(async () =>
        {
            using var folder = new TemporaryFolder();
            using var stop = new CancellationTokenSource();
            var session = new AppSession(new SettingsStore(folder.SettingsFile), new PresetStore(folder.PresetsFile), connector);
            ((RechargedApp?)Application.Current)?.Attach(session);
            var window = new MainWindow { DataContext = session.MainViewModel };
            window.Show();
            var monitoring = session.Monitor.RunAsync(stop.Token);

            try
            {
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

    private static Task WaitForValuesAsync(MainWindow window)
    {
        var slots = ((MainViewModel?)window.DataContext)?.Monitor.Slots ?? [];

        return TestApp.WaitUntilAsync(() => slots.All(slot => slot.HasResistance));
    }

    private static IEnumerable<RadioButton> FindRadioButtons(Visual visual) => visual.GetVisualDescendants().OfType<RadioButton>();

    private static void Click(MainWindow window, RadioButton button)
    {
        var center = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window) ?? default;
        window.MouseDown(center, MouseButton.Left);
        window.MouseUp(center, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>Returns only the texts that can be seen.</summary>
    private static string?[] FindTexts(Visual visual)
    {
        return [.. visual.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible).Select(text => text.Text)];
    }

    #endregion
}
