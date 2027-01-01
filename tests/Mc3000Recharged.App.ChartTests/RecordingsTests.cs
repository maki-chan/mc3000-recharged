using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Mc3000Recharged.App.Charts;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Presets;
using Mc3000Recharged.App.Recordings;
using Mc3000Recharged.App.Settings;
using Mc3000Recharged.App.TestSupport;
using Mc3000Recharged.App.ViewModels;
using Mc3000Recharged.App.Views;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.App.ChartTests;

/// <summary>Tests the page with the recordings.</summary>
public sealed class RecordingsTests
{
    #region Constants

    private const int ReadingCount = 300;
    private const int MinuteMs = 60_000;

    #endregion

    #region Fields

    /// <summary>In Berlin, the clocks are changed 2.5 hours later.</summary>
    private static readonly DateTimeOffset Start = new(2027, 10, 30, 22, 30, 0, TimeSpan.Zero);

    #endregion

    #region Public Methods

    [Fact]
    public Task Page_NoRecordings_SaysWhereTheyComeFrom()
    {
        return RunAsync([], (session, window) =>
        {
            ShowPage(session);

            FindTexts(window).Should().Contain("No recordings yet").And.NotContain("No recording selected");

            return Task.CompletedTask;
        });
    }

    [Fact]
    public Task Page_Opened_ShowsTheLatestRecordingWithAllValues()
    {
        var recording = Create(2, 1) with { PresetName = "AA cells", Note = "Cell 3" };

        return RunAsync([Create(1, 0), recording], async (session, window) =>
        {
            var page = await OpenAsync(session);
            var texts = FindTexts(window);

            page.Items.Select(item => item.Recording.Id).Should().Equal(2, 1);
            page.Selected.Should().Equal(page.Items[0]);
            page.Chart.Chart.Range.Should().BeNull();
            page.Chart.Chart.Slots[0].History.Latest.Should().Be((ReadingCount - 1) * 60);
            texts.Should().Contain(["1 of 2 recordings selected", "AA cells", "Eneloop", "Discharge 0.50 A", "4:59:00", "4:59:00 h", "1,921 mAh", "2.42 Wh", "38 mΩ", "31.2 °C", "Finished"]);
            Find<TextBox>(window, "NoteBox").Text.Should().Be("Cell 3");
        });
    }

    [Fact]
    public Task Select_Cycles_ShowsStepsAndTheDischargedCapacity()
    {
        var recording = Create(1, 2) with
        {
            Steps =
            [
                new RecordedStep(SlotStatus.Charge, 1, 0, 2010, 2900),
                new RecordedStep(SlotStatus.Rest, 1, 60 * MinuteMs, 0, 0),
                new RecordedStep(SlotStatus.Discharge, 1, 70 * MinuteMs, 1890, 2310),
                new RecordedStep(SlotStatus.Charge, 2, 200 * MinuteMs, 700, 900),
            ],
        };

        return RunAsync([recording], async (session, _) =>
        {
            var page = await OpenAsync(session);

            page.Items[0].Capacity.Should().Be("1,890 mAh");
            page.Details.Steps.Should().Equal(
                new RecordingStepRow("Charging, cycle 1", "1:00:00", "2,010 mAh"),
                new RecordingStepRow("Resting, cycle 1", "0:10:00", null),
                new RecordingStepRow("Discharging, cycle 1", "2:10:00", "1,890 mAh"),
                new RecordingStepRow("Charging, cycle 2", "1:39:00", "700 mAh"));
        });
    }

    [Fact]
    public Task Select_FiveRecordings_ComparesOnlyFour()
    {
        return RunAsync([.. Enumerable.Range(1, 5).Select(id => Create(id, id % 4))], async (session, window) =>
        {
            var page = await OpenAsync(session);
            var list = Find<ListBox>(window, "RecordingList");

            list.SelectAll();
            await TestApp.WaitUntilAsync(() => page.Chart.Chart.Slots.Count == 4 && list.SelectedItems?.Count == 4);

            page.Selected.Select(item => item.ChartIndex).Should().Equal(0, 1, 2, 3);
            list.SelectedItems.Should().BeEquivalentTo(page.Selected);
            page.Items.Where(item => !item.CanSelect).Should().Equal(page.Items.Except(page.Selected));
            page.Chart.Chart.HasSlotColors.Should().BeTrue();
            page.Chart.CanShowTimeOfDay.Should().BeFalse();
            page.Details.Values.Should().OnlyContain(value => value.Texts.Count == 4);
            FindTexts(window).Should().Contain(["Comparison", "Capacity, mAh", "4 of 5 recordings selected, more are not possible"]);
        });
    }

