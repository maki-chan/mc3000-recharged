using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Presets;
using Mc3000Recharged.App.Recordings;
using Mc3000Recharged.App.Settings;
using Mc3000Recharged.App.TestSupport;
using Mc3000Recharged.App.Views;
using Mc3000Recharged.Core.Enums;
using Microsoft.Data.Sqlite;

namespace Mc3000Recharged.App.Tests;

/// <summary>Tests the recording together with the rest of the app and a file.</summary>
public sealed class RecorderTests
{
    #region Public Methods

    /// <summary>The recorder must never do more than reading.</summary>
    [Fact]
    public Task Run_RealChargerRunning_RecordsAllSlotsAndOnlyReads()
    {
        // The simulator stands in for a real charger that may be written.
        var connector = new TestConnector { IsSimulated = false, AllowsWriting = true };

        return RunAsync(connector, async (session, _, folder) =>
        {
            await TestApp.WaitUntilAsync(() => session.Monitor.State == ConnectionState.Connected);
            session.Presets.Add(new Preset("Storage", 0, await session.Monitor.ReadSettingsAsync(3)));

            await WaitForSettingsAsync(session);
            session.Recorder.Close();
            var recordings = Load(folder);

            recordings.Select(recording => recording.Slot).Should().BeEquivalentTo([0, 1, 2, 3]);
            recordings.Should().OnlyContain(recording => recording.End == RecordingEnd.None && recording.Settings != null && recording.ReadingCount > 0);
            var last = recordings.Single(recording => recording.Slot == 3);
            (last.BatteryType, last.PresetName).Should().Be((BatteryType.LiFe, "Storage"));
            recordings.Single(recording => recording.Slot == 0).PresetName.Should().BeNull();
            connector.Commands.Should().BeSubsetOf([ChargerCommand.ReadLive, ChargerCommand.ReadSettings, ChargerCommand.ReadSystem]);
        });
    }

    [Fact]
    public Task Run_AllSlotsStopped_EndsTheRecordings()
    {
        return RunAsync(new TestConnector(), async (session, _, folder) =>
        {
            await TestApp.WaitForValuesAsync(session);
            await TestApp.WaitUntilAsync(() => session.Recorder.RecordedSlots.Count == 4);

            await session.Monitor.StopAllAsync();
            await TestApp.WaitUntilAsync(() => session.Recorder.RecordedSlots.Count == 0);
            session.Recorder.Close();

            Load(folder).Select(recording => recording.End).Should().Equal(Enumerable.Repeat(RecordingEnd.Stopped, 4));
        });
    }

    /// <summary>The user can already add a note while the slot is running. The next readings must not overwrite it.</summary>
    [Fact]
    public Task SetNote_SlotRunning_IsKeptAndSaved()
    {
        return RunAsync(new TestConnector(), async (session, _, folder) =>
        {
            await TestApp.WaitUntilAsync(() => session.Recorder.RecordedSlots.Count == 4);
            var id = session.Recorder.Recordings.First().Id;
            session.Recorder.SetNote([id], "Cell 3");
            session.Recorder.SetKept([id], true);
            var count = session.Recorder.Recordings.First().ReadingCount;

            await TestApp.WaitUntilAsync(() => session.Recorder.Recordings.First().ReadingCount > count);
            var known = session.Recorder.Recordings.First();
            session.Recorder.Close();
            var saved = Load(folder).Single(recording => recording.Id == id);

            (known.Note, known.IsKept).Should().Be(("Cell 3", true));
            (saved.Note, saved.IsKept).Should().Be(("Cell 3", true));
        });
    }

    [Fact]
    public Task LoadReadings_SlotRunning_ReturnsSavedAndWaitingReadings()
    {
        return RunAsync(new TestConnector(), async (session, _, _) =>
        {
            session.Monitor.PollingRate = PollingRate.HighestResolution;
            await TestApp.WaitUntilAsync(() => session.Recorder.Recordings.Any(recording => recording.ReadingCount >= 10));
            var recording = session.Recorder.Recordings.First(recording => recording.ReadingCount >= 10);

            var readings = await session.Recorder.LoadReadingsAsync(recording.Id);

            readings.Count.Should().BeGreaterThanOrEqualTo(recording.ReadingCount);
            readings.Select(reading => reading.TimeMs).Should().BeInAscendingOrder().And.OnlyHaveUniqueItems();
        });
    }

