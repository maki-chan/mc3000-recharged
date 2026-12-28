using System.Runtime.ExceptionServices;
using Avalonia.Threading;

namespace Mc3000Recharged.App.Extensions;

internal static class TaskExtensions
{
    extension(Task task)
    {
        #region Internal Methods

        /// <summary>
        /// For a task that nobody waits for. An unexpected error ends the app, because it would otherwise go on in an unknown state,
        /// for example with values that are no longer updated.
        /// </summary>
        internal void EndAppOnError()
        {
            _ = task.ContinueWith(
                x => Dispatcher.UIThread.Post(() => ExceptionDispatchInfo.Throw(x.Exception?.InnerException ?? new InvalidOperationException())),
                CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted,
                TaskScheduler.Default);
        }

        #endregion
    }
}
