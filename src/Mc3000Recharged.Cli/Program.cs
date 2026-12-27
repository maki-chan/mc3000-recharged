using System.Text;
using Mc3000Recharged.Cli;
using Mc3000Recharged.Cli.Connection;
using Mc3000Recharged.Cli.Output;

Console.OutputEncoding = Encoding.UTF8;

// Not disposed on purpose: Ctrl+C can still arrive while the process is ending, and the handler would then fail.
var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cancellation.Cancel();
};

return await CliApplication.RunAsync(args, CliOutput.ForProcess(), new ChargerConnector(), cancellation.Token);
