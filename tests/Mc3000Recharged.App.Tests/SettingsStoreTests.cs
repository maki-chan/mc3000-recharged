using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Settings;
using Mc3000Recharged.App.TestSupport;
using Mc3000Recharged.Core.Enums;

namespace Mc3000Recharged.App.Tests;

public sealed class SettingsStoreTests
{
    #region Public Methods

    [Fact]
    public void Load_MissingFile_ReturnsDefaults()
    {
        using var folder = new TemporaryFolder();

        var settings = new SettingsStore(folder.SettingsFile).Load();

        settings.Language.Should().Be(AppLanguage.English);
        settings.Theme.Should().Be(AppTheme.System);
        settings.PollingRate.Should().Be(PollingRate.Standard);
        settings.TimeRange.Should().Be(TimeRange.ThreeHours);
        settings.SlotChart.Quantities.Should().Be(Quantity.All);
        settings.SlotChart.Layout.Should().Be(ChartLayout.Mixed);
        settings.OverviewChart.Quantities.Should().Be(Quantity.Voltage);
        (settings.RecordingChart.Quantities, settings.ComparisonChart.Quantities).Should().Be((Quantity.All, Quantity.Voltage));
        settings.ChartMemory.Should().Be(ChartMemory.OneGigabyte);
    }

    [Fact]
    public void Load_AfterChange_ReturnsAllSettings()
    {
        using var folder = new TemporaryFolder();
        var changed = new AppSettings
        {
            Language = AppLanguage.German,
            Theme = AppTheme.Dark,
            PollingRate = PollingRate.HighResolution,
            TimeRange = TimeRange.All,
            SlotChart = new ChartOptions(Quantity.Voltage | Quantity.Temperature, ChartLayout.ByQuantity),
            OverviewChart = new ChartOptions(Quantity.Current | Quantity.Capacity, ChartLayout.BySlot),
            RecordingChart = new ChartOptions(Quantity.Temperature, ChartLayout.ByQuantity),
            ComparisonChart = new ChartOptions(Quantity.Capacity, ChartLayout.BySlot),
            ChartMemory = ChartMemory.FourGigabytes,
        };
        var service = new SettingsService(new SettingsStore(folder.SettingsFile));

        service.Change(_ => changed);
        var restarted = new SettingsService(new SettingsStore(folder.SettingsFile));

        service.HasSaveFailed.Should().BeFalse();
        restarted.Current.Should().Be(changed);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{ \"language\": \"Ger")]
    [InlineData("{ \"language\": 1 }")]
    [InlineData("[]")]
    public void Load_DamagedFile_ReturnsDefaultsAndKeepsCopy(string content)
    {
        using var folder = new TemporaryFolder();
        folder.WriteSettings(content);

        var settings = new SettingsStore(folder.SettingsFile).Load();

        settings.Should().Be(new AppSettings());
        File.ReadAllText(folder.SettingsFile + ".damaged").Should().Be(content);
    }

    [Fact]
    public void Load_DamagedFileThatCannotBeCopied_ReturnsDefaults()
    {
        using var folder = new TemporaryFolder();
        folder.WriteSettings("damaged");

        // A folder with the name of the copy.
        Directory.CreateDirectory(folder.SettingsFile + ".damaged");

        var settings = new SettingsStore(folder.SettingsFile).Load();

        settings.Should().Be(new AppSettings());
        File.ReadAllText(folder.SettingsFile).Should().Be("damaged");
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("{ \"language\": null, \"theme\": null, \"pollingRate\": null, \"timeRange\": null, \"quantities\": null, \"overviewQuantities\": null, \"chartMemory\": null }")]
    public void Load_MissingValues_ReturnsDefaultsWithoutCopy(string content)
    {
        using var folder = new TemporaryFolder();
        folder.WriteSettings(content);

        var settings = new SettingsStore(folder.SettingsFile).Load();

        settings.Should().Be(new AppSettings());
        File.Exists(folder.SettingsFile + ".damaged").Should().BeFalse();
    }

    [Fact]
    public void Load_UnknownValues_OnlyResetsThese()
    {
        using var folder = new TemporaryFolder();
        folder.WriteSettings("""{ "language": "Klingon", "theme": "17", "pollingRate": "HighResolution", "new": true }""");

        var settings = new SettingsStore(folder.SettingsFile).Load();

        settings.Should().Be(new AppSettings { PollingRate = PollingRate.HighResolution });
    }

    [Theory]
    [InlineData("None", Quantity.None)]
    [InlineData("Capacity", Quantity.Capacity)]
    [InlineData("Voltage, Current", Quantity.Voltage | Quantity.Current)]
    [InlineData("Voltage, Power", Quantity.All)]
    [InlineData("17", Quantity.All)]
    public void Load_Quantities_AcceptsOnlyKnownOnes(string quantities, object expected)
    {
        using var folder = new TemporaryFolder();
        folder.WriteSettings($$"""{ "quantities": "{{quantities}}" }""");

        var settings = new SettingsStore(folder.SettingsFile).Load();

        settings.SlotChart.Quantities.Should().Be((Quantity)expected);
    }

    [Fact]
    public void Change_FileNotWritable_AppliesChangeAndReportsFailure()
    {
        using var folder = new TemporaryFolder();
        Directory.CreateDirectory(folder.SettingsFile);
        var service = new SettingsService(new SettingsStore(folder.SettingsFile));

        service.Change(settings => settings with { Theme = AppTheme.Dark });

        service.Current.Theme.Should().Be(AppTheme.Dark);
        service.HasSaveFailed.Should().BeTrue();
    }

    [Fact]
    public void Change_NewFileNotWritable_KeepsOldFileUntilSavingWorksAgain()
    {
        using var folder = new TemporaryFolder();
        var service = new SettingsService(new SettingsStore(folder.SettingsFile));
        service.Change(settings => settings with { Theme = AppTheme.Dark });
        var saved = File.ReadAllText(folder.SettingsFile);

        // A folder with the name of the new file, which only replaces the old one when it is complete.
        var blocker = Directory.CreateDirectory(folder.SettingsFile + ".new");
        service.Change(settings => settings with { Language = AppLanguage.German });
        var hasFailed = service.HasSaveFailed;
        var afterFailure = File.ReadAllText(folder.SettingsFile);
        blocker.Delete();
        service.Change(settings => settings with { TimeRange = TimeRange.OneHour });

        hasFailed.Should().BeTrue();
        afterFailure.Should().Be(saved);
        service.HasSaveFailed.Should().BeFalse();
        new SettingsStore(folder.SettingsFile).Load().Should().Be(service.Current);
    }

    #endregion
}
