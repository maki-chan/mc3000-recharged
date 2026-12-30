namespace Mc3000Recharged.App.ViewModels;

/// <summary>A slot that can be selected in a dialog.</summary>
/// <param name="slot">Supplies the name.</param>
/// <param name="canSelect">Returns whether the slot can be selected at the moment.</param>
/// <param name="hint">Returns what the slot contains, or why it cannot be selected.</param>
/// <param name="changed">Called after the user has changed the selection.</param>
internal sealed class SlotOption(SlotViewModel slot, Func<bool> canSelect, Func<string> hint, Action changed) : ObservableObject
{
    #region Fields

    private bool _isChosen;

    #endregion

    #region Properties

    public string Name => slot.Name;

    public string Hint => hint();

    public bool CanSelect => canSelect();

    /// <summary>Always false while the slot cannot be selected, for example because it was started in the meantime.</summary>
    public bool IsSelected
    {
        get => _isChosen && CanSelect;
        set
        {
            if (CanSelect && _isChosen != value)
            {
                _isChosen = value;
                changed();
            }
        }
    }

    #endregion

    #region Internal Methods

    /// <summary>Also forgets a slot that cannot be selected any more, so that it is not selected again by itself.</summary>
    internal void Refresh()
    {
        _isChosen = IsSelected;
        RaiseAllChanged();
    }

    internal void Clear() => _isChosen = false;

    #endregion
}
