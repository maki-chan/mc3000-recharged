using Mc3000Recharged.App.Presets;
using Mc3000Recharged.App.Settings;
using Mc3000Recharged.App.Tests.Support;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.App.Tests;

public sealed class PresetStoreTests
{
    #region Fields

    /// <summary>Every value differs from the others, so that a mix-up in the file would be found.</summary>
    private static readonly SlotSettings Settings = new()
    {
        BatteryType = BatteryType.Eneloop,
        Mode = ChargeMode.Cycle,
        CapacityMah = 2300,
        ChargeCurrentMa = 1010,
        ChargeCutoffMv = 1660,
        ChargeEndCurrentMa = 110,
        DischargeCurrentMa = 510,
        DischargeCutoffMv = 910,
        DischargeEndCurrentMa = 120,
        CycleMode = CycleMode.DischargeCharge,
        Cycles = 3,
        ChargeRestMinutes = 11,
        DischargeRestMinutes = 12,
        DeltaPeakMv = 5,
        TrickleCurrentMa = 30,
        TrickleTime = TrickleTime.Rest,
        RestartVoltageMv = 1360,
        CutTemperature = 113,
        TemperatureUnit = TemperatureUnit.Fahrenheit,
        CutTimeMinutes = 180,
    };

    #endregion

    #region Public Methods

    [Fact]
    public void Load_SavedPresets_ReturnsTheSameValuesAndUnits()
    {
        using var folder = new TemporaryFolder();
        Preset[] presets =
        [
            new("Eneloop AA", 2000, Settings),
            new("Größe „C“", 0, Settings with { CutTemperature = 45, TemperatureUnit = TemperatureUnit.Celsius }),
        ];

        var isSaved = new PresetStore(folder.PresetsFile).TrySave(presets);
        var store = new PresetStore(folder.PresetsFile);
        var loaded = store.Load();

        isSaved.Should().BeTrue();
        loaded.Should().Equal(presets);
        store.IsComplete.Should().BeTrue();
        File.ReadAllText(folder.PresetsFile).Should().Contain("\"temperatureUnit\": \"Fahrenheit\"").And.Contain("\"version\": 1,");
    }

    [Fact]
    public void Load_NoFile_ReturnsNothing()
    {
        using var folder = new TemporaryFolder();
        var store = new PresetStore(folder.PresetsFile);

        var presets = store.Load();

        presets.Should().BeEmpty();
        store.IsComplete.Should().BeTrue();
    }

    /// <summary>A missing or wrong value must never become 0 or the other unit.</summary>
    [Theory]
    [InlineData("\"temperatureUnit\": \"Fahrenheit\",", "")]
    [InlineData("\"Fahrenheit\"", "\"Celsius\"")]
    [InlineData("\"Fahrenheit\"", "\"Kelvin\"")]
    [InlineData("\"Fahrenheit\"", "7")]
    [InlineData("\"cutOffTemperature\": 113", "\"cutOffTemperature\": 159")]
    [InlineData("\"chargeEndVoltageMv\": 1660", "\"chargeEndVoltageMv\": 4200")]
    [InlineData("\"name\": \"Second\"", "\"name\": \" \"")]
    [InlineData("\"name\": \"Second\"", "\"name\": null")]
    [InlineData("\"name\": \"Second\"", "\"name\": \"Sec\\nond\"")]
    [InlineData("\"name\": \"Second\"", "\"name\": \"\\ud800\"")]
    [InlineData("\"nominalCapacityMah\": 1", "\"nominalCapacityMah\": -1")]
    public void Load_OnePresetNotAllowed_KeepsTheOthersAndACopy(string old, string replacement)
    {
        using var folder = new TemporaryFolder();
        new PresetStore(folder.PresetsFile).TrySave([new Preset("First", 0, Settings), new Preset("Second", 1, Settings)]);
        var text = File.ReadAllText(folder.PresetsFile);
        var second = text.IndexOf("Second", StringComparison.Ordinal) - "\"name\": \"".Length;
        var damaged = text[..second] + text[second..].Replace(old, replacement);
        folder.WritePresets(damaged);
        var store = new PresetStore(folder.PresetsFile);

        var presets = store.Load();

        damaged.Should().NotBe(text);
        presets.Select(preset => preset.Name).Should().Equal("First");
        store.IsComplete.Should().BeFalse();
        File.ReadAllText(folder.PresetsFile + ".damaged").Should().Be(damaged);
    }

