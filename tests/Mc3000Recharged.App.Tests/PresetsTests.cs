using System.Text;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Mc3000Recharged.App.Controls;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Presets;
using Mc3000Recharged.App.Recordings;
using Mc3000Recharged.App.Settings;
using Mc3000Recharged.App.TestSupport;
using Mc3000Recharged.App.ViewModels;
using Mc3000Recharged.App.Views;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.App.Tests;

/// <summary>Tests the page with the presets, its dialogs, and how presets get from and to the slots.</summary>
public sealed class PresetsTests
{
    #region Fields

    private static readonly SlotSettings Settings = PresetDefaults.Create(TemperatureUnit.Celsius);

    #endregion

    #region Public Methods

    [Fact]
    public Task Filter_TextInAnyCase_ShowsOnlyMatchingPresetsAtOnce()
    {
        return RunWithoutChargerAsync((session, window) =>
        {
            Add(session, "Panasonic Eneloop AA", "eneloop AAA", "Li-ion 18650", "Set 10", "Set 2");
            var page = ShowPresets(session);
            var all = FindNames(window);
            page.SelectedItem = page.Items.Single(item => item.Title == "Li-ion 18650");

            // Typed like by a user, so every letter counts.
            Find<TextBox>(window, "FilterBox").Focus();
            var results = new List<string[]>();

            foreach (var letter in "ENEL")
            {
                window.KeyTextInput(letter.ToString());
                Dispatcher.UIThread.RunJobs();
                results.Add(FindNames(window));
            }

            var (selected, title) = (Find<ListBox>(window, "PresetList").SelectedItem, page.Selected?.Title);
            page.Filter = "";
            Dispatcher.UIThread.RunJobs();

            all.Should().Equal("eneloop AAA", "Li-ion 18650", "Panasonic Eneloop AA", "Set 2", "Set 10");
            results[0].Should().Equal("eneloop AAA", "Panasonic Eneloop AA", "Set 2", "Set 10");
            results[^1].Should().Equal("eneloop AAA", "Panasonic Eneloop AA");

            // The preset stays open, and it is selected again as soon as it is back in the list.
            (selected, title).Should().Be((null, "Li-ion 18650"));
            Find<ListBox>(window, "PresetList").SelectedItem.Should().BeSameAs(page.Selected);
            FindNames(window).Should().Equal(all);
        });
    }

    [Fact]
    public Task Filter_NothingFound_SaysSo()
    {
        return RunWithoutChargerAsync((session, window) =>
        {
            Add(session, "Eneloop");
            var page = ShowPresets(session);

            page.Filter = " xyz ";
            Dispatcher.UIThread.RunJobs();

            FindTexts(window).Should().Contain("No preset contains “xyz”.");
        });
    }

    [Fact]
    public Task New_NameAndValuesEntered_IsOnlySavedWithTheButton()
    {
        return RunWithoutChargerAsync((session, window) =>
        {
            var page = ShowPresets(session);
            var empty = FindTexts(window);

            Click(window, Find<Button>(window, "NewPresetButton"));
            var isNameFocused = Find<TextBox>(window, "NameBox").IsFocused;
            Find<TextBox>(window, "NameBox").Text = " Eneloop AA ";
            Find<TextBox>(window, "CapacityBox").Text = "2000";
            FindField<NumberField>(page, "Charge current").Text = "0.8";
            Dispatcher.UIThread.RunJobs();
            var countBefore = session.Presets.Presets.Count;
            var canUse = page.CanUse;
            Click(window, Find<Button>(window, "SaveButton"));

            empty.Should().Contain("No presets yet");
            isNameFocused.Should().BeTrue();
            (countBefore, canUse).Should().Be((0, false));
            session.Presets.Presets.Should().Equal(new Preset("Eneloop AA", 2000, Settings with { ChargeCurrentMa = 800 }));
            (page.CanUse, page.CanSave, page.Items.Count).Should().Be((true, false, 1));
            FindTexts(window).Should().Contain(["Eneloop AA", "NiMH, Charge 0.80 A", "2,000 mAh"]);
        });
    }

