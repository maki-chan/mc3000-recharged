using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Mc3000Recharged.App.Charts;
using Mc3000Recharged.App.Controls;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Settings;
using Mc3000Recharged.App.Tests.Support;
using Mc3000Recharged.App.ViewModels;
using Mc3000Recharged.App.Views;

namespace Mc3000Recharged.App.Tests;

/// <summary>Tests the chart of several slots below the cards in the whole app, but without real windows.</summary>
public sealed class OverviewChartTests
{
    #region Public Methods

    [Fact]
    public Task Selection_Changed_DecidesWhichSlotsAreVisible()
    {
        return RunAsync((_, monitor, _) =>
        {
            var chart = monitor.OverviewChart.Chart;
            var before = GetSlots(chart);

            monitor.Slots[2].IsSelected = true;
            monitor.Slots[1].IsSelected = true;
            var selected = GetSlots(chart);
            monitor.ClearSelectionCommand.Execute(null);

            before.Should().Equal(0, 1, 2, 3);
            selected.Should().Equal(1, 2);
            GetSlots(chart).Should().Equal(0, 1, 2, 3);
        });
    }

    [Fact]
    public Task Quantities_FirstStart_OnlyContainVoltageAndDoNotChangeTheSlotChart()
    {
        return RunAsync((session, monitor, window) =>
        {
            var chips = FindChart(window).FindAncestorOfType<ChartView>()?.GetVisualDescendants().OfType<ToggleButton>()
                .Where(button => button.Classes.Contains("chip") && button.Name is null)
                .ToArray() ?? [];
            var before = chips.Select(chip => chip.IsChecked).ToArray();

            Click(window, chips[3]);
            var settings = session.Settings.Current;

            before.Should().Equal(true, false, false, false);
            monitor.OverviewChart.Chart.Quantities.Should().Be(Quantity.Voltage | Quantity.Temperature);
            monitor.SlotChart.Chart.Quantities.Should().Be(Quantity.All);
            settings.OverviewQuantities.Should().Be(Quantity.Voltage | Quantity.Temperature);
            settings.Quantities.Should().Be(Quantity.All);
        });
    }

    [Fact]
    public Task Enlarge_Clicked_MakesCardsSmallerUntilTheUserGoesBack()
    {
        return RunAsync(async (_, monitor, window) =>
        {
            var cards = window.GetVisualDescendants().OfType<SlotCard>().ToArray();
            var (cardHeight, chartHeight) = (cards[0].Bounds.Height, FindChart(window).Bounds.Height);

            Click(window, FindButton(window, "EnlargeButton"));
            await SettleAsync(window);
            var (smallHeight, largeHeight) = (cards[0].Bounds.Height, FindChart(window).Bounds.Height);
            var texts = FindTexts(cards[0]);
            Click(window, FindButton(window, "BackButton"));
            await SettleAsync(window);

            smallHeight.Should().BeLessThan(cardHeight / 2);
            largeHeight.Should().BeGreaterThan(chartHeight + 150);
            texts.Should().Contain(["Slot 1", "3.70 V", "45 m\u03A9", "Slot chart"]).And.NotContain("Run time");
            monitor.OverviewChart.IsEnlarged.Should().BeFalse();
            cards[0].Bounds.Height.Should().Be(cardHeight);
        });
    }

    [Fact]
    public Task Enlarge_Animated_ChartSlidesWithTheCards()
    {
        return RunAsync(async (_, monitor, window) =>
        {
            var chart = FindChart(window);
            var cards = window.GetVisualDescendants().OfType<SlotCard>().ToArray();
            var tops = new List<double>();
            var bottoms = new HashSet<double>();
            var distances = new HashSet<double>();

            void Record()
            {
                tops.Add(GetTop(chart, window));
                bottoms.Add(Math.Round(GetTop(chart, window) + chart.Bounds.Height, 3));
                distances.Add(Math.Round(GetTop(chart, window) - GetTop(cards[0], window) - cards[0].Bounds.Height, 3));
            }

            Record();
            monitor.OverviewChart.EnlargeCommand.Execute(null);

            // Without any frame, so that nothing has moved yet, no matter how fast the computer is.
            window.UpdateLayout();
            Record();
            await SettleAsync(window, Record);
            var enlarged = tops.ToArray();
            tops.Clear();
            Record();
            monitor.OverviewChart.CloseCommand.Execute(null);
            window.UpdateLayout();
            Record();
            await SettleAsync(window, Record);

            enlarged.Should().BeInDescendingOrder();
            tops.Should().BeInAscendingOrder();
            tops[^1].Should().BeGreaterThan(tops[0] + 100);
            (tops[0], tops[^1]).Should().Be((enlarged[^1], enlarged[0]));

            // It begins where it was.
            enlarged[1].Should().Be(enlarged[0]);
            tops[1].Should().Be(tops[0]);

            // Only the upper edge moves, and always together with the cards.
            bottoms.Should().ContainSingle();
            distances.Should().ContainSingle();
        });
    }

