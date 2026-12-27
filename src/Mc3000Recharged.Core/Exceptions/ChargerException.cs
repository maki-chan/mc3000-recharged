namespace Mc3000Recharged.Core.Exceptions;

/// <summary>Base class for everything that can go wrong while talking to the charger.</summary>
public class ChargerException : Exception
{
    #region Constructors

    public ChargerException(string message)
        : base(message)
    {
    }

    private protected ChargerException(string message, Exception? innerException)
        : base(message, innerException)
    {
    }

    #endregion
}
