using Tagium.Core;
using Tagium.Core.Files;
using Tagium.Core.Maintenance;
using Tagium.Core.Metadata;
using Tagium.Core.Search;
using Tagium.Core.Settings;
using Tagium.Core.Tags;
using Tagium.Core.Thumbnails;

namespace Tagium.Core.Library;

[RegisterSingleton]
public class LibraryService
{
    public bool CanUndo => _undoService.CanUndo;

    private readonly FileRepository _fileRepo;
    private readonly TagRepository _tagRepo;
    private readonly FileTagRepository _fileTagRepo;
    private readonly FileSearchRepository _searchRepo;
    private readonly SettingsManager _settingsManager;
    private readonly UndoService _undoService;
    private readonly LibraryRootRepository _rootRepo;
    private readonly LibraryFileMetadataEditor _metadataEditor;
    private readonly LibraryRootManager _rootManager;
    private readonly LibraryScanService _scanService;
    private readonly TagMetadataSyncService _tagSyncService;

    public bool IsTagSyncRunning => _tagSyncService.IsTagSyncRunning;
    public int TagSyncProcessed => _tagSyncService.TagSyncProcessed;
    public int TagSyncTotal => _tagSyncService.TagSyncTotal;

    /// <summary>Which kind of change the write-back queue is currently working through.</summary>
    public FileSyncBatch TagSyncBatch => _tagSyncService.CurrentBatch;

    /// <summary>Files written so far and queued in total; the batch is named once it finishes.</summary>
    public event Action<int, int, FileSyncBatch?>? TagSyncProgress;
    public event Action? TagSyncCompleted;

    /// <summary>A write-back batch finished with files whose embedded metadata could not be updated.</summary>
    public event Action<int, FileSyncBatch>? TagSyncFailed;
    public event Action? LibraryChanged;
    public event Action<IReadOnlyList<FileEntry>>? DuplicatesDetected;

    public LibraryService(
        FileRepository fileRepo,
        TagRepository tagRepo,
        FileTagRepository fileTagRepo,
        FileSearchRepository searchRepo,
        ThumbnailService thumbnailService,
        SettingsManager settingsManager,
        UndoService _undoService,
        LibraryRootRepository rootRepo,
        LibraryScanService scanService,
        TagMetadataSyncService tagSyncService)
    {
        // Keep the thumbnail parameter for existing callers; thumbnail scheduling is owned by the UI.
        _fileRepo = fileRepo;
        _tagRepo = tagRepo;
        _fileTagRepo = fileTagRepo;
        _searchRepo = searchRepo;
        _settingsManager = settingsManager;
        this._undoService = _undoService;
        _rootRepo = rootRepo;
        _scanService = scanService;
        _tagSyncService = tagSyncService;
        _metadataEditor = new LibraryFileMetadataEditor(fileRepo, fileTagRepo, _undoService, tagSyncService, Refresh);
        _rootManager = new LibraryRootManager(rootRepo.GetAll, rootRepo.Add, rootRepo.Delete, Refresh);

        _scanService.ScanCompleted += () => LibraryChanged?.Invoke();
        _scanService.FilesImported += () => LibraryChanged?.Invoke();
        _scanService.DuplicatesDetected += dups => DuplicatesDetected?.Invoke(dups);

        _tagSyncService.TagSyncProgress += (processed, total, batch) => TagSyncProgress?.Invoke(processed, total, batch);
        _tagSyncService.TagSyncCompleted += () => TagSyncCompleted?.Invoke();
        _tagSyncService.TagSyncFailed += (failed, batch) => TagSyncFailed?.Invoke(failed, batch);
    }

    public void Refresh()
    {
        LibraryChanged?.Invoke();
    }

    public void Undo()
    {
        _undoService.Undo();
    }

    public int GetMissingFileCount()
    {
        return _fileRepo.GetMissingCount();
    }

    public List<FileEntry> GetFiles(string? searchText = null, bool missingOnly = false, string? folderPath = null)
    {
        SortBy sort = _settingsManager.Current.FileSortBy;
        SortDirection dir = _settingsManager.Current.FileSortDirection;

        if (missingOnly)
        {
            return [.. _fileRepo.GetFilesWithTags(sort, dir, true)
                .Where(f => f.IsMissing)];
        }
        else if (!string.IsNullOrEmpty(folderPath))
        {
            return _fileRepo.GetFilesInFolderWithTags(folderPath, sort, dir);
        }
        else
        {
            return string.IsNullOrWhiteSpace(searchText)
                ? _fileRepo.GetFilesWithTags(sort, dir)
                : _searchRepo.Search(searchText, sort, dir);
        }
    }

    public List<string> GetSubfolders(string parentFolder)
    {
        return _fileRepo.GetSubfolders(parentFolder);
    }

    public FileEntry? GetFileById(Guid id)
    {
        return _fileRepo.GetById(id);
    }

    public FileEntry? GetFileWithTagsById(Guid id)
    {
        return _fileRepo.GetFileWithTagsById(id);
    }

    public void AddTagToFile(Guid fileId, Guid tagId) => _metadataEditor.AddTagToFile(fileId, tagId);