    [Fact]
    public Task Selection_OtherPresetWithChanges_KeepsThem()
    {
        return RunWithoutChargerAsync((session, window) =>
        {
            Add(session, "A", "B");
            var page = ShowPresets(session);
            page.SelectedItem = page.Items[0];
            FindField<NumberField>(page, "Charge current").Text = "0.7";

            page.SelectedItem = page.Items[1];
            page.SelectedItem = page.Items[0];
            Dispatcher.UIThread.RunJobs();
            var text = FindField<NumberField>(page, "Charge current").Text;
            var saved = session.Presets.Presets[0].Settings.ChargeCurrentMa;
            Click(window, Find<Button>(window, "DiscardPresetButton"));

            (text, saved).Should().Be(("0.7", 500));
            FindField<NumberField>(page, "Charge current").Text.Should().Be("0.50");
            page.Selected?.HasChanges.Should().BeFalse();
        });
    }

    [Fact]
    public Task Save_ValuesNotAllowed_IsNotPossible()
    {
        return RunWithoutChargerAsync((session, _) =>
        {
            Add(session, "A", "B");
            var page = ShowPresets(session);
            page.SelectedItem = page.Items[0];
            var editor = page.Selected ?? throw new InvalidOperationException("Nothing is selected.");
            var results = new List<bool>();

            foreach (var (label, text) in new[] { ("Cut-off temperature", "71"), ("Charge current", "2.01"), ("Charge current", "") })
            {
                FindField<NumberField>(page, label).Text = text;
                results.Add(page.CanSave);
                editor.Discard();
            }

            editor.Name = "b";
            results.Add(page.CanSave);
            editor.Discard();
            editor.Capacity = "10001";
            results.Add(page.CanSave);
            page.SaveCommand.Execute(null);

            results.Should().AllBeEquivalentTo(false);
            session.Presets.Presets.Should().Equal(new Preset("A", 0, Settings), new Preset("B", 0, Settings));
        });
    }

    [Fact]
    public Task Rename_SelectedPreset_MovesInTheListAndStaysSelected()
    {
        return RunWithoutChargerAsync((session, window) =>
        {
            Add(session, "A", "B", "C");
            var page = ShowPresets(session);
            page.SelectedItem = page.Items[0];
            var editor = page.Selected;
            Dispatcher.UIThread.RunJobs();

            Find<TextBox>(window, "NameBox").Text = "Z";
            Click(window, Find<Button>(window, "SaveButton"));

            FindNames(window).Should().Equal("B", "C", "Z");
            page.Selected.Should().BeSameAs(editor);
            Find<ListBox>(window, "PresetList").SelectedItem.Should().BeSameAs(editor);
        });
    }

    [Fact]
    public Task Duplicate_SavedPreset_CreatesNewOneWithOtherName()
    {
        return RunWithoutChargerAsync((session, window) =>
        {
            session.Presets.Add(new Preset("Eneloop", 2000, Settings with { ChargeCurrentMa = 700 }));
            var page = ShowPresets(session);
            page.SelectedItem = page.Items[0];
            Dispatcher.UIThread.RunJobs();

            Click(window, Find<Button>(window, "DuplicateButton"));
            var count = session.Presets.Presets.Count;
            Click(window, Find<Button>(window, "SaveButton"));

            count.Should().Be(1);
            session.Presets.Presets.Should().HaveCount(2);
            session.Presets.Presets[1].Should().Be(session.Presets.Presets[0] with { Name = "Eneloop (2)" });
        });
    }

    [Fact]
    public Task Delete_Clicked_AsksFirst()
    {
        return RunWithoutChargerAsync((session, window) =>
        {
            Add(session, "A", "B");
            var page = ShowPresets(session);
            page.SelectedItem = page.Items[0];
            Dispatcher.UIThread.RunJobs();

            Click(window, Find<Button>(window, "DeleteButton"));
            var (texts, count) = (FindTexts(window), session.Presets.Presets.Count);
            Click(window, Find<Button>(window, "ConfirmDeleteButton"));

            texts.Should().Contain("Delete “A”?");
            count.Should().Be(2);
            session.Presets.Presets.Select(preset => preset.Name).Should().Equal("B");
            page.Selected?.Title.Should().Be("B");
            page.IsDeleteWarningVisible.Should().BeFalse();
        });
    }