    [Theory]
    [InlineData("no json")]
    [InlineData("{}")]
    [InlineData("null")]
    [InlineData("{ \"presets\": 5 }")]
    [InlineData("{ \"version\": 0, \"presets\": [] }")]
    [InlineData("{ \"version\": \"new\", \"presets\": [] }")]
    public void Load_DamagedFile_ReturnsNothingAndKeepsACopy(string content)
    {
        using var folder = new TemporaryFolder();
        folder.WritePresets(content);
        var store = new PresetStore(folder.PresetsFile);

        var presets = store.Load();

        presets.Should().BeEmpty();
        store.IsComplete.Should().BeFalse();
        File.ReadAllText(folder.PresetsFile + ".damaged").Should().Be(content);
    }

    /// <summary>The first test versions wrote no version yet.</summary>
    [Fact]
    public void Load_NoVersion_ReturnsAllPresets()
    {
        using var folder = new TemporaryFolder();
        Preset[] presets = [new("First", 0, Settings)];
        new PresetStore(folder.PresetsFile).TrySave(presets);
        folder.WritePresets(File.ReadAllText(folder.PresetsFile).Replace("\"version\": 1,", ""));
        var store = new PresetStore(folder.PresetsFile);

        var loaded = store.Load();

        File.ReadAllText(folder.PresetsFile).Should().NotContain("version");
        loaded.Should().Equal(presets);
        store.IsComplete.Should().BeTrue();
    }

    /// <summary>In a newer version, the same value could mean something else.</summary>
    [Fact]
    public void Load_NewerVersion_UsesNothingAndNeverReplacesTheFile()
    {
        using var folder = new TemporaryFolder();
        new PresetStore(folder.PresetsFile).TrySave([new Preset("First", 0, Settings)]);
        var newer = File.ReadAllText(folder.PresetsFile).Replace("\"version\": 1,", "\"version\": 2,");
        folder.WritePresets(newer);
        var store = new PresetStore(folder.PresetsFile);

        var presets = store.Load();
        var isSaved = store.TrySave([new Preset("New", 0, Settings)]);

        presets.Should().BeEmpty();
        isSaved.Should().BeFalse();
        (store.IsComplete, store.IsFromNewerApp).Should().Be((false, true));
        File.ReadAllText(folder.PresetsFile).Should().Be(newer).And.Contain("\"version\": 2,");
        folder.FileNames.Should().Equal("presets.json");
    }

    [Fact]
    public void TrySave_DamagedFileCouldNotBeCopied_DoesNotReplaceIt()
    {
        using var folder = new TemporaryFolder();
        folder.WritePresets("no json");
        Directory.CreateDirectory(folder.PresetsFile + ".damaged");
        var store = new PresetStore(folder.PresetsFile);
        store.Load();

        var isSaved = store.TrySave([new Preset("New", 0, Settings)]);

        isSaved.Should().BeFalse();
        File.ReadAllText(folder.PresetsFile).Should().Be("no json");
    }

    [Fact]
    public void DefaultFile_ComparedWithSettings_IsAnotherFileInTheSameFolder()
    {
        var file = PresetStore.DefaultFile;

        file.Should().NotBe(SettingsStore.DefaultFile);
        Path.GetDirectoryName(file).Should().Be(Path.GetDirectoryName(SettingsStore.DefaultFile));
    }

    #endregion
}
