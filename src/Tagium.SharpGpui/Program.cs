using Microsoft.Extensions.DependencyInjection;
using Serilog;
using SharpGpui;
using SharpGpui.SkiaSharp;

namespace Tagium.SharpGpui;

internal static class Program
{
    private static void Main()
    {
        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.Console()
            .CreateLogger();

        try
        {
            var services = new ServiceCollection();
            services.AddLogging(builder => builder.AddSerilog(dispose: true));
            using var provider = services.BuildServiceProvider();

            using var platform = new SilkNetSkiaPlatform();
            using var app = new GpuiApp(platform);

            app.Run(gpui =>
            {
                gpui.OpenWindow(
                    new WindowOptions(
                        Title: "Tagium (SharpGpui)",
                        Width: 1280,
                        Height: 800,
                        Appearance: WindowAppearance.Dark),
                    _ => new TagiumShellView());

                Log.Information("Launching Tagium SharpGpui window using {Platform}.", platform.Name);
            });
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "Tagium.SharpGpui terminated unexpectedly.");
            Environment.ExitCode = 1;
        }
        finally
        {
            Log.CloseAndFlush();
        }
    }
}