    [Fact]
    public Task Delete_RunningAndFinished_OnlyDeletesTheFinishedOne()
    {
        return RunAsync(
            new TestConnector(),
            async (session, _, folder) =>
            {
                await TestApp.WaitUntilAsync(() => session.Recorder.RecordedSlots.Count == 4);

                var isDeleted = await session.Recorder.DeleteAsync([.. session.Recorder.Recordings.Select(recording => recording.Id)]);
                session.Recorder.Close();

                isDeleted.Should().BeTrue();
                session.Recorder.Recordings.Should().HaveCount(4).And.OnlyContain(recording => recording.IsUnfinished);
                Load(folder).Select(recording => recording.Id).Should().BeEquivalentTo(session.Recorder.Recordings.Select(recording => recording.Id));
            },
            folder =>
            {
                using var store = new RecordingStore(folder.RecordingsFile);
                store.Open();
                store.Save([new RecordingUpdate(new Recording(1, 0, DateTimeOffset.UtcNow.AddDays(-1)) { End = RecordingEnd.Finished }, new RecordedReading())]);
            });
    }

    [Fact]
    public Task Run_UnfinishedRecordings_GoOnOnlyWithTheSameProgram()
    {
        // The first slot charges a Li-ion battery and has just been started, and the second one discharges.
        // With such a long run time, only the program counts, and not how long the test needs to start. SlotRecorderTests checks the times.
        var recording = new Recording(1, 0, DateTimeOffset.UtcNow)
        {
            BatteryType = BatteryType.LiIon,
            Elapsed = TimeSpan.FromSeconds(ushort.MaxValue),
            ReadingCount = 1,
        };

        return RunAsync(
            new TestConnector(),
            async (session, _, folder) =>
            {
                await TestApp.WaitUntilAsync(() => session.Recorder.RecordedSlots.Count == 4);

                // Resumed recordings count before the first reading, so every slot has to be read once more.
                var readingCount = 0;
                session.Monitor.ReadingReceived += (_, _) => readingCount++;
                await TestApp.WaitUntilAsync(() => readingCount >= 4);
                session.Recorder.Close();

                var recordings = Load(folder);
                recordings.Where(x => x.Slot == 0).Should().ContainSingle().Which.ReadingCount.Should().BeGreaterThan(1);
                recordings.Where(x => x.Slot == 1).Select(x => x.End).Should().Equal(RecordingEnd.ConnectionLost, RecordingEnd.None);
            },
            folder =>
            {
                using var store = new RecordingStore(folder.RecordingsFile);
                store.Open();
                store.Save([new RecordingUpdate(recording, new RecordedReading()), new RecordingUpdate(recording with { Id = 2, Slot = 1 }, new RecordedReading())]);
            });
    }

    [Fact]
    public Task Run_FolderNotWritableForAWhile_WarnsAndBeginsLater()
    {
        return RunAsync(
            new TestConnector(),
            async (session, window, folder) =>
            {
                await TestApp.WaitUntilAsync(() => session.Recorder.Problem == RecordingProblem.NotWritable);
                var before = FindTexts(window);

                File.Delete(Path.GetDirectoryName(folder.RecordingsFile) ?? "");
                await TestApp.WaitUntilAsync(() => session.Recorder.RecordedSlots.Count == 4);
                var after = FindTexts(window);

                before.Should().Contain("Recording is not possible right now.").And.Contain("The app cannot write to its folder for recordings.");
                after.Should().NotContain("Recording is not possible right now.");
            },

            // A file with the name of the folder.
            folder => File.WriteAllText(Path.GetDirectoryName(folder.RecordingsFile) ?? "", ""));
    }

    /// <summary>For example a database tool. It must never slow down the live values, and none of them may be missing afterwards.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Run_FileOpenInAnotherProgramForAWhile_WarnsAndCatchesUp(bool isClosedMeanwhile)
    {
        SqliteConnection? other = null;

        // Not before all readings can be counted.
        var connector = new TestConnector { IsPluggedIn = false };

        return RunAsync(
            connector,
            async (session, window, folder) =>
            {
                var expected = new int[4];
                session.Monitor.ReadingReceived += (_, reading) => expected[reading.Slot] += reading.Data is null ? 0 : 1;
                session.Monitor.PollingRate = PollingRate.HighestResolution;
                session.Recorder.RetryInterval = TimeSpan.FromMilliseconds(isClosedMeanwhile ? 60_000 : 50);
                connector.IsPluggedIn = true;
                await TestApp.WaitUntilAsync(() => session.Recorder.Problem == RecordingProblem.InUse && expected.Min() >= 5);
                var texts = FindTexts(window);

                other?.Dispose();

                if (!isClosedMeanwhile)
                {
                    await TestApp.WaitUntilAsync(() => session.Recorder.RecordedSlots.Count == 4);
                }

                session.Recorder.Close();
                using var store = new RecordingStore(folder.RecordingsFile);
                store.Open();
                var recordings = store.Load().OrderBy(recording => recording.Slot).ToArray();

                texts.Should().Contain(text => text != null && text.StartsWith("Another program has the recordings open"));
                recordings.Select(recording => recording.ReadingCount).Should().Equal(expected);

                foreach (var readings in recordings.Select(recording => store.LoadReadings(recording.Id)))
                {
                    readings.Select(reading => reading.TimeMs).Should().BeInAscendingOrder();
                    readings.Should().NotContain(reading => reading.IsAfterGap);
                }
            },
            folder => other = OpenInAnotherProgram(folder));
    }

