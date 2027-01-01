using System.Text.Json;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Exceptions;
using Mc3000Recharged.Core.Enums;
using Microsoft.Data.Sqlite;

namespace Mc3000Recharged.App.Recordings;

/// <summary>
/// Reads and writes the file with the recordings, which is an SQLite database. New readings are first added in small blocks without
/// compression, and later combined into large ones. While it is open, no other program can use the file. All methods may be called by any
/// thread, but not by the one of the user interface while the app is running, because they wait for the drive.
/// </summary>
/// <param name="file">The database. The files beside it that begin with the same name belong to it.</param>
internal sealed class RecordingStore(string file) : IDisposable
{
    #region Constants

    /// <summary>Has to be raised if an older app would misunderstand or damage the file.</summary>
    internal const int CurrentVersion = 1;

    /// <summary>The number of readings in a large block, which are about 70 minutes at the standard polling rate.</summary>
    internal const int BlockSize = 4096;

    private const string FileName = "recordings.db";

    /// <summary>Recordings of the simulated charger must never be mixed up with real ones.</summary>
    private const string SimulatedFileName = "recordings-simulated.db";

    /// <summary>"MC3R" in ASCII. It says that the database belongs to this app.</summary>
    private const long ApplicationId = 0x4D433352;

    /// <summary>In seconds. Another program may have the file open, but only before this app does. The app may be waiting to close.</summary>
    private const int Timeout = 1;

    /// <summary>The charger measures in tenths of a degree. A number with a comma would not always stay exactly the same.</summary>
    private const decimal TenthsPerDegree = 10;

    private const int SqliteBusy = 5;
    private const int SqliteLocked = 6;
    private const int SqliteFull = 13;
    private const int SqliteCorrupt = 11;
    private const int SqliteNotADatabase = 26;

    /// <summary>"kept" and "note" belong to the user. An update of a recording never changes them.</summary>
    private const string Schema = """
        CREATE TABLE recording (
            id INTEGER PRIMARY KEY,
            slot INTEGER NOT NULL,
            started_at INTEGER NOT NULL,
            last_reading_at INTEGER NOT NULL,
            end_reason INTEGER NOT NULL,
            error INTEGER,
            is_start_missing INTEGER NOT NULL,
            battery_type INTEGER NOT NULL,
            mode INTEGER NOT NULL,
            temperature_unit INTEGER NOT NULL,
            settings TEXT,
            preset_name TEXT,
            elapsed_seconds INTEGER NOT NULL,
            reading_count INTEGER NOT NULL,
            maximum_temperature_tenths INTEGER,
            resistance INTEGER,
            steps TEXT NOT NULL,
            kept INTEGER NOT NULL DEFAULT 0,
            note TEXT NOT NULL DEFAULT ''
        );
        CREATE TABLE block (
            recording_id INTEGER NOT NULL REFERENCES recording(id) ON DELETE CASCADE,
            first INTEGER NOT NULL,
            count INTEGER NOT NULL,
            data BLOB NOT NULL,
            PRIMARY KEY (recording_id, first)
        );
        """;

    private const string SaveRecording = """
        INSERT INTO recording (
            id, slot, started_at, last_reading_at, end_reason, error, is_start_missing, battery_type, mode, temperature_unit, settings,
            preset_name, elapsed_seconds, reading_count, maximum_temperature_tenths, resistance, steps)
        VALUES (
            $id, $slot, $startedAt, $lastReadingAt, $end, $error, $isStartMissing, $batteryType, $mode, $unit, $settings,
            $presetName, $elapsed, $count, $maximumTemperature, $resistance, $steps)
        ON CONFLICT (id) DO UPDATE SET
            last_reading_at = excluded.last_reading_at, end_reason = excluded.end_reason, error = excluded.error,
            temperature_unit = excluded.temperature_unit, settings = excluded.settings, preset_name = excluded.preset_name,
            elapsed_seconds = excluded.elapsed_seconds, reading_count = excluded.reading_count,
            maximum_temperature_tenths = excluded.maximum_temperature_tenths, resistance = excluded.resistance, steps = excluded.steps
        """;

    #endregion

    #region Fields

    private readonly Lock _sync = new();

    /// <summary>Null before it was opened, and after it was closed.</summary>
    private SqliteConnection? _connection;

    private bool _isDisposed;

    #endregion

    #region Properties

