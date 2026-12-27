using System.Globalization;
using System.Text;

namespace Mc3000Recharged.Cli.Tests.Support;

/// <summary>Collects the output of a running command and notices when the expected text is there.</summary>
internal sealed class WatchedWriter(Func<string, bool> isExpected) : TextWriter(CultureInfo.InvariantCulture)
{
    #region Fields

    // The command writes on its own threads while the test waits.
    private readonly Lock _lock = new();
    private readonly StringBuilder _text = new();
    private readonly TaskCompletionSource _expected = new(TaskCreationOptions.RunContinuationsAsynchronously);

    #endregion

    #region Properties

    public override Encoding Encoding => Encoding.Unicode;

    /// <summary>Completes as soon as the output is as expected.</summary>
    internal Task Expected => _expected.Task;

    #endregion

    #region Public Methods

    public override void Write(char value) => Write(value.ToString());

    public override void Write(string? value)
    {
        lock (_lock)
        {
            _text.Append(value);

            if (!_expected.Task.IsCompleted && isExpected(_text.ToString()))
            {
                _expected.SetResult();
            }
        }
    }

    public override string ToString()
    {
        lock (_lock)
        {
            return _text.ToString();
        }
    }

    #endregion
}
