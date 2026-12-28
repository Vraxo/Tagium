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

            using var platform = new HeadlessSkiaPlatform();
            using var app = new GpuiApp(platform);

            app.Run(gpui =>
            {
                var window = gpui.OpenWindow(
                    new WindowOptions(
                        Title: "Tagium (SharpGpui)",
                        Width: 1280,
                        Height: 800,
                        Appearance: WindowAppearance.Dark),
                    _ => new TagiumShellView());

                window.RenderFrame();
                Log.Information(
                    "Rendered initial Tagium SharpGpui frame with {Quads} quads, {Shadows} shadows, {TextRuns} text runs using {Backend}.",
                    window.Scene.Quads.Count,
                    window.Scene.Shadows.Count,
                    window.Scene.TextRuns.Count,
                    window.PlatformWindow.RenderBackend.Name);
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