    /// <summary>The slot alone would not tell which curve belongs to which recording.</summary>
    [Fact]
    public Task Names_SameSlot_AlsoHaveTheStart()
    {
        var first = Create(1, 3);
        var restarted = Create(2, 3) with { StartedAt = first.StartedAt.AddSeconds(20) };

        return RunAsync([first, restarted, Create(3, 0), Create(40, 2), Create(41, 2)], async (session, _) =>
        {
            var page = new RecordingsViewModel(
                session.Recorder, session.Settings, session.Localizer, session.Monitor, session.MainViewModel.Monitor.Slots, TimeZoneInfo.Utc);
            session.Settings.Change(settings => settings with { Language = AppLanguage.German });
            var items = page.Items.ToDictionary(item => item.Recording.Id);
            page.Select([items[1], items[2], items[3]]);
            await TestApp.WaitUntilAsync(() => page.Chart.Chart.Slots.Count == 3);
            var sameMinute = page.Chart.Chart.Texts.SlotNames.ToArray();
            page.Select([items[40], items[41]]);
            await TestApp.WaitUntilAsync(() => page.Chart.Chart.Slots.Count == 2);

            sameMinute.Should().Equal("Slot 4 · 30. Okt., 22:30:00", "Slot 4 · 30. Okt., 22:30:20", "Slot 1", "");
            page.Chart.Chart.Texts.SlotNames.Take(2).Should().Equal("Slot 3 · 8. Dez., 22:30", "Slot 3 · 9. Dez., 22:30");
        });
    }

    /// <summary>All of these recordings end at the right edge, where there would be no room for any name.</summary>
    [Theory]
    [InlineData(2, false)]
    [InlineData(4, false)]
    [InlineData(4, true)]
    public Task Names_SameSlot_AreVisibleBehindTheCurves(int count, bool hasSeveralQuantities)
    {
        return RunAsync([.. Enumerable.Range(1, count).Select(id => Create(id, 3))], async (session, window) =>
        {
            var page = await OpenAsync(session);
            var quantities = hasSeveralQuantities ? Quantity.Voltage | Quantity.Current : Quantity.Voltage;
            session.Settings.Change(settings => settings with { ComparisonChart = new ChartOptions(quantities, ChartLayout.Mixed) });
            page.Select([.. page.Items]);
            await TestApp.WaitUntilAsync(() => page.Chart.Chart.Slots.Count == count);
            var chart = window.GetVisualDescendants().OfType<ChartSurface>().Single(surface => surface.IsEffectivelyVisible);
            await TestApp.WaitUntilAsync(() => chart.Frame is { HasFixedNames: true });
            var frame = chart.Frame;
            var end = frame?.GetX((ReadingCount - 1) * 60) ?? 0;
            var room = new Rect(new Point(end + 1, frame?.Plot.Top ?? 0), frame?.Plot.BottomRight ?? default);

            var colors = FindColors(window, room.Translate(chart.TranslatePoint(default, window) ?? default));

            room.Width.Should().BeGreaterThan(ChartCurves.MeasureNames(page.Chart.Chart.Texts.SlotNames) - 2);
            colors.Should().Contain(frame?.Colors.Slots.Take(count).Select(color => (uint)color) ?? []);
            colors.Should().Contain((uint)(frame?.Colors.Text ?? default));
        });
    }

