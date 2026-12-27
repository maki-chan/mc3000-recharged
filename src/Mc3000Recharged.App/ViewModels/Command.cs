using System.Windows.Input;

namespace Mc3000Recharged.App.ViewModels;

/// <summary>A command that is always available.</summary>
internal sealed class Command(Action action) : ICommand
{
    #region Events

    /// <summary>Never raised, so there is nothing to remember.</summary>
    public event EventHandler? CanExecuteChanged
    {
        add { }
        remove { }
    }

    #endregion

    #region Public Methods

    public bool CanExecute(object? parameter) => true;

    public void Execute(object? parameter) => action();

    #endregion
}
