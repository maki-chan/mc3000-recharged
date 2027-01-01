using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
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

/// <summary>Tests how presets get into files and back, with the page, its dialog and real files.</summary>
public sealed class PresetImportTests
{
    #region Fields

    private static readonly SlotSettings Settings = PresetDefaults.Create(TemperatureUnit.Celsius);
    private static readonly SlotSettings OtherSettings = Settings with { ChargeCurrentMa = 700, CutTemperature = 113, TemperatureUnit = TemperatureUnit.Fahrenheit };

    #endregion

    #region Public Methods

    [Fact]
    public Task Export_AllPresets_CanBeImportedWithoutAnyChange()
    {
        return RunAsync(async (session, window, folder) =>
        {
            Preset[] presets = [new("Größe „C“", 3000, OtherSettings), new("Eneloop", 0, Settings)];
            session.Presets.Import([.. presets.Select(preset => (preset, (Preset?)null))]);

            // An old and longer file must be replaced completely.
            await File.WriteAllTextAsync(folder.ExchangeFile, new string('x', 10_000));

            var page = await ExportAsync(window, session, folder.ExchangeFile, "ExportAllButton");
            var (result, hasFailed) = (page.TransferText, page.HasTransferFailed);
            session.Presets.Remove(presets[0]);
            session.Presets.Remove(presets[1]);
            await ImportAsync(window, session, folder.ExchangeFile);
            var count = page.ImportDialog.Items.Count;
            Click(window, Find<Button>(window, "ConfirmImportButton"));

            (result, hasFailed).Should().Be(("2 presets exported to “exchange.json”.", false));
            TestApp.Storage.SaveOptions?.SuggestedFileName.Should().Be("MC3000 presets.json");
            TestApp.Storage.SaveOptions?.ShowOverwritePrompt.Should().BeTrue();
            count.Should().Be(2);
            session.Presets.Presets.Should().BeEquivalentTo(presets);
            new PresetStore(folder.PresetsFile).Load().Should().BeEquivalentTo(presets);
            page.TransferText.Should().Be("2 presets imported.");
            page.ImportDialog.IsOpen.Should().BeFalse();
        });
    }

    [Fact]
    public Task Export_SelectedPreset_WritesOnlyTheSavedOne()
    {
        return RunAsync(async (session, window, folder) =>
        {
            session.Presets.Add(new Preset("AA/AAA: \"1\"", 0, Settings));
            session.Presets.Add(new Preset("Other", 0, Settings));
            var page = ShowPresets(session);
            var (canExportNothing, reason) = (page.CanExportSelected, page.ExportSelectedText);
            page.SelectedItem = page.Items[0];
            page.Selected!.Capacity = "1500";
            Dispatcher.UIThread.RunJobs();
            var (canExportChanged, changedReason, all) = (page.CanExportSelected, page.ExportSelectedText, page.ExportAllText);
            page.DiscardCommand.Execute(null);

            await ExportAsync(window, session, folder.ExchangeFile, "ExportSelectedButton");

            (canExportNothing, reason).Should().Be((false, "No preset selected"));
            (canExportChanged, changedReason).Should().Be((false, "Save the preset first."));
            all.Should().Be("2 presets. Unsaved changes are not included.");
            TestApp.Storage.SaveOptions?.SuggestedFileName.Should().Be("MC3000 AA-AAA- -1-.json");
            await using var stream = File.OpenRead(folder.ExchangeFile);
            PresetFormat.Read(stream).Presets.Should().Equal(session.Presets.Presets[0]);
            page.TransferText.Should().Be("1 preset exported to “exchange.json”.");
        });
    }