    public void AddTagToFiles(IEnumerable<Guid> fileIds, Guid tagId) => _metadataEditor.AddTagToFiles(fileIds, tagId);

    public void RemoveTagFromFile(Guid fileId, Guid tagId) => _metadataEditor.RemoveTagFromFile(fileId, tagId);

    public void RemoveTagFromFiles(IEnumerable<Guid> fileIds, Guid tagId) => _metadataEditor.RemoveTagFromFiles(fileIds, tagId);

    public void SetRating(Guid fileId, int? rating) => _metadataEditor.SetRating(fileId, rating);

    public void SetRatings(IEnumerable<Guid> fileIds, int? rating) => _metadataEditor.SetRatings(fileIds, rating);

    public List<List<FileEntry>> GetDuplicateGroups()
    {
        return _fileRepo.GetDuplicateGroups();
    }

    public LibraryStats GetStats()
    {
        FileStats fileStats = _fileRepo.GetFileStats();
        List<ExtensionStat> extensions = _fileRepo.GetExtensionStats();
        return new LibraryStats(
            fileStats,
            extensions,
            _tagRepo.GetCount(),
            _rootRepo.GetAll().Count);
    }

    public List<Tag> GetTags()
    {
        return _tagRepo.GetAll();
    }

    public List<Tag> GetTags(TagSortBy sortBy, SortDirection direction)
    {
        return _tagRepo.GetAll(sortBy, direction);
    }

    public Dictionary<Guid, List<string>> GetAliasesByTagIds(IEnumerable<Guid> tagIds)
    {
        return _tagRepo.GetAliasesByTagIds(tagIds.Distinct().ToList());
    }

    public List<string> GetAliases(Guid tagId)
    {
        return _tagRepo.GetAliases(tagId);
    }

    public Guid? ResolveTagId(string input)
    {
        return _tagRepo.ResolveTagId(input);
    }

    public bool AddTagAlias(Guid tagId, string alias)
    {
        bool added = _tagRepo.AddAlias(tagId, alias);
        if (added)
        {
            LibraryChanged?.Invoke();
        }

        return added;
    }

    public void RemoveTagAlias(Guid tagId, string alias)
    {
        _tagRepo.RemoveAlias(tagId, alias);
        LibraryChanged?.Invoke();
    }

    public TagGraphData GetTagGraphData(int maxNodes = 120)
    {
        return _tagRepo.GetGraphData(maxNodes);
    }

    public List<Tag> GetTagsForFile(Guid fileId)
    {
        List<Guid> tagIds = _fileTagRepo.GetTagIdsForFile(fileId);
        return _tagRepo.GetTagsByIds(tagIds);
    }

    public Dictionary<Guid, int> GetTagAssignmentCounts(IEnumerable<Guid> fileIds)
    {
        return _fileTagRepo.GetTagAssignmentCounts(fileIds);
    }

    public List<Tag> GetCommonTags(IEnumerable<Guid> fileIds)
    {
        List<Guid> ids = fileIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return [];
        }

        HashSet<Guid> commonIds = GetTagAssignmentCounts(ids)
            .Where(assignment => assignment.Value == ids.Count)
            .Select(assignment => assignment.Key)
            .ToHashSet();

        return _tagRepo.GetTagsByIds(commonIds);
    }

    public List<LibraryRoot> GetRoots()
    {
        return _rootRepo.GetAll();
    }

    public void AddRoot(string path)
    {
        _rootRepo.Add(path);
        LibraryChanged?.Invoke();
    }

    public AddRootResult AddRootWithValidation(string path) => _rootManager.AddWithValidation(path);

    public void AddTag(string name, string colorHex = "#757575", string? emoji = null)
    {
        _tagRepo.Add(name, colorHex, emoji);
        LibraryChanged?.Invoke();
    }

    public void UpdateTag(Tag tag)
    {
        tag.Name = TagFormatter.CanonicalizeName(tag.Name);
        if (tag.Name.Length == 0)
        {
            return;
        }

        Tag? original = _tagRepo.GetTagsByIds([tag.Id]).FirstOrDefault();
        bool nameChanged = original is not null && !string.Equals(original.Name, tag.Name, StringComparison.Ordinal);

        _tagRepo.Update(tag);

        if (nameChanged)
        {
            List<Guid> fileIds = _fileTagRepo.GetFileIdsForTag(tag.Id);
            _tagSyncService.EnqueueTagUpdate(fileIds);
        }

        LibraryChanged?.Invoke();
    }

    public void DeleteTag(Guid id)
    {
        // Read before the delete: the associations go with the tag, and the files still carry the
        // deleted name in their embedded keywords until they are rewritten.
        List<Guid> fileIds = _fileTagRepo.GetFileIdsForTag(id);

        _tagRepo.Delete(id);
        _tagSyncService.EnqueueTagUpdate(fileIds);

        LibraryChanged?.Invoke();
    }

    public void UpdateRoot(LibraryRoot root)
    {
        _rootRepo.Update(root);
        LibraryChanged?.Invoke();
    }

    public void DeleteRoot(Guid id, string path)
    {
        _rootRepo.Delete(id, path);
        LibraryChanged?.Invoke();
    }

    public async Task ScanAsync()
    {
        await _scanService.ScanAllAsync();
    }
}