    [Fact]
    public Task Enlarge_AnimationsSwitchedOff_IsThereAtOnce()
    {
        return RunAsync(
            (_, monitor, window) =>
            {
                var slider = window.GetVisualDescendants().OfType<HeightSlider>().Single();
                monitor.OverviewChart.EnlargeCommand.Execute(null);
                Dispatcher.UIThread.RunJobs();
                var height = slider.Bounds.Height;

                monitor.OverviewChart.CloseCommand.Execute(null);
                Dispatcher.UIThread.RunJobs();

                slider.IsMoving.Should().BeFalse();
                slider.Bounds.Height.Should().BeGreaterThan(height * 2);

                return Task.CompletedTask;
            },
            isMotionReduced: true);
    }

    [Fact]
    public Task Sidebar_Enlarged_OnlyOpensOnRequest()
    {
        return RunAsync((_, monitor, window) =>
        {
            var settings = monitor.SlotSettings;
            monitor.Slots[0].IsSelected = true;
            var isOpen = new List<bool> { settings.IsOpen };

            monitor.OverviewChart.EnlargeCommand.Execute(null);
            isOpen.Add(settings.IsOpen);
            monitor.Slots[1].IsSelected = true;
            isOpen.Add(settings.IsOpen);
            Dispatcher.UIThread.RunJobs();
            Click(window, FindButton(window, "EditSettingsButton"));
            isOpen.Add(settings.IsOpen);
            settings.CloseCommand.Execute(null);
            isOpen.Add(settings.IsOpen);
            var selection = GetSlots(monitor.OverviewChart.Chart);
            monitor.OverviewChart.CloseCommand.Execute(null);
            isOpen.Add(settings.IsOpen);
            settings.CloseCommand.Execute(null);

            isOpen.Should().Equal(true, false, false, true, false, true);
            selection.Should().Equal(0, 1);
            monitor.HasSelection.Should().BeFalse();
        });
    }

    [Fact]
    public Task Sidebar_HiddenByEnlarging_KeepsChangesButCannotWriteThem()
    {
        return RunAsync(async (_, monitor, _) =>
        {
            var settings = monitor.SlotSettings;
            monitor.Slots[0].IsSelected = true;
            await TestApp.WaitUntilAsync(() => settings is { IsReady: true, HasSettings: true });
            var field = settings.BatteryFields.OfType<NumberField>().Single();
            field.Text = "1234";

            monitor.OverviewChart.EnlargeCommand.Execute(null);
            await TestApp.WaitUntilAsync(() => settings.IsReady);
            var couldWrite = settings.WriteCommand.CanExecute(null) && settings.CanWrite;
            monitor.OverviewChart.CloseCommand.Execute(null);
            await TestApp.WaitUntilAsync(() => settings is { IsReady: true, HasSettings: true });

            couldWrite.Should().BeFalse();
            field.Text.Should().Be("1234");
        });
    }

    [Fact]
    public Task SlotChart_OpenedFromEnlargedChart_CanOpenTheSidebar()
    {
        return RunAsync((_, monitor, _) =>
        {
            monitor.OverviewChart.EnlargeCommand.Execute(null);
            monitor.Slots[2].IsSelected = true;

            monitor.Slots[2].OpenChartCommand.Execute(null);
            var couldEdit = monitor.SlotChart.CanEditSettings;
            monitor.SlotChart.EditSettingsCommand.Execute(null);

            couldEdit.Should().BeTrue();
            monitor.SlotSettings.IsOpen.Should().BeTrue();
            monitor.SlotChart.CanEditSettings.Should().BeFalse();
        });
    }

