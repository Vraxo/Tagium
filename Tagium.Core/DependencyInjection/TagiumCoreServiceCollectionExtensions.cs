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
    public static IServiceCollection AddTagiumCore(this IServiceCollection services)
    {
        _ = services.AddSingleton<SettingsManager>();

        _ = services.AddSingleton<DatabaseManager>();
        _ = services.AddSingleton<TagRepository>();
        _ = services.AddSingleton<FileRepository>();
        _ = services.AddSingleton<FileTagRepository>();
        _ = services.AddSingleton<SearchQueryCompiler>();
        _ = services.AddSingleton<FileSearchRepository>();
        _ = services.AddSingleton<LibraryRootRepository>();

        _ = services.AddSingleton<UndoService>();
        _ = services.AddSingleton<FileHasher>();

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
