using Microsoft.Extensions.DependencyInjection;
using Serilog;
using Tagium.Core;
using Tagium.Core.Files;
using Tagium.Core.Settings;
using Tagium.Photino.Blazor;
using Tagium.Photino.Blazor.Files;
using Tagium.Photino.Blazor.Notifications;
using Tagium.Photino.Blazor.Search;
using Tagium.Photino.Blazor.Theming;

namespace Tagium.Photino.Blazor.AppShell;

public static class ServiceRegistrar
{
    public static void ConfigureServices(IServiceCollection services)
    {
        // Logging
        _ = services.AddLogging(loggingBuilder => loggingBuilder.AddSerilog(dispose: true));

        // Core - Settings, data access, services (shared with the CLI via AddTagiumCore)
        _ = services.AddTagiumCore();

        // UI - Components
        _ = services.AddTransient<SearchInput>();

        // UI - Services
        _ = services.AddSingleton<NavigationState>();
        _ = services.AddSingleton(provider =>
            new FileBrowser(provider.GetRequiredService<SettingsManager>().Current));
        _ = services.AddSingleton<AppState>();
        _ = services.AddSingleton<ModalService>();
        _ = services.AddSingleton<ContextMenuService>();
        _ = services.AddSingleton<FileDialogService>();
        _ = services.AddSingleton<SystemLauncherService>();
        _ = services.AddSingleton<ToastService>();
        _ = services.AddSingleton<KeyboardShortcutService>();
        _ = services.AddSingleton<ThemeService>();
        _ = services.AddSingleton<AppearanceService>();
        _ = services.AddSingleton<WindowsAccentColorService>();
        _ = services.AddSingleton<LocalVideoServer>();
    }
}