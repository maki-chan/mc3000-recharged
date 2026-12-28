namespace Mc3000Recharged.App.Enums;

/// <summary>Decides on the color and the icon of a notice.</summary>
internal enum NoticeKind
{
    /// <summary>Something does not work at the moment, but nothing is at risk.</summary>
    Warning,

    /// <summary>The user has to do something, because the problem does not go away by itself.</summary>
    Error,
}