    /// <summary>Otherwise, exporting one preset could delete all others.</summary>
    [Fact]
    public Task Export_FileOfTheAppChosen_IsRefused()
    {
        return RunAsync(async (session, window, folder) =>
        {
            session.Presets.Add(new Preset("A", 0, Settings));
            session.Presets.Add(new Preset("B", 0, Settings));
            var before = await File.ReadAllTextAsync(folder.PresetsFile);
            ShowPresets(session).SelectedItem = session.MainViewModel.Presets.Items[0];

            var page = await ExportAsync(window, session, folder.PresetsFile, "ExportSelectedButton");

            (await File.ReadAllTextAsync(folder.PresetsFile)).Should().Be(before);
            page.HasTransferFailed.Should().BeTrue();
            FindTexts(window).Should().Contain("The app needs this folder for its own files. Choose another one.");
        });
    }

    [Fact]
    public Task Export_FileCannotBeWritten_SaysSo()
    {
        return RunAsync(async (session, window, folder) =>
        {
            session.Presets.Add(new Preset("A", 0, Settings));
            Directory.CreateDirectory(folder.ExchangeFile);

            var page = await ExportAsync(window, session, folder.ExchangeFile, "ExportAllButton");

            (page.HasTransferFailed, page.TransferText).Should().Be((true, "“exchange.json” could not be written."));
        });
    }

    [Fact]
    public Task FileDialogs_Cancelled_ChangeNothing()
    {
        return RunAsync(async (session, window, _) =>
        {
            session.Presets.Add(new Preset("A", 0, Settings));

            var page = await ExportAsync(window, session, null, "ExportAllButton");
            Click(window, Find<Button>(window, "ImportButton"));

            page.TransferText.Should().BeNull();
            page.ImportDialog.IsOpen.Should().BeFalse();
        });
    }

    [Fact]
    public Task Import_DialogCancelled_ChangesNothing()
    {
        return RunAsync(async (session, window, folder) =>
        {
            session.Presets.Add(new Preset("A", 0, Settings));
            var before = await File.ReadAllTextAsync(folder.PresetsFile);
            Write(folder, new Preset("A", 0, OtherSettings), new Preset("B", 0, Settings));

            await ImportAsync(window, session, folder.ExchangeFile);
            var dialog = session.MainViewModel.Presets.ImportDialog;
            var (isOpen, isFocused) = (dialog.IsOpen, Find<Button>(window, "CancelImportButton").IsFocused);
            window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();

            (isOpen, isFocused).Should().Be((true, true));
            dialog.IsOpen.Should().BeFalse();
            session.Presets.Presets.Should().Equal(new Preset("A", 0, Settings));
            (await File.ReadAllTextAsync(folder.PresetsFile)).Should().Be(before);
        });
    }

    [Fact]
    public Task Import_SameName_KeepsBothUnlessReplaceIsChosen()
    {
        return RunAsync(async (session, window, folder) =>
        {
            session.Presets.Add(new Preset("Keep", 0, Settings));
            session.Presets.Add(new Preset("Replace", 0, Settings));
            session.Presets.Add(new Preset("Skip", 0, Settings));
            session.Presets.Add(new Preset("Same", 0, OtherSettings));
            var same = OtherSettings.ConvertTo(TemperatureUnit.Celsius);
            Write(
                folder,
                new Preset("KEEP", 1, OtherSettings),
                new Preset("Keep (2)", 2, OtherSettings),
                new Preset("Replace", 3, OtherSettings),
                new Preset("Skip", 4, OtherSettings),
                new Preset("Same", 0, same));

            await ImportAsync(window, session, folder.ExchangeFile);
            var items = session.MainViewModel.Presets.ImportDialog.Items;
            var hintsBefore = items.Select(item => item.Hint).ToArray();
            var choices = items.Select(item => item.HasChoice).ToArray();
            items[2].SelectedOption = items[2].Options[1];
            items[3].IsSelected = false;
            items[4].IsSelected = true;
            Dispatcher.UIThread.RunJobs();
            var replaceHint = items[2].Hint;
            var text = session.MainViewModel.Presets.ImportDialog.ImportText;
            Click(window, Find<Button>(window, "ConfirmImportButton"));

            choices.Should().Equal(true, false, true, true, false);
            hintsBefore.Should().Equal(
                "The name already exists. The new name is “KEEP (3)”.",
                null,
                "The name already exists. The new name is “Replace (2)”.",
                "The name already exists. The new name is “Skip (2)”.",
                "You already have this preset.");
            replaceHint.Should().Be("Replaces your preset: NiMH, Charge 0.50 A");
            items[2].Summary.Should().Be("NiMH, Charge 0.70 A, 3 mAh");
            text.Should().Be("Import 3 presets");
            session.Presets.Presets.Should().Equal(
                new Preset("Keep", 0, Settings),
                new Preset("Replace", 3, OtherSettings),
                new Preset("Skip", 0, Settings),
                new Preset("Same", 0, OtherSettings),
                new Preset("KEEP (3)", 1, OtherSettings),
                new Preset("Keep (2)", 2, OtherSettings));
        });
    }

