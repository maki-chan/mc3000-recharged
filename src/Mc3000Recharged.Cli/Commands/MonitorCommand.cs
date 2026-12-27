using Mc3000Recharged.Cli.Connection;
using Mc3000Recharged.Cli.Output;
using Mc3000Recharged.Core.Client;
using Spectre.Console;

namespace Mc3000Recharged.Cli.Commands;

/// <summary>Shows a table that is updated in place, or writes one line per reading if that is not possible.</summary>
internal sealed class MonitorCommand(IChargerConnector connector, CliOutput output) : ClientCommand<MonitorSettings>(connector)
{
    #region Protected Methods

    private protected override async Task RunAsync(Mc3000Client client, MonitorSettings settings, CancellationToken cancellationToken)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        if (settings.Duration is { } duration)
        {
            stop.CancelAfter(duration);
        }

        try
        {
            if (output.SupportsLiveDisplay)
            {
                await ShowTableAsync(client, settings, stop.Token);
            }
            else
            {
                await WriteLinesAsync(client, stop.Token);
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            // Ctrl+C and the end of --duration are the normal ways to stop.
        }
    }

    #endregion

    #region Private Methods

    private async Task ShowTableAsync(Mc3000Client client, MonitorSettings settings, CancellationToken cancellationToken)
    {
        var view = new MonitorView(settings.Simulate, output.TableBorder);
        await output.Out.Live(view.Render()).StartAsync(async context =>
        {
            await foreach (var reading in client.MonitorAsync(cancellationToken))
            {
                view.Update(reading);
                context.UpdateTarget(view.Render());
            }
        });
    }

    private async Task WriteLinesAsync(Mc3000Client client, CancellationToken cancellationToken)
    {
        await foreach (var reading in client.MonitorAsync(cancellationToken))
        {
            output.WriteRawLine(MonitorLine.Format(reading));
        }
    }

    #endregion
}
