using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Localization;
using Mc3000Recharged.App.Presets;
using Mc3000Recharged.App.Tests.Support;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.App.Tests;

public sealed class PresetServiceTests
{
    #region Fields

    private static readonly SlotSettings Settings = PresetDefaults.Create(TemperatureUnit.Celsius);

    #endregion

    #region Public Methods

    [Theory]
    [InlineData(TemperatureUnit.Celsius)]
    [InlineData(TemperatureUnit.Fahrenheit)]
    public void Create_EveryUnit_IsAllowedAndNeverForLithium(TemperatureUnit unit)
    {
        var settings = PresetDefaults.Create(unit);

        SettingsValidator.Validate(settings).Should().BeEmpty();
        settings.BatteryType.Should().Be(BatteryType.NiMh);
        settings.CutTemperature.Should().Be(unit == TemperatureUnit.Celsius ? 45 : 113);
    }

    [Fact]
    public void Matches_OtherUnit_ComparesTheRealTemperature()
    {
        var preset = new Preset("Test", 0, Settings with { CutTemperature = 45 });

        var isSame = preset.Matches(Settings with { CutTemperature = 113, TemperatureUnit = TemperatureUnit.Fahrenheit });
        var isSameNumber = preset.Matches(Settings with { CutTemperature = 45, TemperatureUnit = TemperatureUnit.Fahrenheit });
        var isUnknownUnit = preset.Matches(Settings with { TemperatureUnit = (TemperatureUnit)2 });

        isSame.Should().BeTrue();
        isSameNumber.Should().BeFalse();
        isUnknownUnit.Should().BeFalse();
    }

    [Fact]
    public void CheckName_NameOfAnotherPreset_IsRefusedInAnyCase()
    {
        using var folder = new TemporaryFolder();
        var service = new PresetService(new PresetStore(folder.PresetsFile));
        var preset = new Preset("Eneloop", 0, Settings);
        service.Add(preset);

        var problems = new[] { service.CheckName(" eneLOOP "), service.CheckName("eneLOOP", preset), service.CheckName("  "), service.CheckName("Other") };

        problems.Should().Equal(TextKey.PresetNameExists, null, TextKey.PresetNameMissing, null);
    }

    [Fact]
    public void CreateName_LongNameExists_StaysUniqueAndShortEnough()
    {
        using var folder = new TemporaryFolder();
        var service = new PresetService(new PresetStore(folder.PresetsFile));
        var name = new string('x', Preset.MaximumNameLength);
        service.Add(new Preset(name, 0, Settings));
        service.Add(new Preset(service.CreateName(name), 0, Settings));

        var third = service.CreateName(name);

        third.Should().EndWith(" (3)").And.HaveLength(Preset.MaximumNameLength);
        service.CheckName(third).Should().BeNull();
    }

    [Fact]
    public void Constructor_SameNameTwiceInFile_KeepsBoth()
    {
        using var folder = new TemporaryFolder();
        new PresetStore(folder.PresetsFile).TrySave([new Preset("Eneloop", 0, Settings), new Preset("ENELOOP", 0, Settings)]);

        var service = new PresetService(new PresetStore(folder.PresetsFile));

        service.Presets.Select(preset => preset.Name).Should().Equal("Eneloop", "ENELOOP (2)");
    }

    [Fact]
    public void Sort_NumbersAndCase_UsesNaturalOrder()
    {
        using var folder = new TemporaryFolder();
        var service = new PresetService(new PresetStore(folder.PresetsFile));

        foreach (var name in new[] { "Set 10", "zebra", "set 2", "Ähre", "Eneloop" })
        {
            service.Add(new Preset(name, 0, Settings));
        }

        var names = service.Sort(Localizer.GetCulture(AppLanguage.German)).Select(preset => preset.Name);

        names.Should().Equal("Ähre", "Eneloop", "set 2", "Set 10", "zebra");
    }

    [Fact]
    public void Change_FileNotWritable_TellsIt()
    {
        using var folder = new TemporaryFolder();
        var service = new PresetService(new PresetStore(folder.PresetsFile));
        Directory.CreateDirectory(folder.PresetsFile + ".new");

        service.Add(new Preset("Eneloop", 0, Settings));

        service.HasSaveFailed.Should().BeTrue();
        service.Presets.Should().ContainSingle();
    }

    #endregion
}