    [Fact]
    public Task Card_MouseAbove_HighlightsItsCurves()
    {
        return RunAsync((_, monitor, window) =>
        {
            var card = window.GetVisualDescendants().OfType<SlotCard>().ElementAt(2);

            window.MouseMove(GetCenter(card, window));
            Dispatcher.UIThread.RunJobs();
            var above = monitor.OverviewChart.Chart.HighlightedSlot;
            window.MouseMove(new Point(1, 1));
            Dispatcher.UIThread.RunJobs();

            above.Should().Be(2);
            monitor.OverviewChart.Chart.HighlightedSlot.Should().BeNull();
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Chart_MouseAbove_DrawsValuesOfAllSlots(bool hasAllQuantities)
    {
        return RunAsync((_, monitor, window) =>
        {
            monitor.OverviewChart.IsCurrentVisible = hasAllQuantities;
            var chart = FindChart(window);
            var plot = chart.Frame?.Plot ?? default;

            window.MouseMove(chart.TranslatePoint(new Point(plot.Left + 1, plot.Center.Y), window) ?? default);
            window.CaptureRenderedFrame();

            chart.Readout?.Slots.Select(slot => slot.Slot.Index).Should().Equal(0, 1, 2, 3);
            chart.Readout?.Slots.Should().OnlyContain(slot => slot.Values.Count == (hasAllQuantities ? 2 : 1));
        });
    }

    [Theory]
    [InlineData(nameof(AppLanguage.English), false)]
    [InlineData(nameof(AppLanguage.German), false)]
    [InlineData(nameof(AppLanguage.English), true)]
    [InlineData(nameof(AppLanguage.German), true)]
    public Task Enlarged_SmallestWindow_IsCompletelyVisible(string language, bool isSelected)
    {
        return RunAsync(async (session, monitor, window) =>
        {
            session.Settings.Change(settings => settings with { Language = Enum.Parse<AppLanguage>(language) });
            window.Width = window.MinWidth;
            window.Height = window.MinHeight;
            monitor.Slots[0].IsSelected = isSelected;
            monitor.OverviewChart.EnlargeCommand.Execute(null);
            await SettleAsync(window);
            var page = FindPage(window);
            var area = new Rect(page.Bounds.Size);
            var items = page.GetVisualDescendants().OfType<Control>().Where(x => x is Button or TextBlock && x.IsEffectivelyVisible);
            var bounds = items.Select(item => new Rect(item.TranslatePoint(default, page) ?? default, item.Bounds.Size)).ToArray();

            page.Extent.Height.Should().BeLessThanOrEqualTo(page.Viewport.Height);
            bounds.Should().NotBeEmpty().And.OnlyContain(rect => area.Contains(rect));
            (FindChart(window).Frame?.Plot.Height).Should().BeGreaterThan(200);
        });
    }

    [Theory]
    [InlineData(1100, false, 1)]
    [InlineData(1280, false, 1)]
    [InlineData(1100, true, 2)]
    [InlineData(1280, true, 2)]
    [InlineData(1600, true, 1)]
    public Task CompactCards_AnyWidth_HaveReadableValues(int width, bool hasSidebar, int rowCount)
    {
        return RunAsync(async (session, monitor, window) =>
        {
            const double smallestScale = 0.8;
            session.Settings.Change(settings => settings with { Language = AppLanguage.German });
            window.Width = width;
            monitor.OverviewChart.EnlargeCommand.Execute(null);
            monitor.Slots[0].IsSelected = true;
            monitor.SlotSettings.IsHidden = !hasSidebar;
            await SettleAsync(window);
            await TestApp.WaitUntilAsync(() => window.GetVisualDescendants().OfType<SlotCard>().Select(card => card.Bounds.Top).Distinct().Count() == rowCount);
            var values = window.GetVisualDescendants().OfType<StackPanel>().Where(panel => panel.Name == "CompactValues").ToArray();

            values.Should().HaveCount(4).And.OnlyContain(panel => GetScale(panel, window) >= smallestScale);
        });
    }

    [Theory]
    [InlineData(1280, 840, false, false)]
    [InlineData(1280, 840, true, false)]
    [InlineData(1100, 650, false, false)]
    [InlineData(1100, 650, true, false)]
    [InlineData(1100, 650, false, true)]
    [InlineData(1100, 650, true, true)]
    public Task ResetView_AppearsNextToTheLiveButton_NothingMoves(int width, int height, bool hasSidebar, bool isSlotPage)
    {
        return RunAsync(async (session, monitor, window) =>
        {
            session.Settings.Change(current => current with { Language = AppLanguage.German });
            window.Width = width;
            window.Height = height;
            monitor.Slots[0].IsSelected = true;
            monitor.SlotSettings.IsHidden = !hasSidebar;

            if (isSlotPage)
            {
                monitor.Slots[0].OpenChartCommand.Execute(null);
            }

            await SettleAsync(window);
            var surface = FindChart(window);
            var buttons = surface.FindAncestorOfType<ChartView>()?.GetVisualDescendants().OfType<Button>().ToArray() ?? [];
            var (live, reset) = (buttons.Single(button => button.Name == "LiveButton"), buttons.Single(button => button.Name == "ResetViewButton"));
            var before = GetArea(surface, window);
            var (wasEnabled, opacity) = (reset.IsEffectivelyEnabled, reset.GetVisualParent()?.Opacity);

            surface.Model?.Zoom(0, 1);
            window.CaptureRenderedFrame();
            var (liveArea, resetArea) = (GetArea(live, window), GetArea(reset, window));

            (wasEnabled, opacity).Should().Be((false, 0));
            (reset.IsEffectivelyEnabled, reset.GetVisualParent()?.Opacity).Should().Be((true, 1));
            GetArea(surface, window).Should().Be(before);
            (resetArea.Left - liveArea.Right).Should().BeApproximately(8, 0.5);
            (resetArea.Top, resetArea.Height).Should().Be((liveArea.Top, liveArea.Height));
        });
    }

    [Fact]
    public Task MouseWheel_PageWasJustScrolled_GoesOnScrolling()
    {
        return RunAsync(async (_, monitor, window) =>
        {
            const int pauseMs = 350;
            window.Width = window.MinWidth;
            window.Height = window.MinHeight;
            Dispatcher.UIThread.RunJobs();
            var page = FindPage(window);
            var card = window.GetVisualDescendants().OfType<SlotCard>().First();
            var chart = FindChart(window);

            window.MouseWheel(GetCenter(card, window), new Vector(0, -1));
            Dispatcher.UIThread.RunJobs();
            var offset = page.Offset.Y;
            window.MouseWheel(GetCenter(chart, window), new Vector(0, -1));
            Dispatcher.UIThread.RunJobs();
            var wasZoomed = !monitor.OverviewChart.Chart.IsAutomatic;
            await Task.Delay(pauseMs);
            window.MouseWheel(GetCenter(chart, window), new Vector(0, 1));

            offset.Should().BeGreaterThan(0);
            page.Offset.Y.Should().BeGreaterThan(offset);
            wasZoomed.Should().BeFalse();
            monitor.OverviewChart.Chart.IsAutomatic.Should().BeFalse();
        });
    }

    #endregion

    #region Private Methods

    private static Task RunAsync(Action<AppSession, MonitorViewModel, MainWindow> test)
    {
        return RunAsync((session, monitor, window) =>
        {
            test(session, monitor, window);

            return Task.CompletedTask;
        });
    }

    private static Task RunAsync(Func<AppSession, MonitorViewModel, MainWindow, Task> test, bool isMotionReduced = false)
    {
        return TestApp.RunAsync(async () =>
        {
            using var folder = new TemporaryFolder();
            using var stop = new CancellationTokenSource();
            var session = new AppSession(new SettingsStore(folder.SettingsFile), new TestConnector());
            ((RechargedApp?)Application.Current)?.Attach(session);
            var window = new MainWindow { DataContext = session.MainViewModel };
            window.Show();
            var monitoring = session.Monitor.RunAsync(stop.Token);

            try
            {
                await TestApp.WaitUntilAsync(() => session.MainViewModel.Monitor.Slots.All(slot => slot.HasResistance));

                await test(session, session.MainViewModel.Monitor, window);
            }
            finally
            {
                await stop.CancelAsync();
                await monitoring;
                window.Close();
            }
        }, isMotionReduced);
    }

    /// <summary>Waits until the chart has slid to its position.</summary>
    private static Task SettleAsync(MainWindow window, Action? onFrame = null)
    {
        var slider = window.GetVisualDescendants().OfType<HeightSlider>().Single();

        return TestApp.WaitUntilAsync(() =>
        {
            window.CaptureRenderedFrame();
            onFrame?.Invoke();

            return !slider.IsMoving;
        });
    }

    private static double GetTop(Visual visual, MainWindow window) => visual.TranslatePoint(default, window)?.Y ?? double.NaN;

    private static IEnumerable<int> GetSlots(ChartModel chart) => chart.Slots.Select(slot => slot.Index).ToArray();

    private static ChartSurface FindChart(MainWindow window) => window.GetVisualDescendants().OfType<ChartSurface>().Single(chart => chart.IsEffectivelyVisible);

    private static ScrollViewer FindPage(MainWindow window) => window.GetVisualDescendants().OfType<ScrollViewer>().Single(viewer => viewer.Name == "Overview");

    private static Button FindButton(MainWindow window, string name) => window.GetVisualDescendants().OfType<Button>().Single(button => button.Name == name);

    /// <summary>Returns only the texts that can be seen.</summary>
    private static string?[] FindTexts(Visual visual)
    {
        return [.. visual.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible).Select(text => text.Text)];
    }

    private static Rect GetArea(Visual visual, MainWindow window) => new(visual.TranslatePoint(default, window) ?? default, visual.Bounds.Size);

    private static double GetScale(Visual visual, MainWindow window) => visual.TransformToVisual(window)?.M11 ?? 0;

    private static Point GetCenter(Visual visual, MainWindow window)
    {
        return visual.TranslatePoint(new Point(visual.Bounds.Width / 2, visual.Bounds.Height / 2), window) ?? default;
    }

    private static void Click(MainWindow window, Visual visual)
    {
        var point = GetCenter(visual, window);
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    #endregion
}