    [Fact]
    public Task Close_RealChargerRunning_AsksFirst()
    {
        return RunAsync(new TestConnector { IsSimulated = false }, async (session, window, _) =>
        {
            await TestApp.WaitUntilAsync(() => session.Recorder.RecordedSlots.Count == 4);
            var dialog = session.MainViewModel.CloseApp;

            window.Close();
            Dispatcher.UIThread.RunJobs();
            var (isVisible, texts) = (window.IsVisible, FindTexts(window));
            dialog.CancelCommand.Execute(null);
            var isOpen = dialog.IsOpen;
            window.Close();
            dialog.ConfirmCommand.Execute(null);

            isVisible.Should().BeTrue();
            texts.Should().Contain("Close the app?").And.Contain(text => text != null && text.Contains("Slots 1, 2, 3 and 4"));
            isOpen.Should().BeFalse();
            window.IsVisible.Should().BeFalse();
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task Close_NothingWouldBeMissed_ClosesAtOnce(bool isSimulated)
    {
        // The simulated charger ends with the app, and without a charger, nothing is recorded.
        return RunAsync(new TestConnector { IsSimulated = isSimulated, IsPluggedIn = isSimulated }, async (session, window, _) =>
        {
            await TestApp.WaitUntilAsync(() => !isSimulated || session.Recorder.RecordedSlots.Count == 4);

            window.Close();

            window.IsVisible.Should().BeFalse();
        });
    }

    #endregion

    #region Private Methods

    private static Task RunAsync(
        TestConnector connector,
        Func<AppSession, MainWindow, TemporaryFolder, Task> test,
        Action<TemporaryFolder>? prepare = null)
    {
        return TestApp.RunAsync(async () =>
        {
            using var folder = new TemporaryFolder();
            using var stop = new CancellationTokenSource();
            prepare?.Invoke(folder);
            var session = new AppSession(
                new SettingsStore(folder.SettingsFile), new PresetStore(folder.PresetsFile), new RecordingStore(folder.RecordingsFile), connector);
            session.Recorder.RetryInterval = TimeSpan.FromMilliseconds(50);
            ((RechargedApp?)Application.Current)?.Attach(session);
            var window = new MainWindow { DataContext = session.MainViewModel };
            window.Show();
            var recording = session.Recorder.RunAsync(stop.Token);
            var monitoring = session.Monitor.RunAsync(stop.Token);

            try
            {
                await test(session, window, folder);
            }
            finally
            {
                await stop.CancelAsync();
                await monitoring;
                await recording;
                session.Recorder.Close();
                window.Close();
            }
        });
    }

    /// <summary>Waits until the settings of every slot have arrived while it was being recorded.</summary>
    private static async Task WaitForSettingsAsync(AppSession session)
    {
        var slots = new HashSet<int>();
        session.Monitor.SettingsReceived += (_, e) =>
        {
            if (e.Settings is not null && session.Recorder.RecordedSlots.Contains(e.Slot))
            {
                slots.Add(e.Slot);
            }
        };
        session.Monitor.PollingRate = PollingRate.HighestResolution;
        await TestApp.WaitUntilAsync(() => slots.Count == 4);
    }

    private static SqliteConnection OpenInAnotherProgram(TemporaryFolder folder)
    {
        using (var store = new RecordingStore(folder.RecordingsFile))
        {
            store.Open();
        }

        var connection = new SqliteConnection($"Data Source={folder.RecordingsFile};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM recording";
        command.ExecuteScalar();

        return connection;
    }

    private static IReadOnlyList<Recording> Load(TemporaryFolder folder)
    {
        using var store = new RecordingStore(folder.RecordingsFile);
        store.Open();

        return store.Load();
    }

    /// <summary>Returns only the texts that can be seen.</summary>
    private static string?[] FindTexts(Visual visual)
    {
        return [.. visual.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible).Select(text => text.Text)];
    }

    #endregion
}
