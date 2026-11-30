using Spectre.Console;
using Spectre.Console.Cli;
using Tagium.Core.Library;

namespace Tagium.Cli.Commands;

/// <summary>tagium scan — rescan every root and report progress.</summary>
public sealed class ScanCommand : AsyncCommand<ScanCommand.ScanSettings>
{
    private readonly LibraryScanService _scanService;

    public ScanCommand(LibraryScanService scanService)
    {
        _scanService = scanService;
    }

    public sealed class ScanSettings : CommandSettings
    {
    }

    protected override async Task<int> ExecuteAsync(CommandContext context, ScanSettings settings, CancellationToken cancellationToken)
    {
        using CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            cts.Cancel();
        };

        int current = 0, total = 0;
        _scanService.ScanProgress += (c, t) =>
        {
            current = c;
            total = t;
        };

        Task scanTask = _scanService.ScanAllAsync(cts.Token);

        try
        {
            await AnsiConsole.Status()
                .Spinner(Spinner.Known.Dots)
                .StartAsync("Scanning library…", async ctx =>
                {
                    while (!scanTask.IsCompleted)
                    {
                        ctx.Status = total > 0
                            ? $"Scanning library… {current}/{total}"
                            : "Scanning library…";
                        await Task.Delay(100);
                    }
                });

            await scanTask;
            AnsiConsole.MarkupLine("[green]Scan complete.[/]");
            return 0;
        }
        catch (OperationCanceledException)
        {
            AnsiConsole.MarkupLine("[yellow]Scan cancelled.[/]");
            return 2;
        }
        catch (Exception ex)
        {
            AnsiConsole.MarkupLine($"[red]Scan failed:[/] {Markup.Escape(ex.Message)}");
            return 1;
        }
    }
}
