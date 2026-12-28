using System.Windows.Input;
using Mc3000Recharged.App.Extensions;

namespace Mc3000Recharged.App.ViewModels;

/// <summary>A command that is always available. If a button must not be used, its view model has a property for this.</summary>
internal sealed class Command(Func<Task> action) : ICommand
{
    #region Events

    /// <summary>Never raised, so there is nothing to remember.</summary>
    public event EventHandler? CanExecuteChanged
    {
        add { }
        remove { }
    }

    #endregion

    #region Constructors

    internal Command(Action action)
        : this(() => RunAsync(action))
    {
    }

    #endregion

    #region Public Methods

    public bool CanExecute(object? parameter) => true;

    /// <summary>Does not wait for the action.</summary>
    public void Execute(object? parameter) => action().EndAppOnError();

    #endregion

    #region Private Methods

    private static Task RunAsync(Action action)
    {
        action();

        return Task.CompletedTask;
    }

    #endregion
}