    /// <summary>The name of a new preset was free before the import, and is not any more.</summary>
    [Fact]
    public Task Import_NameOfUnsavedPreset_ShowsThatItIsTaken()
    {
        return RunAsync(async (session, window, folder) =>
        {
            var page = ShowPresets(session);
            page.NewCommand.Execute(null);
            page.Selected!.Name = "Custom";
            Dispatcher.UIThread.RunJobs();
            var before = FindTexts(window);
            Write(folder, new Preset("Custom", 0, Settings));

            await ImportAsync(window, session, folder.ExchangeFile);
            Click(window, Find<Button>(window, "ConfirmImportButton"));

            before.Should().NotContain("There is already a preset with this name");
            FindTexts(window).Should().Contain("There is already a preset with this name");
            page.CanSave.Should().BeFalse();
        });
    }

    [Fact]
    public Task Import_NameWithNumberExists_CountsOn()
    {
        return RunAsync(async (session, window, folder) =>
        {
            session.Presets.Add(new Preset("NiMH", 0, Settings));
            session.Presets.Add(new Preset("NiMH (2)", 0, Settings));
            Write(folder, new Preset("NiMH (2)", 1, Settings), new Preset("NiMH", 2, Settings));

            await ImportAsync(window, session, folder.ExchangeFile);
            Click(window, Find<Button>(window, "ConfirmImportButton"));

            session.Presets.Presets.Select(preset => preset.Name).Should().Equal("NiMH", "NiMH (2)", "NiMH (3)", "NiMH (4)");
        });
    }

    /// <summary>If both could replace the existing one, the first of them would get lost without a word.</summary>
    [Fact]
    public Task Import_SameNameTwiceInTheFile_OnlyFirstCanReplace()
    {
        return RunAsync(async (session, window, folder) =>
        {
            session.Presets.Add(new Preset("A", 0, Settings));
            Write(folder, new Preset("A", 1, Settings), new Preset("a", 2, Settings), new Preset("A", 1, Settings));

            await ImportAsync(window, session, folder.ExchangeFile);
            var dialog = session.MainViewModel.Presets.ImportDialog;
            dialog.Items[0].SelectedOption = dialog.Items[0].Options[1];
            var choices = dialog.Items.Select(item => (item.CanSelect, item.HasChoice)).ToArray();
            dialog.ImportCommand.Execute(null);

            choices.Should().Equal((true, true), (true, false), (false, false));
            session.Presets.Presets.Should().Equal(new Preset("A", 1, Settings), new Preset("a (2)", 2, Settings));
        });
    }

    /// <summary>The page must not go on with the old preset, and the user has to know what happens to the changes.</summary>
    [Fact]
    public Task Import_ReplacesSelectedPresetWithChanges_WarnsAndShowsTheNewOne()
    {
        return RunAsync(async (session, window, folder) =>
        {
            session.Presets.Add(new Preset("A", 0, Settings));
            var page = ShowPresets(session);
            page.SelectedItem = page.Items[0];
            page.Selected!.Capacity = "1500";
            page.RequestDeleteCommand.Execute(null);
            Write(folder, new Preset("a", 700, OtherSettings));

            await ImportAsync(window, session, folder.ExchangeFile);
            var item = page.ImportDialog.Items[0];
            item.SelectedOption = item.Options[1];
            var hint = item.Hint;
            page.ImportDialog.ImportCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();

            hint.Should().EndWith("Your unsaved changes to it get lost.");
            page.Items.Should().ContainSingle().Which.Should().BeSameAs(page.Selected);
            (page.Selected?.Title, page.Selected?.Original?.NominalCapacityMah, page.IsDeleteWarningVisible).Should().Be(("a", 700, false));
            page.Selected!.Capacity = "800";
            page.SaveCommand.Execute(null);
            session.Presets.Presets.Should().Equal(new Preset("a", 800, OtherSettings));
        });
    }

