using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Mc3000Recharged.App.ViewModels;

/// <summary>Tells the user interface about changed properties.</summary>
internal abstract class ObservableObject : INotifyPropertyChanged
{
    #region Events

    public event PropertyChangedEventHandler? PropertyChanged;

    #endregion

    #region Protected Methods

    private protected void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return;
        }

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    /// <summary>Tells the user interface to read one property again.</summary>
    private protected void RaiseChanged(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    /// <summary>Tells the user interface to read all properties again.</summary>
    private protected void RaiseAllChanged() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));

    #endregion
}
