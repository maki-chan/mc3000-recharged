using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Mc3000Recharged.App.Charts;
using Mc3000Recharged.App.ChartTests.Support;
using Mc3000Recharged.App.Controls;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Presets;
using Mc3000Recharged.App.Recordings;
using Mc3000Recharged.App.Settings;
using Mc3000Recharged.App.TestSupport;
using Mc3000Recharged.App.ViewModels;
using Mc3000Recharged.App.Views;
using Mc3000Recharged.Core.Enums;
using SkiaSharp;

namespace Mc3000Recharged.App.ChartTests;

/// <summary>Tests the page with the large chart of one slot in the whole app, but without real windows.</summary>
public sealed class SlotChartTests
{
    #region Public Methods

    [Fact]
    public Task ChartButton_Clicked_ReplacesCardsUntilTheUserGoesBack()
    {
        return RunAsync((session, window) =>
        {
            var cards = window.GetVisualDescendants().OfType<SlotCard>().ToArray();

            ClickButton(cards[2], "Slot chart");
            var texts = FindTexts(window);
            var areCardsVisible = cards.Any(card => card.IsEffectivelyVisible);
            ClickButton(window, "Back to all slots");

            texts.Should().Contain(["Eneloop", "Energy", "Power", "3 hours", "Edit settings"]);
            session.MainViewModel.Monitor.SlotChart.Slots.Select(slot => slot.IsSelected).Should().Equal(false, false, true, false);
            areCardsVisible.Should().BeFalse();
            cards.Should().OnlyContain(card => card.IsEffectivelyVisible);
            session.MainViewModel.Monitor.HasSelection.Should().BeFalse();
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Sparkline_DoubleClicked_OpensChartAndKeepsSelection(bool isSelected)
    {
        return RunAsync((session, window) =>
        {
            var monitor = session.MainViewModel.Monitor;
            var slot = monitor.Slots[1];
            slot.IsSelected = isSelected;
            Dispatcher.UIThread.RunJobs();
            var center = GetPoint(window.GetVisualDescendants().OfType<Sparkline>().ElementAt(1), 0.5, 0.5, window);

            Click(window, center);
            var (wasOpen, afterFirst) = (monitor.SlotChart.IsOpen, slot.IsSelected);
            Click(window, center);

            wasOpen.Should().BeFalse();
            afterFirst.Should().Be(!isSelected);
            monitor.SlotChart.IsOpen.Should().BeTrue();
            monitor.SlotChart.Slot.Should().Be(slot);
            monitor.Slots.Select(x => x.IsSelected).Should().Equal(false, isSelected, false, false);
        });
    }

    [Fact]
    public Task Tabs_OtherSlotSelected_ShowItsReadings()
    {
        return RunAsync((session, window) =>
        {
            var page = Open(session, 0);
            page.Chart.Zoom(0, 5);

            page.Slots[3].IsSelected = true;
            Dispatcher.UIThread.RunJobs();

            FindTexts(window).Should().Contain("LiFe").And.NotContain("Li-ion");
            page.Chart.Slots.Single().History.Should().BeSameAs(session.MainViewModel.Monitor.Slots[3].Readings);
            page.CanResetView.Should().BeFalse();
        });
    }

    [Fact]
    public Task EditSettings_Clicked_OpensSidebarForThisSlotOnly()
    {
        return RunAsync((session, window) =>
        {
            var monitor = session.MainViewModel.Monitor;
            monitor.Select([monitor.Slots[0], monitor.Slots[1]]);
            var page = Open(session, 1);
            var couldEdit = page.CanEditSettings;

            ClickButton(window, "Edit settings");

            couldEdit.Should().BeTrue();
            page.CanEditSettings.Should().BeFalse();
            monitor.Slots.Select(slot => slot.IsSelected).Should().Equal(false, true, false, false);
            monitor.SlotSettings.IsOpen.Should().BeTrue();
        });
    }

    [Fact]
    public Task QuantityButtons_Clicked_HideCurvesAndAreSaved()
    {
        return RunAsync((session, window) =>
        {
            Open(session, 0);
            var chart = FindChart(window);
            var buttons = window.GetVisualDescendants().OfType<ToggleButton>().Where(button => button.IsEffectivelyVisible && button.Classes.Contains("chip")).ToArray();

            Array.ForEach(buttons[1..], button => Click(window, GetPoint(button, 0.5, 0.5, window)));
            var visible = chart.Frame?.Ranges.Keys.ToArray();
            Click(window, GetPoint(buttons[0], 0.5, 0.5, window));
            var isEmpty = chart.Frame?.Ranges.Count == 0;
            window.CaptureRenderedFrame();
            Click(window, GetPoint(buttons[3], 0.5, 0.5, window));

            visible.Should().Equal(Quantity.Voltage);
            isEmpty.Should().BeTrue();
            session.Settings.Current.SlotChart.Quantities.Should().Be(Quantity.Temperature);
        });
    }

    [Fact]
    public Task TimeRangeButton_AllClicked_ShowsWarningAndChangesRange()
    {
        return RunAsync((session, window) =>
        {
            var page = Open(session, 0);
            var button = window.GetVisualDescendants().OfType<Button>().Single(button => button is { Name: "TimeRangeButton", IsEffectivelyVisible: true });

            Click(window, GetPoint(button, 0.5, 0.5, window));
            var options = ((button.Flyout as Flyout)?.Content as Control)?.GetVisualDescendants().OfType<RadioButton>().ToArray() ?? [];
            var texts = options.SelectMany(FindTexts).ToArray();
            options[^1].IsChecked = true;
            Dispatcher.UIThread.RunJobs();

            texts.Should().Equal("1 hour", "3 hours", "6 hours", "12 hours", "24 hours", "All", "Can slow down the chart");
            session.Settings.Current.TimeRange.Should().Be(TimeRange.All);
            page.Chart.Range.Should().BeNull();
            page.TimeRangeText.Should().Be("All");
        });
    }

    [Fact]
    public Task Chart_WheelAndDrag_ZoomAndMoveTheTime()
    {
        return RunAsync(async (session, window) =>
        {
            var page = OpenWithHours(session, 6);
            var chart = FindChart(window);
            var middle = GetPoint(chart, 0.5, 0.5, window);

            window.MouseWheel(middle, new Vector(0, 3));
            await SettleAsync(window);
            var zoomed = chart.Frame;
            Drag(window, middle, new Vector(100, 80));
            await SettleAsync(window);
            var moved = chart.Frame;
            ClickButton(window, "Reset view");

            (zoomed?.End - zoomed?.Start).Should().BeApproximately(10800 / Math.Pow(1.25, 3), 0.1);
            (moved?.End - moved?.Start).Should().BeApproximately((zoomed?.End - zoomed?.Start).GetValueOrDefault(), 0.1);
            moved?.Start.Should().BeLessThan((zoomed?.Start).GetValueOrDefault());
            moved?.Ranges[Quantity.Capacity].Should().Be(zoomed?.Ranges[Quantity.Capacity]);
            page.CanResetView.Should().BeFalse();
            chart.Frame?.End.Should().Be(6 * 3600);
        });
    }

    [Fact]
    public Task LiveButton_Clicked_HoldsTheChartAndLetsItGoOn()
    {
        return RunAsync(async (session, window) =>
        {
            var page = OpenWithHours(session, 6);
            var chart = FindChart(window);
            var button = window.GetVisualDescendants().OfType<ToggleButton>().Single(button => button is { Name: "LiveButton", IsEffectivelyVisible: true });
            var icon = button.GetVisualDescendants().OfType<Icon>().Single();
            var plot = chart.Frame?.Plot ?? default;
            Drag(window, chart.TranslatePoint(new Point(plot.Left - 20, plot.Top + 1), window) ?? default, new Vector(0, plot.Height / 4));
            window.MouseWheel(chart.TranslatePoint(plot.TopRight, window) ?? default, new Vector(0, 3));
            await SettleAsync(window);
            var live = chart.Frame;
            var liveIcon = icon.Data;
            var wasChecked = button.IsChecked;

            Click(window, GetPoint(button, 0.5, 0.5, window));
            var heldIcon = icon.Data;
            ChartData.Add(page.Chart.Slots[0].History, page.Chart.Slots[0].History.Latest + 600, 1500);
            await SettleAsync(window);
            var held = chart.Frame;
            var wasHeld = !page.IsLive;
            Click(window, GetPoint(button, 0.5, 0.5, window));
            await SettleAsync(window);
            var again = chart.Frame;

            wasChecked.Should().BeTrue();
            wasHeld.Should().BeTrue();
            heldIcon.Should().NotBeSameAs(liveIcon);
            (held?.Start, held?.End).Should().Be((live?.Start, live?.End));
            button.IsChecked.Should().BeTrue();
            again?.End.Should().BeGreaterThan((live?.End + 599).GetValueOrDefault());
            (again?.End - again?.Start).Should().BeApproximately((live?.End - live?.Start).GetValueOrDefault(), 1e-6);
            again?.Ranges[Quantity.Voltage].Should().Be(live?.Ranges[Quantity.Voltage]);
        });
    }

    [Fact]
    public Task Open_ChartWasHeld_IsLiveAgainWithTheSameZoom()
    {
        return RunAsync((session, _) =>
        {
            var page = Open(session, 0);
            page.Chart.Zoom(0, 3);
            page.IsLive = false;
            var wasLive = page.IsLive;

            page.CloseCommand.Execute(null);
            Open(session, 0);

            wasLive.Should().BeFalse();
            page.IsLive.Should().BeTrue();
            page.CanResetView.Should().BeTrue();
        });
    }

    [Fact]
    public Task Axes_DraggedAndDoubleClicked_ChangeOnlyTheirScale()
    {
        return RunAsync(async (session, window) =>
        {
            var page = OpenWithHours(session, 2);
            var chart = FindChart(window);
            var before = chart.Frame;
            var plot = before?.Plot ?? default;
            var voltage = chart.TranslatePoint(new Point(plot.Left - 20, plot.Top + 1), window) ?? default;
            var temperature = chart.TranslatePoint(new Point(plot.Right + ChartGeometry.AxisWidth + 20, plot.Center.Y), window) ?? default;

            Drag(window, voltage, new Vector(0, plot.Height / 4));
            Drag(window, temperature, new Vector(0, -plot.Height / 4));
            var after = chart.Frame;
            Click(window, temperature);
            Click(window, temperature);
            await SettleAsync(window);
            var temperatureAfterReset = chart.Frame?.Ranges[Quantity.Temperature];
            var isAutomatic = page.Chart.IsAutomatic;
            Click(window, voltage);
            Click(window, voltage);

            var old = before?.Ranges[Quantity.Voltage] ?? default;
            after?.Ranges[Quantity.Voltage].Span.Should().BeApproximately(old.Span * 2, 0.01 * old.Span);
            after?.Ranges[Quantity.Temperature].Highest.Should().BeApproximately(40, 1e-6);
            after?.Ranges[Quantity.Current].Should().Be(before?.Ranges[Quantity.Current]);
            after?.Start.Should().Be(before?.Start);
            temperatureAfterReset.Should().Be(before?.Ranges[Quantity.Temperature]);
            isAutomatic.Should().BeFalse();
            page.Chart.IsAutomatic.Should().BeTrue();
        });
    }

    [Fact]
    public Task Axis_DraggedInStackedChart_ChangesOnlyItsScale()
    {
        return RunAsync(async (session, window) =>
        {
            var page = OpenWithHours(session, 2);
            page.IsStackedByQuantity = true;
            await SettleAsync(window);
            var chart = FindChart(window);
            var before = chart.Frame;
            var field = before?.Fields[1] ?? default;
            var axis = chart.TranslatePoint(new Point(field.Left - 20, field.Top + 1), window) ?? default;

            Drag(window, axis, new Vector(0, field.Height / 2));
            var after = chart.Frame;
            Click(window, axis);
            Click(window, axis);

            var span = (before?.Ranges[Quantity.Current].Span).GetValueOrDefault();
            after?.Ranges[Quantity.Current].Span.Should().BeApproximately(span * 2, 0.05 * span);
            after?.Ranges[Quantity.Voltage].Should().Be(before?.Ranges[Quantity.Voltage]);
            after?.Ranges[Quantity.Capacity].Should().Be(before?.Ranges[Quantity.Capacity]);
            page.Chart.IsAutomatic.Should().BeTrue();
            session.Settings.Current.SlotChart.Layout.Should().Be(ChartLayout.ByQuantity);
            session.Settings.Current.OverviewChart.Layout.Should().Be(ChartLayout.Mixed);
        });
    }

    [Fact]
    public Task TimeAxis_DoubleClicked_ShowsWholeRangeAgain()
    {
        return RunAsync((session, window) =>
        {
            var page = OpenWithHours(session, 6);
            var chart = FindChart(window);
            var axis = GetPoint(chart, 0.5, 0.99, window);
            window.MouseWheel(axis, new Vector(0, 3));
            var wasAutomatic = page.Chart.IsAutomatic;

            Click(window, axis);
            Click(window, axis);

            wasAutomatic.Should().BeFalse();
            page.Chart.IsAutomatic.Should().BeTrue();
        });
    }

    [Fact]
    public Task Chart_MouseAbove_ShowsValuesAndHints()
    {
        return RunAsync((session, window) =>
        {
            OpenWithHours(session, 2);
            var chart = FindChart(window);
            var plot = chart.Frame?.Plot ?? default;
            var hints = new List<object?>();

            // One hour is one third of the time range.
            foreach (var x in new[] { plot.Left + (plot.Width / 3), plot.Left - 20, plot.Right + 20 })
            {
                window.MouseMove(chart.TranslatePoint(new Point(x, plot.Center.Y), window) ?? default);
                hints.Add(ToolTip.GetTip(chart));
            }

            window.MouseMove(GetPoint(chart, 0.5, 0.99, window));
            hints.Add(ToolTip.GetTip(chart));
            window.MouseMove(chart.TranslatePoint(new Point(plot.Left + (plot.Width / 3), plot.Center.Y), window) ?? default);
            window.CaptureRenderedFrame();
            var readout = chart.Readout;
            window.MouseMove(new Point(1, 1));

            hints.Select(hint => (hint as string)?[..15]).Should().Equal(null, "Drag to stretch", "Drag to stretch", "Time since the ");
            readout?.Time.Should().Be("1:00:00");
            readout?.Slots[0].Values.Select(value => value.Quantity).Should().Equal(QuantityExtensions.Each);
            readout?.Slots[0].Values[2].Value.Mean.Should().BeApproximately(1000, 5);
            readout?.BlockDuration.Should().BeNull();
            chart.Readout.Should().BeNull();
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Chart_NewReadings_OnlyMoveSmoothlyIfAnimationsAreOn(bool isMotionReduced)
    {
        return RunAsync(new TestConnector(), async (session, window) =>
        {
            var page = Open(session, 0);
            var count = page.Slot.Readings.Count;

            await TestApp.WaitUntilAsync(() => page.Slot.Readings.Count > count);

            page.Chart.IsAnimated.Should().Be(!isMotionReduced);
            FindChart(window).Frame.Should().NotBeNull();
        }, isMotionReduced);
    }

    [Fact]
    public Task Chart_UnitChangedAtCharger_ShowsItWhileOpenWithoutWrongValues()
    {
        var connector = new TestConnector();

        return RunAsync(connector, async (session, window) =>
        {
            session.Settings.Change(settings => settings with { PollingRate = PollingRate.HighestResolution });
            Open(session, 0);
            var slots = session.MainViewModel.Monitor.Slots;
            var chart = FindChart(window);
            window.CaptureRenderedFrame();
            var units = new List<TemperatureUnit?> { chart.Frame?.TemperatureUnit };
            var ends = new List<double?>();
            var cardTexts = new List<string>();
            session.Monitor.ReadingReceived += (_, reading) => cardTexts.Add(slots[reading.Slot].Temperature);

            foreach (var unit in new[] { TemperatureUnit.Fahrenheit, TemperatureUnit.Celsius })
            {
                connector.Charger.TemperatureUnit = unit;
                await TestApp.WaitUntilAsync(() =>
                {
                    window.CaptureRenderedFrame();

                    return chart.Frame?.TemperatureUnit == unit;
                });
                units.Add(chart.Frame?.TemperatureUnit);
                ends.Add(chart.Frame?.Ranges[Quantity.Temperature].Highest);
            }

            var temperatures = slots.Select(slot => slot.Readings[Quantity.Temperature].Summarize(0, slot.Readings.Count - 1)).ToArray();

            units.Should().Equal(TemperatureUnit.Celsius, TemperatureUnit.Fahrenheit, TemperatureUnit.Celsius);
            ends.Should().Equal(120, 60);

            // In the wrong unit, 23 °C would be 73 °C or -5 °C.
            temperatures.Should().OnlyContain(block => block.Lowest > 20 && block.Highest < 40);
            cardTexts.Should().OnlyContain(text => text.EndsWith("°F") ? text.StartsWith('7') : text.StartsWith('2'));
        });
    }

    [Theory]
    [InlineData(nameof(AppTheme.Light))]
    [InlineData(nameof(AppTheme.Dark))]
    public Task Chart_Rendered_ContainsColorsOfAllCurves(string theme)
    {
        return RunAsync((session, window) =>
        {
            OpenWithHours(session, 2);
            session.Settings.Change(settings => settings with { Theme = Enum.Parse<AppTheme>(theme) });
            Dispatcher.UIThread.RunJobs();
            var chart = FindChart(window);
            var colors = chart.Frame?.Colors.Quantities.Values.ToArray() ?? [];

            using var surface = SKSurface.Create(new SKImageInfo((int)chart.Bounds.Width, (int)chart.Bounds.Height));
            new ChartPlot().Render(surface.Canvas, chart.Frame ?? throw new InvalidOperationException("No chart."));
            using var image = surface.Snapshot();
            using var bitmap = SKBitmap.FromImage(image);
            var plot = chart.Frame.Plot;
            var width = bitmap.Width;

            // Without the axes, which have the same colors.
            var pixels = bitmap.Pixels
                .Where((_, index) => index % width > plot.Left + 3 && index % width < plot.Right - 3 && index / width > (int)plot.Top)
                .ToHashSet();

            colors.Should().HaveCount(4).And.OnlyHaveUniqueItems();
            pixels.Should().Contain(colors);
        });
    }

    [Fact]
    public Task Chart_SmallChange_IsNotDrawnAgain()
    {
        return RunAsync(async (session, window) =>
        {
            var page = OpenWithHours(session, 2);
            var chart = FindChart(window);
            window.CaptureRenderedFrame();
            var before = chart.Frame;
            var data = ChartData.CreateData(1420) with { CapacityMah = 2000.1m };

            page.Chart.Slots[0].History.Add(DateTimeOffset.UnixEpoch.AddSeconds(7201), data, VoltageState.Live);
            var afterSmallChange = chart.Frame;
            page.Chart.Slots[0].History.Add(DateTimeOffset.UnixEpoch.AddSeconds(7202), data with { CurrentMa = 0 }, VoltageState.Live);

            await SettleAsync(window);

            afterSmallChange.Should().BeSameAs(before);
            chart.Frame.Should().NotBeSameAs(before);
        });
    }

    [Theory]
    [InlineData(nameof(AppLanguage.English))]
    [InlineData(nameof(AppLanguage.German))]
    public Task Page_SmallestWindowWithSidebar_IsCompletelyVisible(string language)
    {
        return RunAsync((session, window) =>
        {
            session.Settings.Change(settings => settings with { Language = Enum.Parse<AppLanguage>(language) });
            window.Width = window.MinWidth;
            window.Height = window.MinHeight;
            var page = Open(session, 0);

            // The sidebar shows another slot, so the button for the settings needs room as well.
            session.MainViewModel.Monitor.Slots[1].IsSelected = true;
            page.Chart.Zoom(0, 1);
            Dispatcher.UIThread.RunJobs();
            var view = window.GetVisualDescendants().OfType<SlotChartView>().Single();
            var area = new Rect(view.Bounds.Size);
            var items = view.GetVisualDescendants().OfType<Control>().Where(x => x is Button or TextBlock or RadioButton && x.IsEffectivelyVisible);
            var bounds = items.Select(item => new Rect(item.TranslatePoint(default, view) ?? default, item.Bounds.Size)).ToArray();

            bounds.Should().NotBeEmpty().And.OnlyContain(rect => area.Contains(rect));
            (FindChart(window).Frame?.Plot.Height).Should().BeGreaterThan(150);
        });
    }

    #endregion

    #region Private Methods

    private static Task RunAsync(Action<AppSession, MainWindow> test)
    {
        return RunAsync((session, window) =>
        {
            test(session, window);

            return Task.CompletedTask;
        });
    }

    private static Task RunAsync(Func<AppSession, MainWindow, Task> test) => RunAsync(new TestConnector(), test);

    private static Task RunAsync(TestConnector connector, Func<AppSession, MainWindow, Task> test, bool isMotionReduced = false)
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
                await TestApp.WaitForValuesAsync(session);

                await test(session, window);
            }
            finally
            {
                await stop.CancelAsync();
                await monitoring;
                window.Close();
            }
        }, isMotionReduced);
    }

    private static SlotChartViewModel Open(AppSession session, int slot)
    {
        var monitor = session.MainViewModel.Monitor;
        monitor.Slots[slot].OpenChartCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        return monitor.SlotChart;
    }

    /// <summary>Opens the page with one reading per minute instead of the few ones of the simulator.</summary>
    private static SlotChartViewModel OpenWithHours(AppSession session, int hours)
    {
        const int minutesPerHour = 60;
        var page = Open(session, 0);
        var history = new SlotHistory(new TimeOrigin());

        for (var minute = 0; minute <= hours * minutesPerHour; minute++)
        {
            var data = ChartData.CreateData(1400 + (minute % 100)) with { CapacityMah = minute * 1000m / minutesPerHour };
            history.Add(DateTimeOffset.UnixEpoch.AddMinutes(minute), data, VoltageState.Live);
        }

        page.Chart.Show([new ChartSlot(0, history)], keepsView: false);
        Dispatcher.UIThread.RunJobs();

        return page;
    }

    /// <summary>Waits until all axes and curves have come to rest.</summary>
    private static Task SettleAsync(MainWindow window)
    {
        const double smallestMovement = 0.25;
        var chart = FindChart(window);

        return TestApp.WaitUntilAsync(() => chart.Frame is { } frame && chart.Model?.GetDelay(frame, smallestMovement) is null);
    }

    private static ChartSurface FindChart(MainWindow window) => window.GetVisualDescendants().OfType<ChartSurface>().Single(chart => chart.IsEffectivelyVisible);

    /// <summary>Returns only the texts that can be seen.</summary>
    private static string?[] FindTexts(Visual visual)
    {
        return [.. visual.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible).Select(text => text.Text)];
    }

    private static Point GetPoint(Visual visual, double x, double y, MainWindow window)
    {
        return visual.TranslatePoint(new Point(visual.Bounds.Width * x, visual.Bounds.Height * y), window) ?? default;
    }

    private static void ClickButton(Visual visual, string text)
    {
        var button = visual.GetVisualDescendants().OfType<Button>().Single(button => button.IsEffectivelyVisible && FindTexts(button).Contains(text));
        var window = button.FindAncestorOfType<MainWindow>() ?? throw new InvalidOperationException("No window.");
        Click(window, GetPoint(button, 0.5, 0.5, window));
    }

    private static void Click(MainWindow window, Point point)
    {
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    private static void Drag(MainWindow window, Point start, Vector distance)
    {
        window.MouseMove(start);
        window.MouseDown(start, MouseButton.Left);
        window.MouseMove(start + (distance / 2));
        window.MouseMove(start + distance);
        window.MouseUp(start + distance, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    #endregion
}