    /// <summary>The values go back to those of an older version, like when a user restores a backup and then changes it again.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Save_ReplacedByImportBefore_DoesNotComplainAboutItsOwnName(bool hasUnsavedChanges)
    {
        return RunAsync(async (session, window, folder) =>
        {
            var preset = new Preset("Custom NiMH", 0, Settings);
            var changed = preset with { Settings = Settings with { CutTemperature = 40 } };
            session.Presets.Add(preset);
            var page = ShowPresets(session);
            page.SelectedItem = page.Items[0];
            Write(folder, preset);
            Dispatcher.UIThread.RunJobs();
            var errors = new List<bool>();
            SaveTemperature("40");

            if (hasUnsavedChanges)
            {
                Find<TextBox>(window, "NameBox").Text = "Other";
            }

            await ImportAsync(window, session, folder.ExchangeFile);
            var item = page.ImportDialog.Items[0];
            item.SelectedOption = item.Options[1];
            Click(window, Find<Button>(window, "ConfirmImportButton"));
            var imported = session.Presets.Presets[0];
            SaveTemperature("40");

            errors.Should().Equal(false, false);
            imported.Should().Be(preset);
            session.Presets.Presets.Should().Equal(changed);
            page.Selected?.Original.Should().Be(changed);
            FindTexts(window).Should().NotContain("There is already a preset with this name");

            void SaveTemperature(string value)
            {
                (page.Selected?.Fields ?? []).OfType<NumberField>().Single(field => field.Label == "Cut-off temperature").Text = value;
                Dispatcher.UIThread.RunJobs();
                Click(window, Find<Button>(window, "SaveButton"));
                errors.Add(FindTexts(window).Contains("There is already a preset with this name") || page.Selected?.NameError is not null);
            }
        });
    }

    /// <summary>Everything that the app does not load from its own file must not come in through another one.</summary>
    [Theory]
    [InlineData("\"chargeCurrentMa\": 700", "\"chargeCurrentMa\": 9000", "Charge current: 9.00 A. Allowed: 0.05 to 2.00 A")]
    [InlineData("\"trickleCurrentMa\": 0", "\"trickleCurrentMa\": 15", "Trickle current: 15 mA. Only in steps of 10 mA")]
    [InlineData("\"cutOffTemperature\": 113", "\"cutOffTemperature\": 200", "Cut-off temperature: 200 °F. Allowed: *")]
    [InlineData("\"cutOffTemperature\": 113,", "", "A value is missing or unknown.")]
    [InlineData("\"Fahrenheit\"", "\"Kelvin\"", "A value is missing or unknown.")]
    [InlineData("\"Fahrenheit\"", "7", "A value is missing or unknown.")]
    [InlineData("\"batteryType\": \"NiMh\"", "\"batteryType\": \"NiZn\"", "The app cannot write settings for NiZn yet.")]
    [InlineData("\"name\": \"Bad\"", "\"name\": \"\"", "The name is missing, *")]
    [InlineData("\"name\": \"Bad\"", "\"name\": \"B\\nad\"", "The name is missing, *")]
    [InlineData("\"nominalCapacityMah\": 0", "\"nominalCapacityMah\": -1", "A value is not allowed.")]
    public Task Import_PresetNotAllowed_IsShownWithReasonAndNotImported(string old, string replacement, string reason)
    {
        return RunAsync(async (session, window, folder) =>
        {
            var valid = PresetFormat.Write([new Preset("Bad", 0, OtherSettings)]);
            var damaged = valid.Replace(old, replacement);
            var good = PresetFormat.Write([new Preset("Good", 0, Settings)]);
            await File.WriteAllTextAsync(folder.ExchangeFile, Join(damaged, good));

            await ImportAsync(window, session, folder.ExchangeFile);
            var dialog = session.MainViewModel.Presets.ImportDialog;
            var texts = FindTexts(window);
            Click(window, Find<Button>(window, "ConfirmImportButton"));

            damaged.Should().NotBe(valid);
            dialog.Rejected.Should().ContainSingle().Which.Reason.Should().Match(reason);
            texts.Should().Contain("Not possible").And.Contain(dialog.Rejected[0].Reason);
            session.Presets.Presets.Should().Equal(new Preset("Good", 0, Settings));
        });
    }