    [Fact]
    public Task List_MouseOverItem_OffersToDuplicateAndDelete()
    {
        return RunWithoutChargerAsync((session, window) =>
        {
            Add(session, "A", "B", "C");
            var page = ShowPresets(session);
            page.SelectedItem = page.Items[0];
            Dispatcher.UIThread.RunJobs();
            var countBefore = FindItemButtons(window).Length;

            Hover(window, "B");
            var names = FindItemButtons(window).Select(AutomationProperties.GetName).ToArray();
            Click(window, FindItemButtons(window)[1]);
            var (question, count, isAsked) = (page.DeleteQuestion, session.Presets.Presets.Count, page.IsDeleteWarningVisible);
            page.CancelDeleteCommand.Execute(null);
            Hover(window, "C");
            Click(window, FindItemButtons(window)[0]);

            countBefore.Should().Be(0);
            names.Should().Equal("Duplicate", "Delete");
            (question, count, isAsked).Should().Be(("Delete “B”?", 3, true));
            page.Selected?.Name.Should().Be("C (2)");
            page.Selected?.Original.Should().BeNull();

            // Nothing was saved yet, so there is nothing to duplicate or to delete.
            Hover(window, "New preset");
            FindItemButtons(window).Should().BeEmpty();
        });
    }

    [Fact]
    public Task List_KeysPressed_DuplicateAndAskBeforeDeleting()
    {
        return RunWithoutChargerAsync((session, window) =>
        {
            Add(session, "A", "B");
            var page = ShowPresets(session);
            Click(window, FindItem(window, "B"));

            window.KeyPressQwerty(PhysicalKey.Delete, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            var (count, isAsked, isCancelFocused) =
                (session.Presets.Presets.Count, page.IsDeleteWarningVisible, Find<Button>(window, "CancelDeleteButton").IsFocused);
            window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            window.KeyReleaseQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            var (isStillAsked, isItemFocused) = (page.IsDeleteWarningVisible, FindItem(window, "B").IsFocused);
            window.KeyPressQwerty(PhysicalKey.D, RawInputModifiers.Control);
            Dispatcher.UIThread.RunJobs();

            (count, isAsked, isCancelFocused).Should().Be((2, true, true));
            (isStillAsked, isItemFocused).Should().Be((false, true));
            session.Presets.Presets.Should().HaveCount(2);
            page.Selected?.Name.Should().Be("B (2)");
        });
    }

    /// <summary>Icons are easily forgotten, and a button with only an icon needs a name for screen readers.</summary>
    [Fact]
    public Task Buttons_PageAndDialogs_HaveIconsAndNames()
    {
        return RunAsync(new TestConnector(), TemperatureUnit.Celsius, async (session, window) =>
        {
            Add(session, "A");
            await SelectAsync(session, 0);
            var buttons = new List<Button>(FindButtons(window.GetVisualDescendants().OfType<SlotSettingsView>().Single()));
            var page = ShowPresets(session);
            page.SelectedItem = page.Items[0];
            page.RequestDeleteCommand.Execute(null);
            FindField<NumberField>(page, "Charge current").Text = "0.7";
            Hover(window, "A");
            buttons.AddRange(FindButtons(window.GetVisualDescendants().OfType<PresetsView>().Single()));
            page.DiscardCommand.Execute(null);
            page.UseCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            buttons.AddRange(FindButtons(window.GetVisualDescendants().OfType<PresetSlotsDialog>().Single()));
            page.SlotsDialog.CloseCommand.Execute(null);
            Click(window, Find<Button>(window, "ExportButton"));
            var menu = FindButtons((Visual)(Find<Button>(window, "ExportButton").Flyout as Flyout)!.Content!);
            buttons.AddRange(menu);

            // A closed menu has no texts any more.
            var menuNames = menu.Select(button => ControlAutomationPeer.CreatePeerForElement(button).GetName()).ToArray();
            Find<Button>(window, "ExportButton").Flyout!.Hide();
            var file = Encoding.UTF8.GetBytes(PresetFormat.Write([new Preset("B", 0, Settings)]));
            await page.ImportAsync("b.json", () => Task.FromResult<Stream>(new MemoryStream(file)));
            Dispatcher.UIThread.RunJobs();
            buttons.AddRange(FindButtons(window.GetVisualDescendants().OfType<PresetImportDialog>().Single()));
            page.ImportDialog.CloseCommand.Execute(null);
            session.MainViewModel.Monitor.SlotSettings.SaveAsPresetCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            buttons.AddRange(FindButtons(window.GetVisualDescendants().OfType<SavePresetDialog>().Single()));

            session.MainViewModel.SavePreset.CloseCommand.Execute(null);
            session.MainViewModel.OpenSettingsCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            Click(window, Find<RadioButton>(window, "AdvancedCategory"));
            Click(window, Find<Button>(window, "RequestResetButton"));
            Dispatcher.UIThread.RunJobs();
            buttons.AddRange(FindButtons(window.GetVisualDescendants().OfType<SettingsDialog>().Single()).Where(button => button is not ToggleButton));

            buttons.Should().HaveCountGreaterThan(20).And.Contain(button => button.Name == "ResetButton")
                .And.Contain(button => button.Name == "ExportAllButton").And.Contain(button => button.Name == "ConfirmImportButton");
            menuNames.Should().Equal("Selected preset…", "All presets…");
            buttons.Except(menu).Where(button => string.IsNullOrEmpty(ControlAutomationPeer.CreatePeerForElement(button).GetName()))
                .Select(button => button.Name ?? "?").Should().BeEmpty();
            buttons.Where(button => !button.GetVisualDescendants().OfType<Icon>().Any()).Select(button => button.Content as string)
                .Should().BeSubsetOf(["Cancel", "Close", "Done"]);
        });
    }

    [Theory]
    [InlineData("{ \"version\": 2, \"presets\": [] }", "A newer version of the app saved your presets.*")]
    [InlineData("no json", "Some presets could not be read.*")]
    public Task Page_FileNotUsable_SaysWhy(string content, string expected)
    {
        return TestApp.RunAsync(() =>
        {
            using var folder = new TemporaryFolder();
            folder.WritePresets(content);
            var session = new AppSession(new SettingsStore(folder.SettingsFile), new PresetStore(folder.PresetsFile), new RecordingStore(folder.RecordingsFile), new TestConnector());
            ((RechargedApp?)Application.Current)?.Attach(session);
            var window = new MainWindow { DataContext = session.MainViewModel };
            window.Show();

            ShowPresets(session);

            FindTexts(window).Should().ContainMatch(expected);
            window.Close();

            return Task.CompletedTask;
        });
    }

    /// <summary>German has the longest texts.</summary>
    [Fact]
    public Task Buttons_SidebarInGerman_ShowTheWholeText()
    {
        return RunAsync(new TestConnector(), TemperatureUnit.Celsius, async (session, window) =>
        {
            session.Settings.Change(settings => settings with { Language = AppLanguage.German });
            await SelectAsync(session, 0, 1, 2, 3);
            Dispatcher.UIThread.RunJobs();
            var button = Find<Button>(window, "WriteButton");
            var content = (button.Content as StackPanel) ?? throw new InvalidOperationException("The button has no icon.");
            var width = content.Children.Sum(child => child.DesiredSize.Width) + content.Spacing;

            FindTexts(button).Should().Equal("In 4 Slots schreiben");
            width.Should().BeLessThanOrEqualTo(button.Bounds.Width - button.Padding.Left - button.Padding.Right);
        });
    }

    [Fact]
    public Task Language_Changed_TranslatesPageAndNumbers()
    {
        return RunWithoutChargerAsync((session, window) =>
        {
            session.Presets.Add(new Preset("Eneloop", 2000, Settings));
            var page = ShowPresets(session);
            page.SelectedItem = page.Items[0];

            session.Settings.Change(settings => settings with { Language = AppLanguage.German });
            Dispatcher.UIThread.RunJobs();

            FindTexts(window).Should().Contain(["NiMH, Laden 0,50 A", "2.000 mAh", "Nennkapazität", "0,05 bis 2,00 A"]);
            FindField<NumberField>(page, "Ladestrom").Text.Should().Be("0,50");
            page.Selected?.HasChanges.Should().BeFalse();
        });
    }

    /// <summary>The buttons once kept their old width if the warning appeared at the same time.</summary>
    [Fact]
    public Task Buttons_WarningAndTextsChangeTogether_AreWideEnough()
    {
        return RunWithoutChargerAsync((session, window) =>
        {
            Add(session, "A");
            var page = ShowPresets(session);
            page.SelectedItem = page.Items[0];
            Dispatcher.UIThread.RunJobs();
            var buttons = new[] { Find<Button>(window, "UseButton"), Find<Button>(window, "SaveButton") };

            page.RequestDeleteCommand.Execute(null);
            session.Settings.Change(settings => settings with { Language = AppLanguage.German });
            Dispatcher.UIThread.RunJobs();
            var widths = buttons.Select(button => (button.Bounds.Width, button.DesiredSize.Width)).ToArray();
            FindField<NumberField>(page, "Ladestrom").Text = "0,7";
            Dispatcher.UIThread.RunJobs();
            var discard = Find<Button>(window, "DiscardPresetButton");

            widths.Should().OnlyContain(width => width.Item1 >= width.Item2);
            discard.Bounds.Width.Should().BeGreaterThanOrEqualTo(discard.DesiredSize.Width);
        });
    }

    /// <summary>45 °C must never arrive as 45 °F, because the charger ignores such a low limit.</summary>
    [Fact]
    public Task Dialog_ChargerSetToFahrenheit_WritesTheSameTemperature()
    {
        return RunAsync(new TestConnector(), TemperatureUnit.Fahrenheit, async (session, window) =>
        {
            await StopAsync(session);
            session.Presets.Add(new Preset("Eneloop", 0, Settings));
            var page = ShowPresets(session);
            page.SelectedItem = page.Items[0];
            var shown = FindField<NumberField>(page, "Cut-off temperature");
            await TestApp.WaitUntilAsync(() => shown.Unit == "°F");
            var (text, hasChanges) = (shown.Text, page.Selected?.HasChanges);

            Click(window, Find<Button>(window, "UseButton"));
            page.SlotsDialog.Slots[1].IsSelected = true;
            Click(window, Find<Button>(window, "WritePresetButton"));
            await TestApp.WaitUntilAsync(() => page.SlotsDialog.FooterKind != FooterKind.Information);
            var written = await session.Monitor.ReadSettingsAsync(1);

            (text, hasChanges).Should().Be(("113", false));
            page.SlotsDialog.FooterKind.Should().Be(FooterKind.Success);
            written.Should().Be(Settings with { CutTemperature = 113, TemperatureUnit = TemperatureUnit.Fahrenheit });
            session.Presets.Presets[0].Settings.Should().Be(Settings);
        });
    }

    [Fact]
    public Task Sidebar_ChargerSetToFahrenheit_FillsInTheSameTemperatureAndWritesNothing()
    {
        var connector = new TestConnector();

        return RunAsync(connector, TemperatureUnit.Fahrenheit, async (session, window) =>
        {
            await StopAsync(session);
            Add(session, "Eneloop");
            await SelectAsync(session, 0, 1);
            var sidebar = session.MainViewModel.Monitor.SlotSettings;
            connector.Commands.Clear();

            Find<ComboBox>(window, "PresetBox").SelectedItem = session.Presets.Presets[0];
            Dispatcher.UIThread.RunJobs();
            var text = sidebar.ProtectionFields.OfType<NumberField>().First().Text;
            var commands = connector.Commands.ToArray();
            var canWrite = sidebar.CanWrite;
            sidebar.WriteCommand.Execute(null);
            await TestApp.WaitUntilAsync(() => sidebar.FooterKind == FooterKind.Success);
            var written = await session.Monitor.ReadSettingsAsync(1);

            text.Should().Be("113");
            canWrite.Should().BeTrue();
            commands.Should().NotContain(ChargerCommand.WriteSettings);
            written.Should().Be(Settings with { CutTemperature = 113, TemperatureUnit = TemperatureUnit.Fahrenheit });
            sidebar.SelectedPreset?.Name.Should().Be("Eneloop");
        });
    }

    [Fact]
    public Task Save_FahrenheitShownAndOtherValueChanged_KeepsTheOldTemperature()
    {
        return RunAsync(new TestConnector(), TemperatureUnit.Fahrenheit, async (session, _) =>
        {
            session.Presets.Add(new Preset("Eneloop", 0, Settings with { CutTemperature = 46 }));
            var page = ShowPresets(session);
            page.SelectedItem = page.Items[0];
            await TestApp.WaitUntilAsync(() => FindField<NumberField>(page, "Cut-off temperature").Text == "114");

            FindField<NumberField>(page, "Charge current").Text = "0.6";
            page.SaveCommand.Execute(null);
            var first = session.Presets.Presets[0].Settings;
            FindField<NumberField>(page, "Cut-off temperature").Text = "120";
            page.SaveCommand.Execute(null);
            var second = session.Presets.Presets[0].Settings;

            first.Should().Be(Settings with { CutTemperature = 46, ChargeCurrentMa = 600 });
            second.Should().Be(first with { CutTemperature = 120, TemperatureUnit = TemperatureUnit.Fahrenheit });
        });
    }

    [Fact]
    public Task Dialog_SlotIsRunning_CannotBeSelectedOrWritten()
    {
        var connector = new TestConnector();

        return RunAsync(connector, TemperatureUnit.Celsius, async (session, window) =>
        {
            Add(session, "Eneloop");
            var page = ShowPresets(session);
            page.SelectedItem = page.Items[0];
            Dispatcher.UIThread.RunJobs();
            var running = session.MainViewModel.Monitor.Slots.Index().Where(slot => slot.Item.IsRunning).Select(slot => slot.Index).ToArray();
            connector.Commands.Clear();

            Click(window, Find<Button>(window, "UseButton"));

            foreach (var slot in running)
            {
                page.SlotsDialog.Slots[slot].IsSelected = true;
            }

            page.SlotsDialog.WriteCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            var boxes = window.GetVisualDescendants().OfType<PresetSlotsDialog>().Single().GetVisualDescendants().OfType<CheckBox>().ToArray();

            running.Should().NotBeEmpty();
            running.Should().OnlyContain(slot => !boxes[slot].IsEffectivelyEnabled && boxes[slot].IsChecked == false);
            page.SlotsDialog.CanWrite.Should().BeFalse();
            connector.Commands.Should().NotContain(ChargerCommand.WriteSettings);
            await Task.CompletedTask;
        });
    }

    /// <summary>The slot was selected before it was started, for example with the buttons of the charger.</summary>
    [Fact]
    public Task Dialog_SlotStartedAfterSelection_IsNotSelectedAnyMore()
    {
        return RunAsync(new TestConnector(), TemperatureUnit.Celsius, async (session, _) =>
        {
            await StopAsync(session);
            Add(session, "Eneloop");
            var dialog = session.MainViewModel.Presets.SlotsDialog;
            dialog.Open(session.Presets.Presets[0], []);
            var slots = session.MainViewModel.Monitor.Slots;

            foreach (var slot in dialog.Slots)
            {
                slot.IsSelected = true;
            }

            var count = dialog.Slots.Count(slot => slot.IsSelected);
            await session.Monitor.StartAllAsync(await ReadAllAsync(session));
            await TestApp.WaitUntilAsync(() => slots.Any(slot => slot.IsRunning));
            var selected = slots.Index().Where(slot => slot.Item.IsRunning && dialog.Slots[slot.Index].IsSelected);

            count.Should().Be(4);
            selected.Should().BeEmpty();
        });
    }

    [Fact]
    public Task Dialog_ChargerIsReadOnly_OffersNothingToWrite()
    {
        var connector = new TestConnector { IsSimulated = false };

        return RunAsync(connector, TemperatureUnit.Celsius, async (session, window) =>
        {
            Add(session, "Eneloop");
            var page = ShowPresets(session);
            page.SelectedItem = page.Items[0];
            Dispatcher.UIThread.RunJobs();

            Click(window, Find<Button>(window, "UseButton"));
            page.SlotsDialog.Slots[3].IsSelected = true;
            page.SlotsDialog.WriteCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();

            FindTexts(window).Should().Contain("Read-only for now");
            page.SlotsDialog.Slots.Should().OnlyContain(slot => !slot.CanSelect && !slot.IsSelected);
            page.SlotsDialog.CanWrite.Should().BeFalse();
            connector.Commands.Should().NotContain(ChargerCommand.WriteSettings);
            await Task.CompletedTask;
        });
    }

    [Fact]
    public Task Card_SettingsChange_ShowsNameOnlyWhileTheyAreTheSame()
    {
        return RunAsync(new TestConnector(), TemperatureUnit.Celsius, async (session, window) =>
        {
            await StopAsync(session);
            var monitor = session.MainViewModel.Monitor;
            monitor.PresetTracker.CheckInterval = TimeSpan.Zero;
            var settings = await session.Monitor.ReadSettingsAsync(0);
            session.Presets.Add(new Preset("Work", 0, settings));
            await TestApp.WaitUntilAsync(() => monitor.Slots[0].PresetName == "Work");
            var texts = FindTexts(window.GetVisualDescendants().OfType<SlotCard>().First());

            // Behind the back of the app, like at the charger. The live data do not contain the current.
            await session.Monitor.WriteSettingsAsync(0, settings, settings with { ChargeCurrentMa = settings.ChargeCurrentMa + 10 });
            await TestApp.WaitUntilAsync(() => monitor.Slots[0].PresetName is null);
            session.Presets.Replace(session.Presets.Presets[0], new Preset("New", 0, settings with { ChargeCurrentMa = settings.ChargeCurrentMa + 10 }));
            var renamed = monitor.Slots[0].PresetName;
            session.Presets.Remove(session.Presets.Presets[0]);

            texts.Should().Contain("Work");
            renamed.Should().Be("New");
            monitor.Slots[0].PresetName.Should().BeNull();
        });
    }

    [Fact]
    public Task Tracker_NoPresets_DoesNotReadAnything()
    {
        var connector = new TestConnector();

        return RunAsync(connector, TemperatureUnit.Celsius, async (session, _) =>
        {
            session.MainViewModel.Monitor.PresetTracker.CheckInterval = TimeSpan.Zero;
            connector.Commands.Clear();
            await WaitForReadingsAsync(session, 8);
            var without = connector.Commands.ToArray();
            Add(session, "Eneloop");
            await WaitForReadingsAsync(session, 8);

            without.Should().NotContain(ChargerCommand.ReadSettings);
            connector.Commands.Should().Contain(ChargerCommand.ReadSettings).And.NotContain(ChargerCommand.WriteSettings);
        });
    }

    [Fact]
    public Task SaveAsPreset_NameEntered_SavesTheShownValues()
    {
        return RunAsync(new TestConnector(), TemperatureUnit.Celsius, async (session, window) =>
        {
            var sidebar = session.MainViewModel.Monitor.SlotSettings;
            Add(session, "Taken");
            await SelectAsync(session, 0, 1, 2, 3);
            var (canSaveMixed, reason) = (sidebar.CanSaveAsPreset, sidebar.SavePresetExplanation);
            await SelectAsync(session, 0);
            var settings = await session.Monitor.ReadSettingsAsync(0);
            sidebar.ProtectionFields.OfType<NumberField>().First().Text = "50";
            Dispatcher.UIThread.RunJobs();

            Click(window, Find<Button>(window, "SaveAsPresetButton"));
            var box = window.GetVisualDescendants().OfType<SavePresetDialog>().Single().GetVisualDescendants().OfType<TextBox>().Single();
            var isFocused = box.IsFocused;
            var dialog = session.MainViewModel.SavePreset;
            box.Text = "TAKEN";
            Dispatcher.UIThread.RunJobs();
            var (canSaveTaken, error) = (dialog.CanSave, dialog.Error);
            box.Text = "Mine";
            Dispatcher.UIThread.RunJobs();
            Click(window, Find<Button>(window, "SavePresetButton"));

            canSaveMixed.Should().BeFalse();
            reason.Should().Be("The selected slots have different settings.");
            isFocused.Should().BeTrue();
            (canSaveTaken, error).Should().Be((false, "There is already a preset with this name"));
            dialog.IsOpen.Should().BeFalse();
            session.Presets.Presets[1].Should().Be(new Preset("Mine", 0, settings with { CutTemperature = 50 }));
            sidebar.SelectedPreset?.Name.Should().Be("Mine");
            Find<ComboBox>(window, "PresetBox").SelectedItem.Should().Be(session.Presets.Presets[1]);
        });
    }

    #endregion

    #region Private Methods

    private static Task RunWithoutChargerAsync(Action<AppSession, MainWindow> test)
    {
        return RunAsync(new TestConnector { IsPluggedIn = false }, null, (session, window) =>
        {
            test(session, window);

            return Task.CompletedTask;
        });
    }

    /// <summary>Without animations, so that every click hits its target at once.</summary>
    /// <param name="connector">Connects to the charger.</param>
    /// <param name="unit">The unit that the charger is set to. Null if there is no charger.</param>
    /// <param name="test">The test, which begins after all slots have answered.</param>
    private static Task RunAsync(TestConnector connector, TemperatureUnit? unit, Func<AppSession, MainWindow, Task> test)
    {
        return TestApp.RunAsync(async () =>
        {
            using var folder = new TemporaryFolder();
            using var stop = new CancellationTokenSource();

            if (unit is { } known)
            {
                connector.Charger.TemperatureUnit = known;
            }

            var session = new AppSession(new SettingsStore(folder.SettingsFile), new PresetStore(folder.PresetsFile), new RecordingStore(folder.RecordingsFile), connector);
            session.Settings.Change(settings => settings with { PollingRate = PollingRate.HighestResolution });
            ((RechargedApp?)Application.Current)?.Attach(session);
            var window = new MainWindow { DataContext = session.MainViewModel };
            window.Show();
            var monitoring = session.Monitor.RunAsync(stop.Token);

            try
            {
                if (unit is not null)
                {
                    var monitor = session.MainViewModel.Monitor;
                    await TestApp.WaitUntilAsync(() => monitor.Slots.All(slot => slot.Program?.Unit == unit) && !monitor.ProgramControl.IsWaiting);
                }

                await test(session, window);
            }
            finally
            {
                await stop.CancelAsync();
                await monitoring;
                window.Close();
            }
        }, isMotionReduced: true);
    }

    private static void Add(AppSession session, params string[] names)
    {
        foreach (var name in names)
        {
            session.Presets.Add(new Preset(name, 0, Settings));
        }
    }

    private static PresetsViewModel ShowPresets(AppSession session)
    {
        session.MainViewModel.Pages[2].IsSelected = true;
        Dispatcher.UIThread.RunJobs();

        return session.MainViewModel.Presets;
    }

    private static Task StopAsync(AppSession session)
    {
        var control = session.MainViewModel.Monitor.ProgramControl;
        control.StopAllCommand.Execute(null);

        return TestApp.WaitUntilAsync(() => control is { IsRunning: false, IsWaiting: false });
    }

    private static Task SelectAsync(AppSession session, params int[] slots)
    {
        var monitor = session.MainViewModel.Monitor;
        monitor.Select([.. slots.Select(slot => monitor.Slots[slot])]);

        return TestApp.WaitUntilAsync(() => monitor.SlotSettings.IsReady);
    }

    private static Task WaitForReadingsAsync(AppSession session, int count)
    {
        var readingCount = 0;
        session.Monitor.ReadingReceived += (_, _) => readingCount++;

        return TestApp.WaitUntilAsync(() => readingCount >= count);
    }

    private static async Task<Dictionary<int, SlotSettings>> ReadAllAsync(AppSession session)
    {
        var settings = new Dictionary<int, SlotSettings>();

        foreach (var slot in Enumerable.Range(0, session.MainViewModel.Monitor.Slots.Count))
        {
            settings.Add(slot, await session.Monitor.ReadSettingsAsync(slot));
        }

        return settings;
    }

    private static T FindField<T>(PresetsViewModel page, string label)
        where T : SettingField
    {
        return (page.Selected?.Fields ?? []).OfType<T>().Single(field => field.Label == label);
    }

    private static T Find<T>(MainWindow window, string name)
        where T : Control
    {
        return window.GetVisualDescendants().OfType<T>().Single(control => control.Name == name && control.IsEffectivelyVisible);
    }

    private static ListBoxItem FindItem(MainWindow window, string title)
    {
        return Find<ListBox>(window, "PresetList").GetVisualDescendants().OfType<ListBoxItem>()
            .Single(item => item.DataContext is PresetEditor editor && editor.Title == title);
    }

    /// <summary>Returns the visible buttons in the list, from left to right.</summary>
    private static Button[] FindItemButtons(MainWindow window) => FindButtons(Find<ListBox>(window, "PresetList"));

    /// <summary>Returns the buttons that the app has added, but not those inside of scroll bars and lists.</summary>
    private static Button[] FindButtons(Visual visual)
    {
        return [.. visual.GetVisualDescendants().OfType<Button>().Where(button => button is not CheckBox && button.IsEffectivelyVisible && button.TemplatedParent is null)];
    }

    private static void Hover(MainWindow window, string title)
    {
        var item = FindItem(window, title);
        window.MouseMove(item.TranslatePoint(new Point(20, item.Bounds.Height / 2), window) ?? default);
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>Returns the names in the list, from top to bottom.</summary>
    private static string[] FindNames(MainWindow window)
    {
        return
        [
            .. Find<ListBox>(window, "PresetList").GetVisualDescendants().OfType<ListBoxItem>()
                .Where(item => item.IsEffectivelyVisible)
                .OrderBy(item => item.Bounds.Top)
                .Select(item => item.DataContext)
                .OfType<PresetEditor>()
                .Select(editor => editor.Title),
        ];
    }

    private static string?[] FindTexts(Visual visual)
    {
        return [.. visual.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible).Select(text => text.Text)];
    }

    private static void Click(MainWindow window, Control control)
    {
        Dispatcher.UIThread.RunJobs();
        var center = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window) ?? default;
        window.MouseDown(center, MouseButton.Left);
        window.MouseUp(center, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    #endregion
}
