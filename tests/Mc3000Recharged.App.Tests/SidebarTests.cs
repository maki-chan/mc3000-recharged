using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Mc3000Recharged.App.Controls;
using Mc3000Recharged.App.Presets;
using Mc3000Recharged.App.Recordings;
using Mc3000Recharged.App.Settings;
using Mc3000Recharged.App.TestSupport;
using Mc3000Recharged.App.ViewModels;
using Mc3000Recharged.App.Views;

namespace Mc3000Recharged.App.Tests;

/// <summary>Tests how the sidebar follows clicks on the cards, and how it moves.</summary>
public sealed class SidebarTests
{
    #region Public Methods

    [Theory]
    [InlineData(0.05, 0.6)]
    [InlineData(0.05, 0.05)]
    public Task Card_ClickedAndDoubleClicked_OpensSidebarAtOnceAndUndoesIt(double x, double y)
    {
        // The second position is the check box.
        return RunAsync((monitor, window) =>
        {
            var card = FindCards(window)[0];
            var point = FindPoint(window, card, x, y);

            Click(window, point);
            var (isOpen, isChecked, text) = (monitor.SlotSettings.IsOpen, FindCheckBox(window, 0).IsChecked, monitor.SelectionText);
            Click(window, point);

            isOpen.Should().BeTrue();
            isChecked.Should().BeTrue();
            text.Should().Be("1 of 4 slots selected");
            monitor.SlotSettings.IsOpen.Should().BeFalse();
            FindCheckBox(window, 0).IsChecked.Should().BeFalse();

            return Task.CompletedTask;
        });
    }

    [Fact]
    public Task Card_DoubleClickedBelowSidebar_DoesNotTouchTheSidebar()
    {
        return RunAsync(async (monitor, window) =>
        {
            var card = FindCards(window)[3];
            var panel = FindPanel(window);
            var point = FindPoint(window, card, 0.6, 0.6);

            Click(window, point);
            await WaitForFramesAsync(window, () => FindOffset(panel) < panel.Width / 4);
            var isBelowPanel = GetBounds(panel, window).Left < point.X;
            var target = window.InputHitTest(point) as Visual;
            Click(window, point);

            isBelowPanel.Should().BeTrue();
            panel.IsVisualAncestorOf(target).Should().BeTrue();
            panel.IsKeyboardFocusWithin.Should().BeFalse();
            monitor.Slots.Should().OnlyContain(slot => !slot.IsSelected);
        });
    }

    [Fact]
    public Task Card_DoubleClicked_KeepsChangesThatWereNotWritten()
    {
        return RunAsync(async (monitor, window) =>
        {
            await OpenAsync(monitor, window);
            var field = monitor.SlotSettings.BatteryFields.OfType<NumberField>().Single();
            field.Text = "1234";
            var point = FindPoint(window, FindCards(window)[0], 0.05, 0.6);

            Click(window, point);
            var (wasOpen, couldWrite) = (monitor.SlotSettings.IsOpen, monitor.SlotSettings.CanWrite);
            Click(window, point);
            await TestApp.WaitUntilAsync(() => monitor.SlotSettings is { IsReady: true, HasSettings: true });
            var afterDoubleClick = (field.Text, monitor.SlotSettings.CanDiscard);
            monitor.SlotSettings.CloseCommand.Execute(null);
            await OpenAsync(monitor, window);

            wasOpen.Should().BeFalse();
            couldWrite.Should().BeFalse();
            afterDoubleClick.Should().Be(("1234", true));
            field.Text.Should().NotBe("1234");
            monitor.SlotSettings.CanDiscard.Should().BeFalse();
        });
    }