    [Theory]
    [InlineData("no json", "This file contains no presets of this app.")]
    [InlineData("", "This file contains no presets of this app.")]
    [InlineData("null", "This file contains no presets of this app.")]
    [InlineData("{ \"theme\": \"Dark\" }", "This file contains no presets of this app.")]
    [InlineData("{ \"version\": 1, \"presets\": [] }", "This file contains no presets of this app.")]
    [InlineData("{ \"version\": 0, \"presets\": [{}] }", "This file contains no presets of this app.")]
    [InlineData("{ \"version\": 2, \"presets\": [{}] }", "A newer version of the app created this file.*")]
    [InlineData(null, "The file could not be read.")]
    public Task Import_FileNotUsable_SaysWhyAndOffersNothing(string? content, string expected)
    {
        return RunAsync(async (session, window, folder) =>
        {
            if (content is not null)
            {
                await File.WriteAllTextAsync(folder.ExchangeFile, content);
            }

            await session.MainViewModel.Presets.ImportAsync("exchange.json", () => Task.FromResult<Stream>(File.OpenRead(folder.ExchangeFile)));
            Dispatcher.UIThread.RunJobs();
            var dialog = session.MainViewModel.Presets.ImportDialog;

            dialog.IsOpen.Should().BeTrue();
            dialog.Error.Should().Match(expected);
            FindTexts(window).Should().Contain(dialog.Error);
            dialog.CanImport.Should().BeFalse();
            Find<Button>(window, "CancelImportButton").Content.Should().Be("Close");
            window.GetVisualDescendants().OfType<Button>().Should().NotContain(button => button.Name == "ConfirmImportButton" && button.IsEffectivelyVisible);
        });
    }

    [Fact]
    public Task Import_FileTooLarge_IsRefused()
    {
        return RunAsync(async (session, _, _) =>
        {
            // Would be a valid file without the limit.
            var presets = PresetFormat.Write([new Preset("A", 0, Settings)]) + new string(' ', PresetImportViewModel.MaximumFileSize);
            var bytes = Encoding.UTF8.GetBytes(presets);

            await session.MainViewModel.Presets.ImportAsync("large.json", () => Task.FromResult<Stream>(new MemoryStream(bytes)));

            session.MainViewModel.Presets.ImportDialog.Error.Should().Be("This file contains no presets of this app.");
        });
    }

    [Fact]
    public Task Buttons_German_ShowTheWholeText()
    {
        return RunAsync((session, window, _) =>
        {
            session.Presets.Add(new Preset("A", 0, Settings));
            session.Settings.Change(settings => settings with { Language = AppLanguage.German });
            ShowPresets(session);

            foreach (var name in new[] { "ImportButton", "ExportButton" })
            {
                var button = Find<Button>(window, name);
                var content = (button.Content as StackPanel) ?? throw new InvalidOperationException("The button has no icon.");
                var width = content.Children.Sum(child => child.DesiredSize.Width) + (content.Spacing * (content.Children.Count - 1));

                width.Should().BeLessThanOrEqualTo(button.Bounds.Width - button.Padding.Left - button.Padding.Right);
            }

            return Task.CompletedTask;
        });
    }

