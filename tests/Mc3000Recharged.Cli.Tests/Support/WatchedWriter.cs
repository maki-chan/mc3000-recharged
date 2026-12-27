using System.Globalization;
using System.Text;

namespace Mc3000Recharged.Cli.Tests.Support;

/// <summary>Collects the output of a running command and notices when the expected text is there.</summary>
/// <param name="isExpected">Checks the output so far.</param>
/// <param name="expected">Is completed as soon as the output is as expected.</param>
internal sealed class WatchedWriter(Func<string, bool> isExpected, TaskCompletionSource expected)
    : TextWriter(CultureInfo.InvariantCulture)
{
    #region Fields

    // The command writes on its own threads while the test waits.
    private readonly Lock _lock = new();
    private readonly StringBuilder _text = new();

    #endregion

    #region Properties

    public override Encoding Encoding => Encoding.Unicode;

    #endregion

    #region Public Methods

    public override void Write(char value) => Write(value.ToString());

    public override void Write(string? value)
    {
        lock (_lock)
        {
            _text.Append(value);

            if (!expected.Task.IsCompleted && isExpected(_text.ToString()))
            {
                expected.SetResult();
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
