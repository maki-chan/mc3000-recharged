using Mc3000Recharged.App.Editing;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Localization;
using Mc3000Recharged.App.ViewModels;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Protocol;
using Mc3000Recharged.Core.Simulation;

namespace Mc3000Recharged.App.SlotTests;

/// <summary>Tests the lists of options. <see cref="SlotSettingsTests"/> also chooses options in the window and writes them.</summary>
public sealed class ChoiceFieldTests
{
    #region Fields

    private static readonly SlotSettings LiIon = SimulatedCharger.CreateSettings(BatteryType.LiIon);

    private readonly SettingsDraft _draft = new();
    private int _changeCount;

    #endregion

    #region Public Methods

    [Fact]
    public void SelectedOption_OtherOption_ChangesAllSlots()
    {
        var field = Create(SlotSetting.TrickleTime, LiIon, LiIon with { TrickleTime = TrickleTime.End });
        var before = field.SelectedOption;

        field.SelectedOption = Find(field, "During rests");

        before.Should().BeNull();
        field.SelectedOption.Should().Be(Find(field, "During rests"));
        _draft.Wanted.Select(slot => slot.Settings.TrickleTime).Should().Equal(TrickleTime.Rest, TrickleTime.Rest);
        _changeCount.Should().Be(1);
    }

    [Fact]
    public void SelectedOption_NullOrSameOption_ChangesNothing()
    {
        var field = Create(SlotSetting.TrickleTime, LiIon);

        field.SelectedOption = null;
        field.SelectedOption = field.Options.Single(option => option.Value == (int)LiIon.TrickleTime);

        _draft.ChangeCount.Should().Be(0);
        _changeCount.Should().Be(0);
    }

    [Fact]
    public void SelectedOption_ReadOnlyCharger_ChangesNothing()
    {
        var field = Create(SlotSetting.BatteryType, canEdit: false, LiIon);

        field.SelectedOption = Find(field, "NiMH");

        _draft.ChangeCount.Should().Be(0);
        _changeCount.Should().Be(0);
    }

    [Fact]
    public void Refresh_UnknownValue_IsOnlyAnOptionUntilAnotherOneIsChosen()
    {
        var field = Create(SlotSetting.TrickleTime, LiIon with { TrickleTime = (TrickleTime)7 });
        var selected = field.SelectedOption?.Text;
        var error = field.Error;

        field.SelectedOption = Find(field, "Off");
        field.Refresh();

        selected.Should().Be("Unknown (7)");
        error.Should().Be("Choose another value");
        field.Error.Should().BeNull();
        field.Options.Select(option => option.Text).Should().Equal("Off", "At the end", "During rests");
    }

    [Fact]
    public void Options_BatteryType_ContainOnlyTypesThatCanBeWritten()
    {
        var field = Create(SlotSetting.BatteryType, LiIon);

        field.Options.Should().OnlyContain(option => SettingsValidator.IsWritable((BatteryType)option.Value));
        field.Options.Select(option => option.Text).Should().Contain(["Li-ion", "NiMH", "Eneloop"]).And.NotContain(["NiZn", "RAM"]);
    }

    [Fact]
    public void Options_Mode_AreNamedAfterTheBatteryTypes()
    {
        var field = Create(SlotSetting.Mode, LiIon, SimulatedCharger.CreateSettings(BatteryType.NiMh));

        var texts = field.Options.Select(option => option.Text);

        texts.Should().Equal("Charge", "Refresh", "Storage / Break-in", "Discharge", "Cycle");
    }

    [Fact]
    public void Options_CycleMode_NameEveryStep()
    {
        var field = Create(SlotSetting.CycleMode, LiIon);

        var texts = field.Options.ToDictionary(option => (CycleMode)option.Value, option => option.Text);

        texts.Should().Equal(new Dictionary<CycleMode, string>
        {
            [CycleMode.ChargeDischarge] = "Charge → Discharge",
            [CycleMode.ChargeDischargeCharge] = "Charge → Discharge → Charge",
            [CycleMode.DischargeCharge] = "Discharge → Charge",
            [CycleMode.DischargeChargeDischarge] = "Discharge → Charge → Discharge",
        });
    }

    #endregion

    #region Private Methods

    private static SettingOption Find(ChoiceField field, string text) => field.Options.Single(option => option.Text == text);

    private ChoiceField Create(SlotSetting setting, params SlotSettings[] slots) => Create(setting, canEdit: true, slots);

    private ChoiceField Create(SlotSetting setting, bool canEdit, params SlotSettings[] slots)
    {
        _draft.Load(slots.Index().ToDictionary(slot => slot.Index, slot => slot.Item));
        var field = new ChoiceField(setting, _draft, new Localizer(AppLanguage.English), canEdit, () => _changeCount++);
        field.Refresh();

        return field;
    }

    #endregion
}
