using Microsoft.Extensions.DependencyInjection;
using Tagium.Core.Files;
using Tagium.Core.Library;
using Tagium.Core.Maintenance;
using Tagium.Core.Metadata;
using Tagium.Core.Search;
using Tagium.Core.Settings;
using Tagium.Core.Tags;
using Tagium.Core.Thumbnails;

namespace Tagium.Core;

public static class TagiumCoreServiceCollectionExtensions
{
    /// <summary>
    /// Registers every Core service (settings, data access, library, thumbnails, export)
    /// so hosts — the desktop app and the CLI — share a single registration list.
    /// Callers must configure logging themselves (e.g. via <c>AddLogging</c>).
    /// </summary>
    public static IServiceCollection AddTagiumCore(this IServiceCollection services)
    {
        // Settings
        _ = services.AddSingleton<SettingsManager>();

        // Data
        _ = services.AddSingleton<DatabaseManager>();
        _ = services.AddSingleton<TagRepository>();
        _ = services.AddSingleton<FileRepository>();
        _ = services.AddSingleton<FileTagRepository>();
        _ = services.AddSingleton<SearchQueryCompiler>();
        _ = services.AddSingleton<FileSearchRepository>();
        _ = services.AddSingleton<LibraryRootRepository>();

        // Undo + helpers
        _ = services.AddSingleton<UndoService>();
        _ = services.AddSingleton<FileHasher>();

        // Services
        _ = services.AddSingleton<ExifToolService>();
        _ = services.AddSingleton<ThumbnailCache>();
        _ = services.AddSingleton<ThumbnailGenerator>();
        _ = services.AddSingleton<VideoFrameExtractor>();
        _ = services.AddSingleton<ThumbnailService>();
        _ = services.AddSingleton<FileScanner>();
        _ = services.AddSingleton<FileRelocator>();
        _ = services.AddSingleton<MetadataImporter>();
        _ = services.AddSingleton<LibraryScanService>();
        _ = services.AddSingleton<TagMetadataSyncService>();
        _ = services.AddSingleton<LibraryService>();
        _ = services.AddSingleton<LibraryIntegrityService>();
        _ = services.AddSingleton<DataExportService>();

        return services;
    }
}
