using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Mc3000Recharged.App.Charts;
using Mc3000Recharged.App.Controls;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.App.Localization;
using Mc3000Recharged.App.Tests.Support;
using Mc3000Recharged.App.ViewModels;
using Mc3000Recharged.App.Views;
using Mc3000Recharged.Core.Client;
using Mc3000Recharged.Core.Enums;
using Mc3000Recharged.Core.Protocol;

namespace Mc3000Recharged.App.Tests;

/// <summary>Tests the notices and the icons that tell the kinds of notices and slot statuses apart.</summary>
public sealed class NoticeBarTests
{
    #region Public Methods

    [Fact]
    public Task Button_NoticeWithAction_RunsAction()
    {
        return TestApp.RunAsync(() =>
        {
            var runs = 0;
            var notice = new Notice(NoticeKind.Warning, () => "Title", () => "Message", () => true)
            {
                GetActionText = () => "Help",
                ActionCommand = new Command(() => runs++),
            };

            var button = Show(new NoticeBar { DataContext = notice }, bar => bar.GetVisualDescendants().OfType<Button>().Single());
            button.Command?.Execute(null);

            button.IsVisible.Should().BeTrue();
            button.Content.Should().Be("Help");
            runs.Should().Be(1);

            return Task.CompletedTask;
        });
    }

    [Fact]
    public Task Button_NoticeWithoutAction_IsHidden()
    {
        return TestApp.RunAsync(() =>
        {
            var notice = new Notice(NoticeKind.Warning, () => "Title", () => "Message", () => true);

            var button = Show(new NoticeBar { DataContext = notice }, bar => bar.GetVisualDescendants().OfType<Button>().Single());

            button.IsVisible.Should().BeFalse();

            return Task.CompletedTask;
        });
    }

    [Fact]
    public Task Icon_EachNoticeKind_IsDifferent()
    {
        return TestApp.RunAsync(() =>
        {
            var icons = Enum.GetValues<NoticeKind>()
                .Select(kind => new NoticeBar { DataContext = new Notice(kind, () => "Title", () => "Message", () => true) })
                .Select(bar => Show(bar, FindIcon))
                .ToArray();

            icons.Should().OnlyHaveUniqueItems().And.NotContainNulls();

            return Task.CompletedTask;
        });
    }

    [Fact]
    public Task Icon_EachSlotStatusKind_IsDifferent()
    {
        var statuses = new[]
        {
            SlotStatus.Standby, SlotStatus.Charge, SlotStatus.Discharge, SlotStatus.Rest, SlotStatus.Finished, SlotStatus.ReversePolarity,
        };

        return TestApp.RunAsync(() =>
        {
            var icons = statuses.Select(status => Show(CreateCard(status), FindIcon)).ToArray();

            icons.Should().OnlyHaveUniqueItems().And.NotContainNulls();

            return Task.CompletedTask;
        });
    }

    #endregion

    #region Private Methods

    private static SlotCard CreateCard(SlotStatus status)
    {
        var slot = new SlotViewModel(0, new Localizer(AppLanguage.English), TimeRange.ThreeHours, new SlotHistory(new TimeOrigin()));
        slot.Update(new SlotReading(DateTimeOffset.UnixEpoch, 0, new LiveData { Status = status }, null));

        return new SlotCard { DataContext = slot };
    }

    private static object? FindIcon(Control control) => control.GetVisualDescendants().OfType<Icon>().First().Data;

    /// <summary>Styles only apply inside a window.</summary>
    private static T Show<T>(Control control, Func<Control, T> read)
    {
        var window = new Window { Content = control };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var result = read(control);
        window.Close();

        return result;
    }

    #endregion
}