    [Fact]
    public Task CheckBox_KeyboardAndScreenReader_WorkLikeClicks()
    {
        return RunAsync(async (monitor, window) =>
        {
            FindCheckBox(window, 0).Focus();
            window.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None);
            window.KeyReleaseQwerty(PhysicalKey.Space, RawInputModifiers.None);
            var peer = ControlAutomationPeer.CreatePeerForElement(FindCheckBox(window, 1));
            peer.GetProvider<IToggleProvider>()?.Toggle();
            await TestApp.WaitUntilAsync(() => monitor.SlotSettings.IsOpen);

            monitor.Slots.Select(slot => slot.IsSelected).Should().Equal(true, true, false, false);
            FindCheckBox(window, 0).IsFocused.Should().BeTrue();
        });
    }

    [Fact]
    public Task CheckBox_SelectionChangesElsewhere_ShowsIt()
    {
        return RunAsync((monitor, window) =>
        {
            var checkBox = FindCheckBox(window, 0);

            Click(window, FindPoint(window, checkBox, 0.1, 0.5));
            var afterClick = checkBox.IsChecked;
            monitor.ClearSelectionCommand.Execute(null);
            var afterClear = checkBox.IsChecked;
            monitor.SelectAllCommand.Execute(null);

            afterClick.Should().BeTrue();
            afterClear.Should().BeFalse();
            checkBox.IsChecked.Should().BeTrue();

            return Task.CompletedTask;
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Panel_Opened_EndsAtTheRightEdgeNextToTheCards(bool isMotionReduced)
    {
        return RunAsync(async (monitor, window) =>
        {
            var panel = FindPanel(window);
            var wasVisible = panel.IsVisible;

            monitor.Slots[0].IsSelected = true;
            var offsetAtStart = FindOffset(panel);
            Dispatcher.UIThread.RunJobs();
            var cardsAtStart = FindCards(window).Select(card => card.Bounds).ToArray();
            await WaitForFramesAsync(window, () => FindOffset(panel) == 0);

            wasVisible.Should().BeFalse();
            offsetAtStart.Should().Be(isMotionReduced ? 0 : panel.Width);
            GetBounds(panel, window).Right.Should().Be(window.Bounds.Width);
            FindCards(window).Select(card => card.Bounds).Should().Equal(cardsAtStart);
            FindCards(window).Should().OnlyContain(card => GetBounds(card, window).Right <= GetBounds(panel, window).Left);
        }, isMotionReduced);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Panel_Closed_KeepsItsContentWhileMovingButCannotBeUsed(bool isMotionReduced)
    {
        return RunAsync(async (monitor, window) =>
        {
            var panel = FindPanel(window);
            await OpenAsync(monitor, window);
            var button = panel.GetVisualDescendants().OfType<Button>().First();
            button.Focus();
            var hadFocus = panel.IsKeyboardFocusWithin;

            button.Command?.Execute(null);

            // The state of the slots can change while the panel is moving.
            monitor.ProgramControl.StopAllCommand.Execute(null);

            // Without any frame, so that the panel is still moving, no matter how slow the computer is.
            window.UpdateLayout();
            var texts = FindTexts(panel);
            var (isVisible, isUsable, hasFocus) = (panel.IsVisible, panel.IsHitTestVisible, panel.IsKeyboardFocusWithin);
            await WaitForFramesAsync(window, () => !panel.IsVisible);

            hadFocus.Should().BeTrue();
            isVisible.Should().Be(!isMotionReduced);
            texts.Contains("Charge current").Should().Be(!isMotionReduced);
            texts.Contains("Slot 1").Should().Be(!isMotionReduced);
            texts.Contains("Changes apply to this slot").Should().Be(!isMotionReduced);
            isUsable.Should().BeFalse();
            hasFocus.Should().BeFalse();
        }, isMotionReduced);
    }

    [Fact]
    public Task Panel_OpenedAgainWhileClosing_ShowsTheNewSlot()
    {
        return RunAsync(async (monitor, window) =>
        {
            var panel = FindPanel(window);
            await OpenAsync(monitor, window);

            monitor.SlotSettings.CloseCommand.Execute(null);
            window.CaptureRenderedFrame();
            monitor.Slots[2].IsSelected = true;
            await WaitForFramesAsync(window, () => FindOffset(panel) == 0 && monitor.SlotSettings.IsReady);

            panel.IsVisible.Should().BeTrue();
            panel.IsHitTestVisible.Should().BeTrue();
            FindTexts(panel).Should().Contain("Slot 3").And.NotContain("Slot 1");
        });
    }

    #endregion

    #region Private Methods

    private static Task RunAsync(Func<MonitorViewModel, MainWindow, Task> test, bool isMotionReduced = false)
    {
        return TestApp.RunAsync(async () =>
        {
            using var folder = new TemporaryFolder();
            using var stop = new CancellationTokenSource();
            var session = new AppSession(new SettingsStore(folder.SettingsFile), new PresetStore(folder.PresetsFile), new RecordingStore(folder.RecordingsFile), new TestConnector());
            ((RechargedApp?)Application.Current)?.Attach(session);
            var window = new MainWindow { DataContext = session.MainViewModel };
            window.Show();
            var monitoring = session.Monitor.RunAsync(stop.Token);

            try
            {
                await TestApp.WaitForValuesAsync(session);

                await test(session.MainViewModel.Monitor, window);
            }
            finally
            {
                await stop.CancelAsync();
                await monitoring;
                window.Close();
            }
        }, isMotionReduced);
    }

    private static async Task OpenAsync(MonitorViewModel monitor, MainWindow window)
    {
        monitor.Slots[0].IsSelected = true;
        await WaitForFramesAsync(window, () => FindOffset(FindPanel(window)) == 0 && monitor.SlotSettings is { IsReady: true, HasSettings: true });
    }

    private static async Task WaitForFramesAsync(MainWindow window, Func<bool> condition)
    {
        await TestApp.WaitUntilAsync(() =>
        {
            window.CaptureRenderedFrame();

            return condition();
        });
    }

    private static SlidePanel FindPanel(MainWindow window) => window.GetVisualDescendants().OfType<SlidePanel>().Single();

    private static SlotCard[] FindCards(MainWindow window) => [.. window.GetVisualDescendants().OfType<SlotCard>()];

    private static CheckBox FindCheckBox(MainWindow window, int slot) => FindCards(window)[slot].GetVisualDescendants().OfType<CheckBox>().Single();

    private static string?[] FindTexts(Visual visual)
    {
        return [.. visual.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible).Select(text => text.Text)];
    }

    /// <summary>Returns how far the panel is away from its final position.</summary>
    private static double FindOffset(SlidePanel panel) => panel.RenderTransform?.Value.M31 ?? double.NaN;

    private static Rect GetBounds(Visual visual, MainWindow window)
    {
        return new Rect(visual.TranslatePoint(default, window) ?? default, visual.Bounds.Size);
    }

    private static Point FindPoint(MainWindow window, Visual visual, double x, double y)
    {
        return visual.TranslatePoint(new Point(visual.Bounds.Width * x, visual.Bounds.Height * y), window) ?? default;
    }

    private static void Click(MainWindow window, Point point)
    {
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    #endregion
}
