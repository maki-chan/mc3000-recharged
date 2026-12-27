using System.Text;
using Spectre.Console;

namespace Mc3000Recharged.Cli.Tests.Support;

/// <summary>Collects the output, and claims to be a terminal.</summary>
internal sealed class FakeTerminal(TextWriter writer) : IAnsiConsoleOutput
{
    #region Properties

    public TextWriter Writer { get; } = writer;

    public bool IsTerminal => true;

    public int Width => 120;

    public int Height => 40;

    #endregion

    #region Public Methods

    public void SetEncoding(Encoding encoding)
    {
    }

    #endregion
}
