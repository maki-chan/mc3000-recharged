using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Settings;
using Mc3000Recharged.App.Tests.Support;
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
    public void Load_UnknownValues_OnlyResetsThese()
    {
        using var folder = new TemporaryFolder();
        folder.WriteSettings("""{ "language": "Klingon", "theme": "17", "pollingRate": "HighResolution", "new": true }""");

        var settings = new SettingsStore(folder.SettingsFile).Load();

        settings.Should().Be(new AppSettings { PollingRate = PollingRate.HighResolution });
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

    #endregion
}