    /// <summary>The name of the short one is in front of the curve of the long one, and both are at almost the same height.</summary>
    [Fact]
    public Task Names_ShortAndLongRecordingWithSameVoltage_AreNextToTheirCurves()
    {
        const int shortCount = 100;
        var shortened = Create(1, 3) with { ReadingCount = shortCount, LastReadingAt = Start.AddMinutes(shortCount - 1) };

        return RunAsync([shortened, Create(2, 3)], async (session, window) =>
        {
            var page = await OpenAsync(session);
            session.Settings.Change(settings => settings with { ComparisonChart = new ChartOptions(Quantity.Current, ChartLayout.Mixed) });
            page.Select([.. page.Items]);
            await TestApp.WaitUntilAsync(() => page.Chart.Chart.Slots.Count == 2);
            var chart = window.GetVisualDescendants().OfType<ChartSurface>().Single(surface => surface.IsEffectivelyVisible);
            await TestApp.WaitUntilAsync(() => chart.Frame is { HasFixedNames: true });
            var frame = chart.Frame ?? throw new InvalidOperationException("There is no chart.");
            var origin = chart.TranslatePoint(default, window) ?? default;

            foreach (var slot in frame.SlotsWithValues)
            {
                var end = frame.Reduce(slot, Quantity.Current).End ?? default;

                // Only as high as the dot, which begins 8 pixels behind the end.
                var colors = FindColors(window, new Rect(end.X + 9, end.Y - 1, 5, 2).Translate(origin));

                colors.Should().Equal((uint)frame.Colors.Slots[slot.Index]);
            }
        });
    }

    /// <summary>Both have the same readings, so one of the curves is exactly behind the other one.</summary>
    [Fact]
    public Task Sidebar_MouseOverColumn_BringsItsCurveToTheFront()
    {
        return RunAsync([Create(1, 3), Create(2, 3)], async (session, window) =>
        {
            var page = await OpenAsync(session);
            session.Settings.Change(settings => settings with { ComparisonChart = new ChartOptions(Quantity.Current, ChartLayout.Mixed) });
            page.Select([.. page.Items]);
            await TestApp.WaitUntilAsync(() => page.Chart.Chart.Slots.Count == 2);
            var chart = window.GetVisualDescendants().OfType<ChartSurface>().Single(surface => surface.IsEffectivelyVisible);
            await TestApp.WaitUntilAsync(() => chart.Frame is { HasFixedNames: true });
            var columns = Find<ItemsControl>(window, "ColumnAreas");

            foreach (var (column, other) in new[] { (0, 1), (1, 0) })
            {
                var area = columns.ContainerFromIndex(column)?.GetVisualDescendants().OfType<Border>().Single(border => border.Classes.Contains("column"));
                var bounds = new Rect(area?.Bounds.Size ?? default);

                // At the values, far below the name.
                window.MouseMove(area?.TranslatePoint(bounds.BottomLeft + new Point(10, -10), window) ?? default);
                var (index, otherIndex) = (page.Details.Columns[column].ChartIndex, page.Details.Columns[other].ChartIndex);
                await TestApp.WaitUntilAsync(() => chart.Frame?.Highlight == new ChartHighlight(index, null));

                var frame = chart.Frame ?? throw new InvalidOperationException("There is no chart.");
                var end = frame.Reduce(frame.SlotsWithValues[0], Quantity.Current).End ?? default;
                var colors = FindColors(window, new Rect(end.X - 20, end.Y - 2, 10, 4).Translate(chart.TranslatePoint(default, window) ?? default));
                colors.Should().Contain((uint)frame.Colors.Slots[index]).And.NotContain((uint)frame.Colors.Slots[otherIndex]);
                area?.IsPointerOver.Should().BeTrue();
            }

            window.MouseMove(Find<TextBox>(window, "NoteBox").TranslatePoint(new Point(5, 5), window) ?? default);

            page.Chart.Chart.Highlight.Should().BeNull();
        });
    }

