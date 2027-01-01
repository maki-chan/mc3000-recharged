using Mc3000Recharged.App.Enums;

namespace Mc3000Recharged.App.Exceptions;

/// <summary>The recordings cannot be read or saved.</summary>
internal sealed class RecordingException(RecordingProblem problem, Exception? innerException = null)
    : Exception($"The recordings cannot be used: {problem}.", innerException)
{
    #region Properties

    internal RecordingProblem Problem => problem;

    #endregion
}
