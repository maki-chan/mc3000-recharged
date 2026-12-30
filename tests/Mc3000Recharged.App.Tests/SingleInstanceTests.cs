using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Mc3000Recharged.App.Settings;
using Mc3000Recharged.App.Tests.Support;

namespace Mc3000Recharged.App.Tests;

/// <summary>Tests that the app can only be open once. No test uses the lock of the real app, so it may be open meanwhile.</summary>
public sealed class SingleInstanceTests
{
    #region Fields

    private static readonly TimeSpan ShortPatience = TimeSpan.FromMilliseconds(150);

    #endregion

    #region Public Methods

    [Fact]
    public void Start_AlreadyOpen_IsNotFirstUntilTheOtherOneEnds()
    {
        using var folder = new TemporaryFolder();
        var results = new List<bool>();

        using (var first = SingleInstance.Start(folder.LockFile, ShortPatience))
        {
            results.Add(first.IsFirst);

            // The end of the second instance must not open the lock of the first one.
            for (var attempt = 0; attempt < 2; attempt++)
            {
                using var other = SingleInstance.Start(folder.LockFile, ShortPatience);
                results.Add(other.IsFirst);
            }
        }

        using var last = SingleInstance.Start(folder.LockFile, ShortPatience);
        results.Add(last.IsFirst);

        results.Should().Equal(true, false, false, true);
    }

    /// <summary>For example if the user closes the app and opens it again at once.</summary>
    [Fact]
    public async Task Start_OtherOneIsJustEnding_WaitsForIt()
    {
        using var folder = new TemporaryFolder();
        var file = folder.LockFile;
        Task<SingleInstance> starting;
        bool hasWaited;

        using (SingleInstance.Start(file, ShortPatience))
        {
            starting = Task.Run(() => SingleInstance.Start(file, TestApp.Timeout));
            await Task.Delay(ShortPatience);
            hasWaited = !starting.IsCompleted;
        }

        using var second = await starting;

        hasWaited.Should().BeTrue();
        second.IsFirst.Should().BeTrue();
    }

    /// <summary>Otherwise, the app could never be opened without a writable folder.</summary>
    [Fact]
    public void Start_LockNotPossible_IsFirst()
    {
        using var folder = new TemporaryFolder();
        folder.WriteSettings("");

        using var instance = SingleInstance.Start(Path.Combine(folder.SettingsFile, "app.lock"), ShortPatience);

        instance.IsFirst.Should().BeTrue();
    }

    [Theory]
    [InlineData("{ \"language\": \"German\", \"theme\": \"Dark\" }", "MC3000 Recharged ist bereits geöffnet", true)]
    [InlineData("no json", "MC3000 Recharged is already open", false)]
    public Task Window_SecondInstance_UsesLanguageAndThemeButWritesNothing(string content, string title, bool isDark)
    {
        return TestApp.RunAsync(async () =>
        {
            using var folder = new TemporaryFolder();
            folder.WriteSettings(content);
            var app = Application.Current as RechargedApp ?? throw new InvalidOperationException("There is no app.");

            var window = app.CreateAlreadyOpenWindow(new SettingsStore(folder.SettingsFile));
            var isClosed = false;
            window.Closed += (_, _) => isClosed = true;
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var texts = window.GetVisualDescendants().OfType<TextBlock>().Select(text => text.Text).ToArray();
            var theme = window.ActualThemeVariant;
            window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();

            texts.Should().Contain([title, "OK"]);
            (theme == ThemeVariant.Dark).Should().Be(isDark);
            isClosed.Should().BeTrue();
            folder.FileNames.Should().Equal("settings.json");
            (await File.ReadAllTextAsync(folder.SettingsFile)).Should().Be(content);
        });
    }

    #endregion
}