    /// <summary>Otherwise, a curve would suddenly look like another recording.</summary>
    [Fact]
    public Task Select_OneRemovedAndAnotherAdded_KeepsTheColorsAndTheView()
    {
        return RunAsync([.. Enumerable.Range(1, 4).Select(id => Create(id, id % 2))], async (session, _) =>
        {
            var page = await OpenAsync(session);
            var items = page.Items;
            page.Select([items[0], items[1], items[2]]);
            await TestApp.WaitUntilAsync(() => page.Chart.Chart.Slots.Count == 3);
            page.Chart.Chart.Zoom(3600, 2);

            items[1].IsSelected = false;
            items[3].IsSelected = true;
            await TestApp.WaitUntilAsync(() => page.Chart.Chart.Slots.Count == 3);

            (items[0].ChartIndex, items[3].ChartIndex, items[2].ChartIndex).Should().Be((0, 1, 2));
            page.Selected.Should().Equal(items[0], items[3], items[2]);
            page.Chart.CanResetView.Should().BeTrue();
            items[1].Curves.Should().BeNull();
        });
    }

    /// <summary>The curve goes on evenly, although the clock on the wall shows the hour from 2 to 3 twice.</summary>
    [Fact]
    public Task TimeOfDay_ClocksChanged_RepeatsTheHourInTheReadout()
    {
        return RunAsync([Create(1, 0)], async (session, _) =>
        {
            var page = new RecordingsViewModel(
                session.Recorder,
                session.Settings,
                session.Localizer,
                session.Monitor,
                session.MainViewModel.Monitor.Slots,
                TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin"));
            session.Settings.Change(settings => settings with { Language = AppLanguage.German });
            page.Open();
            await TestApp.WaitUntilAsync(() => page.Chart.HasValues);

            page.Chart.IsTimeOfDayVisible = true;
            var clock = page.Chart.Chart.Clock;
            var texts = new[] { 90, 150, 210 }.Select(minute => clock?.Format(minute * 60, session.Localizer.Culture));
            var times = Enumerable.Range(0, ReadingCount).Select(page.Chart.Chart.Slots[0].History.GetTime);

            texts.Should().Equal("31. Okt., 02:00:00", "31. Okt., 02:00:00", "31. Okt., 03:00:00");
            times.Should().Equal(Enumerable.Range(0, ReadingCount).Select(minute => minute * 60d));
            page.Items[0].Started.Should().Be("31.10.2027 00:30");
        });
    }

    [Fact]
    public Task Note_SeveralRecordings_ReplacesAllOfThemAndIsSaved()
    {
        return RunAsync([Create(1, 0) with { Note = "Old" }, Create(2, 1)], async (session, window) =>
        {
            var page = await OpenAsync(session);
            page.Select([.. page.Items]);
            Dispatcher.UIThread.RunJobs();
            var box = Find<TextBox>(window, "NoteBox");
            var (text, placeholder) = (box.Text, box.PlaceholderText);

            box.Focus();
            window.KeyTextInput("New");
            Dispatcher.UIThread.RunJobs();

            (text, placeholder).Should().Be(("", "Different notes. A new text replaces all of them."));
            page.Items.Select(item => item.Recording.Note).Should().Equal("New", "New");
            session.Recorder.Close();
        },
        recordings => recordings.Should().OnlyContain(recording => recording.Note == "New"));
    }

    [Fact]
    public Task Note_OtherRecordingSelected_ShowsItsNoteAndChangesNothing()
    {
        return RunAsync([Create(1, 0) with { Note = "First" }, Create(2, 1) with { Note = "Second" }], async (session, window) =>
        {
            var page = await OpenAsync(session);
            var box = Find<TextBox>(window, "NoteBox");
            var before = box.Text;

            page.Select([page.Items[1]]);
            Dispatcher.UIThread.RunJobs();

            (before, box.Text).Should().Be(("Second", "First"));
            page.Items.Select(item => item.Recording.Note).Should().Equal("Second", "First");
        });
    }

    [Fact]
    public Task Keep_ButtonsClicked_ProtectsTheRecordings()
    {
        return RunAsync([Create(1, 0), Create(2, 1)], async (session, window) =>
        {
            var page = await OpenAsync(session);

            Click(window, Find<Button>(window, "KeepButton"));
            var first = page.Items.Select(item => item.IsKept).ToArray();
            Click(window, window.GetVisualDescendants().OfType<Button>().Last(button => button.Classes.Contains("keep")));

            first.Should().Equal(true, false);
            page.Items.Should().OnlyContain(item => item.IsKept);
            session.Recorder.Close();
        },
        recordings => recordings.Should().OnlyContain(recording => recording.IsKept));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Delete_KeyPressed_AsksFirst(bool isConfirmed)
    {
        return RunAsync([Create(1, 0), Create(2, 1)], async (session, window) =>
        {
            var page = await OpenAsync(session);
            var list = Find<ListBox>(window, "RecordingList");
            list.ContainerFromIndex(0)?.Focus();

            window.KeyPress(Key.Delete, RawInputModifiers.None, PhysicalKey.Delete, null);
            Dispatcher.UIThread.RunJobs();
            var question = page.DeleteQuestion;
            var isVisible = Find<Border>(window, "DeleteWarning").IsEffectivelyVisible;
            var isCancelFocused = Find<Button>(window, "CancelDeleteButton").IsFocused;
            Click(window, Find<Button>(window, isConfirmed ? "ConfirmDeleteButton" : "CancelDeleteButton"));
            await TestApp.WaitUntilAsync(() => !page.IsDeleteWarningVisible && page.Items.Count == (isConfirmed ? 1 : 2));
            Dispatcher.UIThread.RunJobs();

            (isVisible, isCancelFocused).Should().Be((true, true));
            list.ContainerFromIndex(0)?.IsFocused.Should().BeTrue();
            question.Should().StartWith("Delete the recording “Eneloop” from ");
            page.Selected.Count.Should().Be(isConfirmed ? 0 : 1);
            page.DeleteError.Should().BeNull();
            session.Recorder.Close();
        },
        recordings => recordings.Should().HaveCount(isConfirmed ? 1 : 2));
    }

    [Fact]
    public Task Running_Selected_GrowsAndCannotBeDeleted()
    {
        return RunAsync([Create(1, 0)], async (session, window) =>
        {
            await TestApp.WaitForValuesAsync(session);
            await TestApp.WaitUntilAsync(() => session.Recorder.RecordedSlots.Count == 4);
            session.Monitor.PollingRate = PollingRate.HighestResolution;
            var page = await OpenAsync(session);
            var latest = page.Chart.Chart.Slots[0].History.Latest;

            await TestApp.WaitUntilAsync(() => page.Chart.Chart.Slots[0].History.Latest > latest);
            page.RequestDelete();

            page.Items.Select(item => item.Recording.IsUnfinished).Should().Equal(true, true, true, true, false);
            page.Selected[0].Status.Should().BeOneOf(RecordingStatus.Charging, RecordingStatus.Discharging);
            (page.CanDelete, page.IsDeleteWarningVisible).Should().Be((false, false));
            page.DeleteExplanation.Should().Be("A recording that has not ended cannot be deleted.");
            Find<Button>(window, "DeleteButton").IsEffectivelyEnabled.Should().BeFalse();
        }, isPluggedIn: true);
    }

    [Fact]
    public Task Temperature_FahrenheitRecording_IsConverted()
    {
        return RunAsync([Create(1, 0) with { TemperatureUnit = TemperatureUnit.Fahrenheit }], async (session, window) =>
        {
            var page = await OpenAsync(session);

            page.Chart.Chart.Slots[0].History.TemperatureUnit.Should().Be(TemperatureUnit.Fahrenheit);
            FindTexts(window).Should().Contain("88.1 °F");
        });
    }

    #endregion

    #region Private Methods

    private static Recording Create(long id, int slot)
    {
        var start = Start.AddDays(id - 1);

        return new Recording(id, slot, start)
        {
            BatteryType = BatteryType.Eneloop,
            Mode = ChargeMode.Discharge,
            LastReadingAt = start.AddMinutes(ReadingCount - 1),
            End = RecordingEnd.Finished,
            ReadingCount = ReadingCount,
            MaximumTemperatureC = 31.2m,
            ResistanceMilliohm = 38,
            Settings = new SlotSettings { BatteryType = BatteryType.Eneloop, Mode = ChargeMode.Discharge, DischargeCurrentMa = 500 },
            Steps = [new RecordedStep(SlotStatus.Discharge, 1, 0, 1921.4m, 2420)],
        };
    }

    private static void Save(TemporaryFolder folder, IReadOnlyList<Recording> recordings)
    {
        using var store = new RecordingStore(folder.RecordingsFile);
        store.Open();

        foreach (var recording in recordings)
        {
            store.Save(
            [
                .. Enumerable.Range(0, recording.ReadingCount).Select(index => new RecordingUpdate(
                    recording with { ReadingCount = index + 1 },
                    new RecordedReading { TimeMs = index * MinuteMs, VoltageMv = 1400 - index, CurrentMa = 500, BatteryTemperatureC = 25 })),
            ],
            [new RecordingRemark(recording.Id, recording.IsKept, recording.Note)]);
        }
    }

    /// <param name="recordings">What is in the file at the start of the app.</param>
    /// <param name="test">The test. It has to close the recorder if it checks the file afterwards.</param>
    /// <param name="check">Checks what is in the file after the end of the app.</param>
    /// <param name="isPluggedIn">True if there is a charger with four running slots.</param>
    private static Task RunAsync(
        IReadOnlyList<Recording> recordings,
        Func<AppSession, MainWindow, Task> test,
        Action<IReadOnlyList<Recording>>? check = null,
        bool isPluggedIn = false)
    {
        return TestApp.RunAsync(async () =>
        {
            using var folder = new TemporaryFolder();
            using var stop = new CancellationTokenSource();
            Save(folder, recordings);
            var session = new AppSession(
                new SettingsStore(folder.SettingsFile),
                new PresetStore(folder.PresetsFile),
                new RecordingStore(folder.RecordingsFile),
                new TestConnector { IsPluggedIn = isPluggedIn });
            ((RechargedApp?)Application.Current)?.Attach(session);
            var window = new MainWindow { DataContext = session.MainViewModel };
            window.Show();
            var recording = session.Recorder.RunAsync(stop.Token);
            var monitoring = session.Monitor.RunAsync(stop.Token);

            try
            {
                await TestApp.WaitUntilAsync(() => session.Recorder.IsLoaded);
                await test(session, window);
            }
            finally
            {
                await stop.CancelAsync();
                await monitoring;
                await recording;
                session.Recorder.Close();
                window.Close();
            }

            using var store = new RecordingStore(folder.RecordingsFile);
            store.Open();
            check?.Invoke(store.Load());
        });
    }

    private static RecordingsViewModel ShowPage(AppSession session)
    {
        session.MainViewModel.Pages[1].IsSelected = true;
        Dispatcher.UIThread.RunJobs();

        return session.MainViewModel.Recordings;
    }

    /// <summary>Opens the page and waits for the curves of the first recording.</summary>
    private static async Task<RecordingsViewModel> OpenAsync(AppSession session)
    {
        var page = ShowPage(session);
        await TestApp.WaitUntilAsync(() => page.Chart.HasValues);

        return page;
    }

    private static T Find<T>(Visual visual, string name)
        where T : Control
    {
        return visual.GetVisualDescendants().OfType<T>().Single(control => control.Name == name && control.FindAncestorOfType<RecordingsView>() is not null);
    }

    private static string?[] FindTexts(Visual visual)
    {
        return [.. visual.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible).Select(text => text.Text)];
    }

    /// <summary>Returns all colors in a part of the window.</summary>
    private static HashSet<uint> FindColors(MainWindow window, Rect area)
    {
        using var bitmap = window.CaptureRenderedFrame() ?? throw new InvalidOperationException("There is no picture.");
        using var buffer = bitmap.Lock();
        var colors = new HashSet<uint>();

        for (var y = (int)area.Top; y < (int)area.Bottom; y++)
        {
            for (var x = (int)area.Left; x < (int)area.Right; x++)
            {
                // With little-endian numbers, this is the order that Skia uses, too.
                colors.Add((uint)Marshal.ReadInt32(buffer.Address, (y * buffer.RowBytes) + (x * sizeof(int))));
            }
        }

        return colors;
    }

    private static void Click(MainWindow window, Visual visual)
    {
        var point = visual.TranslatePoint(new Point(visual.Bounds.Width / 2, visual.Bounds.Height / 2), window) ?? default;
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    #endregion
}
