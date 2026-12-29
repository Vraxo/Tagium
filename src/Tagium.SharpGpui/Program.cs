using Microsoft.Extensions.DependencyInjection;
using Serilog;
using SharpGpui;
using SharpGpui.SkiaSharp;
using Tagium.Core;
using Tagium.Core.Files;
using Tagium.Core.Library;
using Tagium.Core.Tags;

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
            services.AddTagiumCore();
            using var provider = services.BuildServiceProvider();

            var rootsRepo = provider.GetRequiredService<LibraryRootRepository>();
            var filesRepo = provider.GetRequiredService<FileRepository>();
            var tagsRepo = provider.GetRequiredService<TagRepository>();
            var fileTagsRepo = provider.GetRequiredService<FileTagRepository>();
            var settingsManager = provider.GetRequiredService<Tagium.Core.Settings.SettingsManager>();

            using var platform = new SilkNetSkiaPlatform();
            using var app = new GpuiApp(platform);

            app.Run(gpui =>
            {
                var shell = new ShellView(rootsRepo, filesRepo, tagsRepo, fileTagsRepo, settingsManager);
                gpui.OnKeyDown(shell.HandleKeyDown);
                gpui.OnTextInput(shell.HandleTextInput);
                gpui.OnFocusChanged(shell.HandleFocusChanged);

                gpui.OpenWindow(
                    new WindowOptions(
                        Title: "Tagium (SharpGpui)",
                        Width: 1280,
                        Height: 800,
                        Appearance: WindowAppearance.Dark),
                    _ => shell);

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