    [Fact]
    public Task Language_ChangedWhileDialogIsOpen_TranslatesEverything()
    {
        return RunAsync(async (session, window, folder) =>
        {
            session.Presets.Add(new Preset("A", 0, Settings));
            var text = Join(PresetFormat.Write([new Preset("A", 0, OtherSettings)]), PresetFormat.Write([new Preset("B", 0, Settings)]).Replace("\"mode\"", "\"other\""));
            await File.WriteAllTextAsync(folder.ExchangeFile, text);
            await ImportAsync(window, session, folder.ExchangeFile);

            session.Settings.Change(settings => settings with { Language = AppLanguage.German });
            Dispatcher.UIThread.RunJobs();

            FindTexts(window).Should().Contain(
            [
                "Voreinstellungen importieren",
                "Beide behalten",
                "Den Namen gibt es schon. Der neue Name ist „A (2)“.",
                "Nicht möglich",
                "Ein Wert fehlt oder ist unbekannt.",
                "1 Voreinstellung importieren",
            ]);
        });
    }

    #endregion

    #region Private Methods

    private static Task RunAsync(Func<AppSession, MainWindow, TemporaryFolder, Task> test)
    {
        return TestApp.RunAsync(async () =>
        {
            using var folder = new TemporaryFolder();
            var session = new AppSession(new SettingsStore(folder.SettingsFile), new PresetStore(folder.PresetsFile), new RecordingStore(folder.RecordingsFile), new TestConnector { IsPluggedIn = false });
            session.Settings.Change(settings => settings with { Language = AppLanguage.English });
            ((RechargedApp?)Application.Current)?.Attach(session);
            var window = new MainWindow { DataContext = session.MainViewModel };
            window.Show();

            try
            {
                await test(session, window, folder);
            }
            finally
            {
                TestApp.Storage.Choice = null;
                window.Close();
            }
        }, isMotionReduced: true);
    }

    private static void Write(TemporaryFolder folder, params Preset[] presets) => File.WriteAllText(folder.ExchangeFile, PresetFormat.Write(presets));

    /// <summary>Puts the presets of two files into one.</summary>
    private static string Join(string first, string second)
    {
        return first[..(first.LastIndexOf('}', first.LastIndexOf(']')) + 1)] + "," + second[(second.IndexOf('[') + 1)..];
    }

    private static PresetsViewModel ShowPresets(AppSession session)
    {
        session.MainViewModel.Pages[2].IsSelected = true;
        Dispatcher.UIThread.RunJobs();

        return session.MainViewModel.Presets;
    }

    /// <summary>Clicks the button and chooses the file.</summary>
    private static async Task ImportAsync(MainWindow window, AppSession session, string file)
    {
        var page = ShowPresets(session);
        TestApp.Storage.Choice = file;
        Click(window, Find<Button>(window, "ImportButton"));
        await TestApp.WaitUntilAsync(() => page.ImportDialog.IsOpen);
    }

    /// <summary>Opens the menu, clicks the button in it and chooses the file.</summary>
    /// <param name="window">Contains the page.</param>
    /// <param name="session">Contains the presets.</param>
    /// <param name="file">Null to cancel.</param>
    /// <param name="button">The name of the button in the menu.</param>
    private static async Task<PresetsViewModel> ExportAsync(MainWindow window, AppSession session, string? file, string button)
    {
        var page = ShowPresets(session);
        TestApp.Storage.Choice = file;
        var export = Find<Button>(window, "ExportButton");
        Click(window, export);
        var menu = (export.Flyout as Flyout)?.Content as Control;
        var item = menu?.GetVisualDescendants().OfType<Button>().Single(x => x.Name == button);
        (item is { IsEffectivelyVisible: true, IsEffectivelyEnabled: true }).Should().BeTrue();
        item?.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await TestApp.WaitUntilAsync(() => file is null || page.TransferText is not null);

        return page;
    }

    private static T Find<T>(MainWindow window, string name)
        where T : Control
    {
        return window.GetVisualDescendants().OfType<T>().Single(control => control.Name == name && control.IsEffectivelyVisible);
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