    /// <summary>For example %LOCALAPPDATA%\MC3000 Recharged on Windows, and ~/.local/share/mc3000-recharged on Linux.</summary>
    internal static string DefaultFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify),
        OperatingSystem.IsLinux() ? "mc3000-recharged" : "MC3000 Recharged");

    #endregion

    #region Public Methods

    public void Dispose()
    {
        lock (_sync)
        {
            _isDisposed = true;
            _connection?.Dispose();
            _connection = null;
        }
    }

    #endregion

    #region Internal Methods

    internal static string GetDefaultFile(bool isSimulated) => Path.Combine(DefaultFolder, isSimulated ? SimulatedFileName : FileName);

    /// <summary>Opens the file, or creates it if there is none. A file that cannot be used stays as it is.</summary>
    /// <exception cref="RecordingException">The file cannot be used.</exception>
    internal void Open()
    {
        Run(() =>
        {
            // An attempt can still be running in another thread while the app is closing.
            if (_isDisposed)
            {
                throw new RecordingException(RecordingProblem.NotWritable);
            }

            // It would lock out the new connection as well.
            _connection?.Dispose();
            _connection = null;

            if (Path.GetDirectoryName(file) is { Length: > 0 } folder)
            {
                Directory.CreateDirectory(folder);
            }

            var options = new SqliteConnectionStringBuilder
            {
                DataSource = file,

                // A pool would keep the file open after the end.
                Pooling = false,
                DefaultTimeout = Timeout,
                ForeignKeys = true,
            };
            var connection = new SqliteConnection(options.ToString());

            try
            {
                connection.Open();
                Prepare(connection);
                _connection = connection;
            }
            catch
            {
                connection.Dispose();

                throw;
            }

            return true;
        });
    }

    /// <summary>Returns a number that is higher than all others in the file.</summary>
    /// <exception cref="RecordingException">The file cannot be read.</exception>
    internal long GetNextId() => Run(() => ReadNumber(GetConnection(), "SELECT COALESCE(MAX(id), 0) + 1 FROM recording"));

    /// <summary>Returns all recordings, from the oldest to the latest one.</summary>
    /// <exception cref="RecordingException">The file cannot be read.</exception>
    internal IReadOnlyList<Recording> Load()
    {
        return Run(() =>
        {
            using var command = CreateCommand(GetConnection(), "SELECT * FROM recording ORDER BY id");
            using var row = command.ExecuteReader();
            var recordings = new List<Recording>();

            while (row.Read())
            {
                recordings.Add(ReadRecording(row));
            }

            return recordings;
        });
    }

    /// <exception cref="RecordingException">The file cannot be read.</exception>
    internal IReadOnlyList<RecordedReading> LoadReadings(long id)
    {
        var blocks = Run(() => LoadBlocks(GetConnection(), id, 0));

        // This can take a while for a long recording, and must not delay saving.
        return Translate(() => blocks.SelectMany(ReadingBlock.Decode).ToArray());
    }

    /// <summary>Saves everything or nothing.</summary>
    /// <param name="updates">In the order in which they have happened.</param>
    /// <param name="remarks">What the user has changed. Their recordings are either in the file or in the updates.</param>
    /// <exception cref="RecordingException">Nothing was saved.</exception>
    internal void Save(IReadOnlyList<RecordingUpdate> updates, IReadOnlyCollection<RecordingRemark>? remarks = null)
    {
        Run(() =>
        {
            var connection = GetConnection();
            using var transaction = connection.BeginTransaction();

            foreach (var group in updates.GroupBy(update => update.Recording.Id))
            {
                Save(connection, [.. group]);
            }

            foreach (var remark in remarks ?? [])
            {
                Execute(
                    connection,
                    "UPDATE recording SET kept = $kept, note = $note WHERE id = $id",
                    ("$id", remark.Id),
                    ("$kept", remark.IsKept),
                    ("$note", remark.Note));
            }

            transaction.Commit();

            return true;
        });
    }

    /// <summary>Deletes all of these recordings or none of them, and returns their space to the drive.</summary>
    /// <exception cref="RecordingException">Nothing was deleted.</exception>
    internal void Delete(IReadOnlyList<long> ids)
    {
        Run(() =>
        {
            var connection = GetConnection();
            using var transaction = connection.BeginTransaction();

            foreach (var id in ids)
            {
                // The blocks are deleted with it.
                Execute(connection, "DELETE FROM recording WHERE id = $id", ("$id", id));
            }

            transaction.Commit();

            return true;
        });

        try
        {
            Run(() => ReleaseSpace(GetConnection()));
        }
        catch (RecordingException)
        {
            // The recordings are deleted anyway. New ones use the space, or the next attempt releases it.
        }
    }

    #endregion

    #region Private Methods

    private static void Prepare(SqliteConnection connection)
    {
        // Has to be set before the file is read for the first time. The lock is kept until the connection is closed.
        Execute(connection, "PRAGMA locking_mode = EXCLUSIVE");

        var version = ReadNumber(connection, "PRAGMA user_version");
        var isNew = version == 0 && ReadNumber(connection, "SELECT COUNT(*) FROM sqlite_schema") == 0;

        if (!isNew && (version == 0 || ReadNumber(connection, "PRAGMA application_id") != ApplicationId))
        {
            throw new RecordingException(RecordingProblem.Damaged);
        }

        if (version > CurrentVersion)
        {
            throw new RecordingException(RecordingProblem.NewerApp);
        }

        if (isNew)
        {
            // Makes it possible to return the space of deleted recordings to the drive. This has to be set before anything else.
            Execute(connection, "PRAGMA auto_vacuum = INCREMENTAL");
        }

        // Changes are first added to a second file, so that a crash cannot damage the database. FULL also protects the latest second
        // if the power fails. Both together take about 2 ms for each transaction.
        Execute(connection, "PRAGMA journal_mode = WAL");
        Execute(connection, "PRAGMA synchronous = FULL");

        if (isNew)
        {
            using var transaction = connection.BeginTransaction();
            Execute(connection, Schema);
            Execute(connection, $"PRAGMA application_id = {ApplicationId}");
            Execute(connection, $"PRAGMA user_version = {CurrentVersion}");
            transaction.Commit();
        }
    }

    /// <param name="connection">The open database.</param>
    /// <param name="updates">All of the same recording.</param>
    private static void Save(SqliteConnection connection, IReadOnlyList<RecordingUpdate> updates)
    {
        var recording = updates[^1].Recording;
        Execute(
            connection,
            SaveRecording,
            ("$id", recording.Id),
            ("$slot", recording.Slot),
            ("$startedAt", recording.StartedAt.ToUnixTimeMilliseconds()),
            ("$lastReadingAt", recording.LastReadingAt.ToUnixTimeMilliseconds()),
            ("$end", (int)recording.End),
            ("$error", (int?)recording.Error),
            ("$isStartMissing", recording.IsStartMissing),
            ("$batteryType", (int)recording.BatteryType),
            ("$mode", (int)recording.Mode),
            ("$unit", (int)recording.TemperatureUnit),
            ("$settings", recording.Settings is { } settings ? JsonSerializer.Serialize(settings, RecordingJsonContext.Default.SlotSettings) : null),
            ("$presetName", recording.PresetName),
            ("$elapsed", (long)recording.Elapsed.TotalSeconds),
            ("$count", recording.ReadingCount),
            ("$maximumTemperature", (int?)(recording.MaximumTemperatureC * TenthsPerDegree)),
            ("$resistance", recording.ResistanceMilliohm),
            ("$steps", JsonSerializer.Serialize(recording.Steps, RecordingJsonContext.Default.IReadOnlyListRecordedStep)));

        var readings = updates.Where(update => update.Reading is not null).ToArray();

        if (readings.Length > 0)
        {
            var first = readings[0].Recording.ReadingCount - 1;
            SaveBlock(connection, recording.Id, first, [.. readings.Select(update => update.Reading ?? default)], isCompressed: false);

            if (recording.End == RecordingEnd.None && first / BlockSize != recording.ReadingCount / BlockSize)
            {
                Combine(connection, recording.Id);
            }
        }

        if (recording.End != RecordingEnd.None)
        {
            Combine(connection, recording.Id);
        }
    }

    /// <summary>Replaces all blocks since the last large one by a single compressed one.</summary>
    private static void Combine(SqliteConnection connection, long id)
    {
        // Everything after the last large block. If the drive was full for a long time, a single save can be as large and stays as it is.
        var first = ReadNumber(
            connection,
            "SELECT COALESCE(MAX(first + count), 0) FROM block WHERE recording_id = $id AND count >= $size",
            ("$id", id),
            ("$size", BlockSize / 2));
        var readings = LoadBlocks(connection, id, first).SelectMany(ReadingBlock.Decode).ToArray();

        if (readings.Length == 0)
        {
            return;
        }

        first = ReadNumber(connection, "SELECT MIN(first) FROM block WHERE recording_id = $id AND first >= $first", ("$id", id), ("$first", first));
        Execute(connection, "DELETE FROM block WHERE recording_id = $id AND first >= $first", ("$id", id), ("$first", first));
        SaveBlock(connection, id, first, readings, isCompressed: true);
    }

    private static bool ReleaseSpace(SqliteConnection connection)
    {
        using (var command = CreateCommand(connection, "PRAGMA incremental_vacuum"))
        using (var row = command.ExecuteReader())
        {
            // Each row stands for one page that was released. Without reading them, SQLite would stop after the first one.
            while (row.Read())
            {
            }
        }

        // The database itself only becomes smaller when the changes are moved from the second file into it.
        Execute(connection, "PRAGMA wal_checkpoint(TRUNCATE)");

        return true;
    }

    private static void SaveBlock(SqliteConnection connection, long id, long first, IReadOnlyList<RecordedReading> readings, bool isCompressed)
    {
        Execute(
            connection,
            "INSERT OR REPLACE INTO block (recording_id, first, count, data) VALUES ($id, $first, $count, $data)",
            ("$id", id),
            ("$first", first),
            ("$count", readings.Count),
            ("$data", ReadingBlock.Encode(readings, isCompressed)));
    }

    private static List<byte[]> LoadBlocks(SqliteConnection connection, long id, long first)
    {
        using var command = CreateCommand(
            connection, "SELECT data FROM block WHERE recording_id = $id AND first >= $first ORDER BY first", ("$id", id), ("$first", first));
        using var row = command.ExecuteReader();
        var blocks = new List<byte[]>();

        while (row.Read())
        {
            blocks.Add(row.GetFieldValue<byte[]>(0));
        }

        return blocks;
    }

    private static Recording ReadRecording(SqliteDataReader row)
    {
        return new Recording(Get<long>("id"), Get<int>("slot"), GetTime("started_at"))
        {
            LastReadingAt = GetTime("last_reading_at"),
            End = (RecordingEnd)Get<int>("end_reason"),
            Error = GetNumber("error") is { } error ? (SlotStatus)error : null,
            IsStartMissing = Get<bool>("is_start_missing"),
            BatteryType = (BatteryType)Get<int>("battery_type"),
            Mode = (ChargeMode)Get<int>("mode"),
            TemperatureUnit = (TemperatureUnit)Get<int>("temperature_unit"),
            Settings = GetText("settings") is { } settings
                ? JsonSerializer.Deserialize(settings, RecordingJsonContext.Default.SlotSettings)
                : null,
            PresetName = GetText("preset_name"),
            Elapsed = TimeSpan.FromSeconds(Get<long>("elapsed_seconds")),
            ReadingCount = Get<int>("reading_count"),
            MaximumTemperatureC = GetNumber("maximum_temperature_tenths") / TenthsPerDegree,
            ResistanceMilliohm = GetNumber("resistance"),
            Steps = JsonSerializer.Deserialize(Get<string>("steps"), RecordingJsonContext.Default.IReadOnlyListRecordedStep) ?? [],
            IsKept = Get<bool>("kept"),
            Note = Get<string>("note"),
        };

        T Get<T>(string column) => row.GetFieldValue<T>(row.GetOrdinal(column));

        int? GetNumber(string column) => row.IsDBNull(row.GetOrdinal(column)) ? null : Get<int>(column);

        string? GetText(string column) => row.IsDBNull(row.GetOrdinal(column)) ? null : Get<string>(column);

        DateTimeOffset GetTime(string column) => DateTimeOffset.FromUnixTimeMilliseconds(Get<long>(column));
    }

    private static SqliteCommand CreateCommand(SqliteConnection connection, string sql, params ReadOnlySpan<(string Name, object? Value)> values)
    {
        var command = connection.CreateCommand();
        command.CommandText = sql;

        foreach (var (name, value) in values)
        {
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        }

        return command;
    }

    private static void Execute(SqliteConnection connection, string sql, params ReadOnlySpan<(string Name, object? Value)> values)
    {
        using var command = CreateCommand(connection, sql, values);
        command.ExecuteNonQuery();
    }

    private static long ReadNumber(SqliteConnection connection, string sql, params ReadOnlySpan<(string Name, object? Value)> values)
    {
        using var command = CreateCommand(connection, sql, values);

        return command.ExecuteScalar() is long number ? number : 0;
    }

    /// <exception cref="RecordingException">The action has failed because of the file or the drive.</exception>
    private static T Translate<T>(Func<T> action)
    {
        try
        {
            return action();
        }
        catch (SqliteException exception)
        {
            throw new RecordingException(
                exception.SqliteErrorCode switch
                {
                    SqliteBusy or SqliteLocked => RecordingProblem.InUse,
                    SqliteFull => RecordingProblem.DiskFull,
                    SqliteCorrupt or SqliteNotADatabase => RecordingProblem.Damaged,
                    _ => RecordingProblem.NotWritable,
                },
                exception);
        }
        catch (Exception exception) when (exception is InvalidDataException or JsonException)
        {
            throw new RecordingException(RecordingProblem.Damaged, exception);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new RecordingException(RecordingProblem.NotWritable, exception);
        }
    }

    private SqliteConnection GetConnection() => _connection ?? throw new RecordingException(RecordingProblem.NotWritable);

    /// <exception cref="RecordingException">The action has failed because of the file or the drive.</exception>
    private T Run<T>(Func<T> action)
    {
        return Translate(() =>
        {
            lock (_sync)
            {
                return action();
            }
        });
    }

    #endregion
}
