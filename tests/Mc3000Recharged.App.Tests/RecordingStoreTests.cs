using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Exceptions;
using Mc3000Recharged.App.Recordings;
using Mc3000Recharged.App.TestSupport;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Protocol;
using Microsoft.Data.Sqlite;

namespace Mc3000Recharged.App.Tests;

public sealed class RecordingStoreTests : IDisposable
{
    #region Fields

    private readonly TemporaryFolder _folder = new();

    #endregion

    #region Public Methods

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void Load_SavedRecording_ReturnsEverything()
    {
        var recording = Create(7) with
        {
            End = RecordingEnd.Error,
            Error = SlotStatus.BatteryTooHot,
            IsStartMissing = true,
            TemperatureUnit = TemperatureUnit.Fahrenheit,

            // The charger can report a trickle time that has no name.
            Settings = new SlotSettings { BatteryType = BatteryType.Eneloop, DischargeCurrentMa = 500, TrickleTime = (TrickleTime)9 },
            PresetName = "Eneloop AA; '\"",
            Elapsed = TimeSpan.FromSeconds(13_831),
            MaximumTemperatureC = 31.2m,
            ResistanceMilliohm = 38,
            Steps = [new RecordedStep(SlotStatus.Discharge, 1, 0, 1921.4m, 2420), new RecordedStep((SlotStatus)77, 2, 5, 0, 0)],
        };
        Use(store => store.Save([new RecordingUpdate(recording)]));

        var loaded = Use(store => (Recordings: store.Load(), NextId: store.GetNextId()));

        loaded.NextId.Should().Be(8);
        loaded.Recordings.Should().HaveCount(1);
        loaded.Recordings[0].Steps.Should().Equal(recording.Steps);
        (loaded.Recordings[0] with { Steps = recording.Steps }).Should().Be(recording);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Save_ManyReadings_CombinesBlocksAndKeepsEveryReading(bool hasEnded)
    {
        const int batchSize = 7;
        var recording = Create(1);
        var updates = Enumerable.Range(0, (2 * RecordingStore.BlockSize) + 3)
            .Select(index => new RecordingUpdate(recording with { ReadingCount = index + 1 }, new RecordedReading { TimeMs = index * 1000, VoltageMv = index }))
            .ToArray();

        var readings = Use(store =>
        {
            foreach (var batch in updates.Chunk(batchSize))
            {
                store.Save(batch);
            }

            store.Save([new RecordingUpdate(updates[^1].Recording with { End = hasEnded ? RecordingEnd.Finished : RecordingEnd.None })]);

            return store.LoadReadings(1);
        });

        readings.Should().Equal(updates.Select(update => update.Reading ?? default));
        ReadNumber("SELECT COUNT(*) FROM block").Should().BeLessThanOrEqualTo(3);
        ReadNumber("SELECT SUM(count) FROM block").Should().Be(updates.Length);
    }

    /// <summary>The user can change both while the slot is still running.</summary>
    [Fact]
    public void Save_KeptAndNoteAlreadySet_DoesNotChangeThem()
    {
        Use(store => store.Save([new RecordingUpdate(Create(1))]));
        Execute("UPDATE recording SET kept = 1, note = 'Annual check'");

        Use(store => store.Save([new RecordingUpdate(Create(1) with { ReadingCount = 5 })]));

        ReadNumber("SELECT COUNT(*) FROM recording WHERE kept = 1 AND note = 'Annual check' AND reading_count = 5").Should().Be(1);
    }

    [Fact]
    public void Save_RemarkOfNewRecording_IsSavedWithIt()
    {
        Use(store => store.Save([new RecordingUpdate(Create(1)), new RecordingUpdate(Create(2))], [new RecordingRemark(2, true, "Cell 3;\n'new'")]));

        var loaded = Use(store => store.Load());

        loaded.Select(recording => (recording.Id, recording.IsKept, recording.Note)).Should().BeEquivalentTo([(1L, false, ""), (2L, true, "Cell 3;\n'new'")]);
    }

    [Fact]
    public void Delete_LongRecording_RemovesItsReadingsAndReturnsTheSpace()
    {
        const int readingCount = 20_000;
        var random = new Random(1);
        Use(store => store.Save(
        [
            new RecordingUpdate(Create(1) with { ReadingCount = 1 }, new RecordedReading { VoltageMv = 1400 }),
            .. Enumerable.Range(0, readingCount).Select(index => new RecordingUpdate(
                Create(2) with { ReadingCount = index + 1 },
                new RecordedReading { TimeMs = index * 1000, VoltageMv = random.Next(5000), CurrentMa = random.Next(5000) })),
        ]));
        var before = new FileInfo(_folder.RecordingsFile).Length;

        // The space has to be free at once, and not only after the app was closed.
        var (readings, length, logLength) = Use(store =>
        {
            store.Delete([2]);

            return (store.LoadReadings(1), new FileInfo(_folder.RecordingsFile).Length, new FileInfo($"{_folder.RecordingsFile}-wal").Length);
        });

        readings.Should().ContainSingle();
        ReadNumber("SELECT COUNT(*) FROM recording").Should().Be(1);
        ReadNumber("SELECT COUNT(*) FROM block").Should().Be(1);
        ReadNumber("PRAGMA freelist_count").Should().Be(0);
        length.Should().BeLessThan(before / 2);
        logLength.Should().Be(0);
    }

    [Theory]
    [InlineData("PRAGMA user_version = 2", RecordingProblem.NewerApp)]
    [InlineData("PRAGMA application_id = 5", RecordingProblem.Damaged)]
    [InlineData("PRAGMA user_version = 0", RecordingProblem.Damaged)]
    public void Open_FileOfAnotherApp_LeavesItAsItIs(string change, object problem)
    {
        Use(store => store.Save([new RecordingUpdate(Create(1))]));
        Execute(change);
        var before = File.ReadAllBytes(_folder.RecordingsFile);

        var act = () => Use(_ => { });

        act.Should().ThrowExactly<RecordingException>().Which.Problem.Should().Be((RecordingProblem)problem);
        File.ReadAllBytes(_folder.RecordingsFile).Should().Equal(before);
    }

    [Fact]
    public void Open_NotADatabase_LeavesItAsItIs()
    {
        var content = string.Concat(Enumerable.Repeat("This is not a database. ", 100));
        Directory.CreateDirectory(Path.GetDirectoryName(_folder.RecordingsFile) ?? "");
        File.WriteAllText(_folder.RecordingsFile, content);

        var act = () => Use(_ => { });

        act.Should().ThrowExactly<RecordingException>().Which.Problem.Should().Be(RecordingProblem.Damaged);
        File.ReadAllText(_folder.RecordingsFile).Should().Be(content);
    }

    [Fact]
    public void Open_FolderCannotBeCreated_Throws()
    {
        // A file with the name of the folder.
        File.WriteAllText(Path.GetDirectoryName(_folder.RecordingsFile) ?? "", "");

        var act = () => Use(_ => { });

        act.Should().ThrowExactly<RecordingException>().Which.Problem.Should().Be(RecordingProblem.NotWritable);
    }

    [Fact]
    public void Open_OpenInAnotherProgram_Throws()
    {
        Use(_ => { });
        using var other = new SqliteConnection($"Data Source={_folder.RecordingsFile};Pooling=False");
        other.Open();
        using var command = other.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM recording";
        command.ExecuteScalar();

        var act = () => Use(_ => { });

        act.Should().ThrowExactly<RecordingException>().Which.Problem.Should().Be(RecordingProblem.InUse);
    }

    [Theory]
    [InlineData("SELECT COUNT(*) FROM recording")]
    [InlineData("DELETE FROM recording")]
    public void Open_OtherPrograms_CanNeitherReadNorWrite(string sql)
    {
        using var store = new RecordingStore(_folder.RecordingsFile);
        store.Open();
        using var other = new SqliteConnection($"Data Source={_folder.RecordingsFile};Pooling=False;Default Timeout=1");
        other.Open();
        using var command = other.CreateCommand();
        command.CommandText = sql;

        var act = command.Invoking(x => x.ExecuteNonQuery());

        // SQLITE_BUSY.
        act.Should().ThrowExactly<SqliteException>().Which.SqliteErrorCode.Should().Be(5);
    }

    [Fact]
    public void Dispose_Always_LeavesOnlyTheDatabase()
    {
        Use(store => store.Save([new RecordingUpdate(Create(1))]));

        Directory.GetFiles(Path.GetDirectoryName(_folder.RecordingsFile) ?? "").Should().Equal(_folder.RecordingsFile);
    }

    [Fact]
    public void LoadReadings_DamagedBlock_Throws()
    {
        Use(store => store.Save([new RecordingUpdate(Create(1) with { ReadingCount = 1 }, new RecordedReading())]));
        Execute("UPDATE block SET data = x'0105'");

        var act = () => Use(store => store.LoadReadings(1));

        act.Should().ThrowExactly<RecordingException>().Which.Problem.Should().Be(RecordingProblem.Damaged);
    }

    [Fact]
    public void Save_BlockCannotBeAdded_SavesNothing()
    {
        Use(store => store.Save([new RecordingUpdate(Create(1))]));
        Execute("CREATE TRIGGER refuse BEFORE INSERT ON block BEGIN SELECT RAISE(FAIL, 'no space'); END");
        var update = new RecordingUpdate(Create(2) with { ReadingCount = 1 }, new RecordedReading());

        var act = () => Use(store => store.Save([update]));

        act.Should().ThrowExactly<RecordingException>();
        ReadNumber("SELECT COUNT(*) FROM recording").Should().Be(1);
    }

    [Fact]
    public void Save_Closed_Throws()
    {
        using var store = new RecordingStore(_folder.RecordingsFile);

        var act = store.Invoking(x => x.Save([new RecordingUpdate(Create(1))]));

        act.Should().ThrowExactly<RecordingException>();
    }

    [Fact]
    public void GetDefaultFile_Simulated_IsAnotherFile()
    {
        var files = new[] { RecordingStore.GetDefaultFile(isSimulated: true), RecordingStore.GetDefaultFile(isSimulated: false) };

        files.Select(Path.GetFileName).Should().Equal("recordings-simulated.db", "recordings.db");
    }

    #endregion

    #region Private Methods

    private static Recording Create(long id)
    {
        return new Recording(id, 2, new DateTimeOffset(2026, 12, 26, 18, 4, 0, 123, TimeSpan.Zero))
        {
            BatteryType = BatteryType.Eneloop,
            Mode = ChargeMode.Discharge,
            LastReadingAt = new DateTimeOffset(2026, 12, 26, 21, 54, 31, 456, TimeSpan.Zero),
        };
    }

    /// <summary>Opens the file like after a start of the app, and closes it again.</summary>
    private T Use<T>(Func<RecordingStore, T> use)
    {
        using var store = new RecordingStore(_folder.RecordingsFile);
        store.Open();

        return use(store);
    }

    private void Use(Action<RecordingStore> use)
    {
        Use(store =>
        {
            use(store);

            return true;
        });
    }

    private void Execute(string sql)
    {
        using var connection = new SqliteConnection($"Data Source={_folder.RecordingsFile};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private long ReadNumber(string sql)
    {
        using var connection = new SqliteConnection($"Data Source={_folder.RecordingsFile};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;

        return (long)(command.ExecuteScalar() ?? 0L);
    }

    #endregion
}
