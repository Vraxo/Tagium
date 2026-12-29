using Dapper;
using Microsoft.Data.Sqlite;
using Tagium.Core;
using Tagium.Core.Settings;
using Tagium.Core.Tags;

namespace Tagium.Core.Files;

[RegisterSingleton]
public class FileRepository
{
    private readonly DatabaseManager _db;

    public FileRepository(DatabaseManager db)
    {
        _db = db;
    }

    public List<FileEntry> GetAll(SortBy sortBy, SortDirection direction)
    {
        using SqliteConnection conn = _db.GetConnection();
        string orderBy = GetOrderByClause(sortBy, direction);
        string sql = $@"
            SELECT Id, Path, Name, Hash, DateAdded, IsMissing, Size, ModifiedTime, Rating, Title, Description FROM cache.Files F
            WHERE EXISTS (
                SELECT 1 FROM LibraryRoots LR 
                WHERE LR.IsEnabled = 1 AND (F.Path = LR.Path OR SUBSTR(F.Path, 1, LENGTH(LR.Path) + 1) = LR.Path || '{Path.DirectorySeparatorChar}')
            )
            {orderBy}";

        return conn.Query<FileEntry>(sql).ToList();
    }

    public int GetMissingCount()
    {
        using SqliteConnection conn = _db.GetConnection();
        string sql = $@"
            SELECT COUNT(*)
            FROM cache.Files F
            WHERE F.IsMissing = 1
              AND EXISTS (
                  SELECT 1 FROM LibraryRoots LR
                  WHERE LR.IsEnabled = 1
                    AND (F.Path = LR.Path OR SUBSTR(F.Path, 1, LENGTH(LR.Path) + 1) = LR.Path || '{Path.DirectorySeparatorChar}')
              )";

        return conn.ExecuteScalar<int>(sql);
    }

    public List<FileEntry> GetFilesWithTags(SortBy sortBy, SortDirection direction, bool includeMissing = false)
    {
        using SqliteConnection conn = _db.GetConnection();
        string orderBy = GetOrderByClause(sortBy, direction);
        string rootFilter = $"EXISTS (SELECT 1 FROM LibraryRoots LR WHERE LR.IsEnabled = 1 AND (F.Path = LR.Path OR SUBSTR(F.Path, 1, LENGTH(LR.Path) + 1) = LR.Path || '{Path.DirectorySeparatorChar}'))";
        string missingFilter = includeMissing ? $"WHERE {rootFilter}" : $"WHERE {rootFilter} AND F.IsMissing = 0";

        string sql = $@"
            SELECT
                F.Id, F.Path, F.Name, F.Hash, F.DateAdded, F.IsMissing, F.Size, F.ModifiedTime,
                F.Rating, F.Title, F.Description
            FROM cache.Files F
            {missingFilter}
            {orderBy}";

        List<FileEntryDto> dtos = conn.Query<FileEntryDto>(sql).ToList();
        AttachTags(conn, dtos);
        return dtos.Cast<FileEntry>().ToList();
    }

    public List<FileEntry> GetFilesInFolderWithTags(string folder, SortBy sortBy, SortDirection direction, bool includeMissing = false)
    {
        using SqliteConnection conn = _db.GetConnection();
        string separator = Path.DirectorySeparatorChar.ToString();
        string parentWithSep = folder.EndsWith(separator) ? folder : folder + separator;
        string prefix = parentWithSep + "%";
        int prefixLen = parentWithSep.Length + 1;

        string orderBy = GetOrderByClause(sortBy, direction);
        string missingFilter = includeMissing ? "" : "AND F.IsMissing = 0";

        string sql = $@"
            SELECT
                F.Id, F.Path, F.Name, F.Hash, F.DateAdded, F.IsMissing, F.Size, F.ModifiedTime,
                F.Rating, F.Title, F.Description
            FROM cache.Files F
            WHERE F.Path LIKE @Prefix
              AND INSTR(SUBSTR(F.Path, @PrefixLen), @Separator) = 0
              {missingFilter}
            {orderBy}";

        List<FileEntryDto> dtos = conn.Query<FileEntryDto>(sql, new { Prefix = prefix, PrefixLen = prefixLen, Separator = separator }).ToList();
        AttachTags(conn, dtos);
        return dtos.Cast<FileEntry>().ToList();
    }

    public List<string> GetSubfolders(string parentFolder)
    {
        using SqliteConnection conn = _db.GetConnection();
        string separator = Path.DirectorySeparatorChar.ToString();
        string parentWithSep = parentFolder.EndsWith(separator) ? parentFolder : parentFolder + separator;
        string prefix = parentWithSep + "%";

        string sql = @"
            SELECT DISTINCT 
                SUBSTR(Path, 1, LENGTH(@ParentWithSep) + INSTR(SUBSTR(Path, LENGTH(@ParentWithSep) + 1), @Separator) - 1) AS Subfolder
            FROM cache.Files
            WHERE Path LIKE @Prefix
              AND INSTR(SUBSTR(Path, LENGTH(@ParentWithSep) + 1), @Separator) > 0";

        return conn.Query<string>(sql, new { ParentWithSep = parentWithSep, Separator = separator, Prefix = prefix }).ToList();
    }

    public FileEntry? GetFileWithTagsById(Guid id)
    {
        using SqliteConnection conn = _db.GetConnection();
        string sql = @"
            SELECT 
                F.Id, F.Path, F.Name, F.Hash, F.DateAdded, F.IsMissing, F.Size, F.ModifiedTime,
                F.Rating, F.Title, F.Description,
                GROUP_CONCAT(T.Id || ':' || T.Name || ':' || T.ColorHex || ':' || IFNULL(T.Emoji, ''), ';;') AS TagData
            FROM cache.Files F
            LEFT JOIN cache.FileTags FT ON LOWER(REPLACE(F.Id, '-', '')) = LOWER(REPLACE(FT.FileId, '-', ''))
            LEFT JOIN Tags T ON LOWER(REPLACE(FT.TagId, '-', '')) = LOWER(REPLACE(T.Id, '-', ''))
            WHERE LOWER(REPLACE(F.Id, '-', '')) = @Id
            GROUP BY F.Id";

        FileEntryDto? dto = conn.QueryFirstOrDefault<FileEntryDto>(sql, new { Id = id.ToString("N").ToLowerInvariant() });
        if (dto != null && !string.IsNullOrEmpty(dto.TagData))
        {
            dto.Tags = ParseTagData(dto.TagData);
        }
        return dto;
    }

    public FileEntry? GetById(Guid id)
    {
        using SqliteConnection conn = _db.GetConnection();
        return conn.QueryFirstOrDefault<FileEntry>(
            "SELECT Id, Path, Name, Hash, DateAdded, IsMissing, Size, ModifiedTime, Rating, Title, Description FROM cache.Files WHERE LOWER(REPLACE(Id, '-', '')) = @Id",
            new { Id = id.ToString("N").ToLowerInvariant() });
    }

    public FileEntry? GetByHash(string hash)
    {
        using SqliteConnection conn = _db.GetConnection();
        return conn.QueryFirstOrDefault<FileEntry>(
            "SELECT Id, Path, Name, Hash, DateAdded, IsMissing, Size, ModifiedTime, Rating, Title, Description FROM cache.Files WHERE Hash = @Hash",
            new { Hash = hash });
    }

    public FileEntry? GetByPath(string path)
    {
        const string columns = "SELECT Id, Path, Name, Hash, DateAdded, IsMissing, Size, ModifiedTime, Rating, Title, Description FROM cache.Files";
        using SqliteConnection conn = _db.GetConnection();
        return conn.QueryFirstOrDefault<FileEntry>($"{columns} WHERE Path = @Path", new { Path = path })
            ?? conn.QueryFirstOrDefault<FileEntry>($"{columns} WHERE Path = @Path COLLATE NOCASE", new { Path = path });
    }

    public List<List<FileEntry>> GetDuplicateGroups()
    {
        using SqliteConnection conn = _db.GetConnection();
        string sql = $@"
            SELECT F.Id, F.Path, F.Name, F.Hash, F.DateAdded, F.IsMissing, F.Size, F.ModifiedTime, F.Rating, F.Title, F.Description
            FROM cache.Files F
            WHERE F.Hash IS NOT NULL AND F.Hash <> '' AND F.IsMissing = 0
              AND EXISTS (
                  SELECT 1 FROM LibraryRoots LR
                  WHERE LR.IsEnabled = 1 AND (F.Path = LR.Path OR SUBSTR(F.Path, 1, LENGTH(LR.Path) + 1) = LR.Path || '{Path.DirectorySeparatorChar}')
              )
            ORDER BY F.Hash, F.Path";

        List<FileEntry> files = conn.Query<FileEntry>(sql).ToList();
        return DuplicateGrouper.Group(files);
    }

    public FileStats GetFileStats()
    {
        using SqliteConnection conn = _db.GetConnection();

        FileStatsCounters counters = conn.QuerySingle<FileStatsCounters>(@"
            SELECT COUNT(*) AS TotalFiles,
                   SUM(CASE WHEN IsMissing = 1 THEN 1 ELSE 0 END) AS MissingFiles,
                   SUM(CASE WHEN IsMissing = 0 THEN Size ELSE 0 END) AS TotalSizeBytes,
                   SUM(CASE WHEN IsMissing = 0 AND Hash IS NOT NULL AND Hash <> '' THEN 1 ELSE 0 END) AS HashedFiles
            FROM cache.Files");

        (long groups, long files) duplicates = conn.QuerySingle<(long, long)>(@"
            SELECT COUNT(*), COALESCE(SUM(c), 0)
            FROM (SELECT COUNT(*) AS c FROM cache.Files
                  WHERE IsMissing = 0 AND Hash IS NOT NULL AND Hash <> ''
                  GROUP BY Hash HAVING COUNT(*) > 1)");

        return new FileStats(
            counters.TotalFiles,
            counters.MissingFiles,
            counters.TotalSizeBytes ?? 0,
            counters.HashedFiles ?? 0,
            duplicates.Item1,
            duplicates.Item2);
    }

    public List<ExtensionStat> GetExtensionStats()
    {
        using SqliteConnection conn = _db.GetConnection();
        string sql = @"
            SELECT LOWER(CASE WHEN instr(F.Name, '.') > 0 AND substr(F.Name, 1, 1) <> '.'
                              THEN substr(F.Name, length(rtrim(F.Name, replace(F.Name, '.', ''))) + 1)
                              ELSE '' END) AS Extension,
                   COUNT(*) AS FileCount,
                   SUM(F.Size) AS SizeBytes
            FROM cache.Files F
            WHERE F.IsMissing = 0
            GROUP BY Extension
            ORDER BY FileCount DESC, Extension ASC";

        return conn.Query<ExtensionStatDto>(sql)
            .Select(d => new ExtensionStat(d.Extension, d.FileCount, d.SizeBytes ?? 0))
            .ToList();
    }

    private sealed class FileStatsCounters
    {
        public long TotalFiles { get; set; }
        public long MissingFiles { get; set; }
        public long? TotalSizeBytes { get; set; }
        public long? HashedFiles { get; set; }
    }

    private sealed class ExtensionStatDto
    {
        public string Extension { get; set; } = "";
        public long FileCount { get; set; }
        public long? SizeBytes { get; set; }
    }

    public List<FileEntry> GetFilesUnderPath(string rootPath)
    {
        using SqliteConnection conn = _db.GetConnection();
        string sql = $"SELECT Id, Path, Name, Hash, DateAdded, IsMissing, Size, ModifiedTime, Rating, Title, Description FROM cache.Files WHERE Path = @Path OR SUBSTR(Path, 1, LENGTH(@Path) + 1) = @Path || '{Path.DirectorySeparatorChar}'";
        return conn.Query<FileEntry>(sql, new { Path = rootPath }).ToList();
    }

    /// <summary>
    /// Inserts a file and returns the stored entry, including the generated <see cref="FileEntry.Id"/>.
    /// Returns <c>null</c> when the insert was rejected — most often because another row already
    /// holds this <paramref name="path"/> (<c>Path</c> is UNIQUE). Callers must check: a rejected
    /// insert stored nothing, so any follow-up work keyed on the returned id must be skipped.
    /// </summary>
    public FileEntry? Add(string path, string hash, long size, long modifiedTime)
    {
        using SqliteConnection conn = _db.GetConnection();
        string sql = @"
            INSERT INTO cache.Files (Id, Path, Name, Hash, DateAdded, Size, ModifiedTime, Rating, Title, Description) 
            VALUES (@Id, @Path, @Name, @Hash, strftime('%s','now'), @Size, @ModifiedTime, NULL, NULL, NULL)";

        FileEntry entry = new()
        {
            Id = Guid.NewGuid(),
            Path = path,
            Name = Path.GetFileName(path),
            Hash = hash,
            Size = size,
            ModifiedTime = modifiedTime
        };

        try
        {
            conn.Execute(sql, new
            {
                entry.Id,
                entry.Path,
                entry.Name,
                entry.Hash,
                entry.Size,
                entry.ModifiedTime
            });
            return entry;
        }
        catch
        {
            return null;
        }
    }

    public void Restore(FileEntry entry)
    {
        using SqliteConnection conn = _db.GetConnection();
        string sql = @"
            INSERT INTO cache.Files (Id, Path, Name, Hash, DateAdded, IsMissing, Size, ModifiedTime, Rating, Title, Description) 
            VALUES (@Id, @Path, @Name, @Hash, @DateAdded, @IsMissing, @Size, @ModifiedTime, @Rating, @Title, @Description)";
        conn.Execute(sql, entry);
    }

    public void Update(FileEntry file)
    {
        using SqliteConnection conn = _db.GetConnection();
        string sql = @"
            UPDATE cache.Files 
            SET Path = @Path, Name = @Name, Hash = @Hash, IsMissing = @IsMissing, Size = @Size, ModifiedTime = @ModifiedTime, 
                Rating = @Rating, Title = @Title, Description = @Description 
            WHERE LOWER(REPLACE(Id, '-', '')) = @Id";
        conn.Execute(sql, new
        {
            file.Path,
            file.Name,
            file.Hash,
            file.IsMissing,
            file.Size,
            file.ModifiedTime,
            file.Rating,
            file.Title,
            file.Description,
            Id = file.Id.ToString("N").ToLowerInvariant()
        });
    }

    public void Remove(Guid id)
    {
        using SqliteConnection conn = _db.GetConnection();
        conn.Execute("DELETE FROM cache.Files WHERE LOWER(REPLACE(Id, '-', '')) = @Id", new { Id = id.ToString("N").ToLowerInvariant() });
    }

    public void SetRating(Guid id, int? rating)
    {
        using SqliteConnection conn = _db.GetConnection();
        conn.Execute("UPDATE cache.Files SET Rating = @Rating WHERE LOWER(REPLACE(Id, '-', '')) = @Id",
            new { Rating = rating, Id = id.ToString("N").ToLowerInvariant() });
    }

    public void SetMissingStatus(IEnumerable<Guid> fileIds, bool isMissing)
    {
        using SqliteConnection conn = _db.GetConnection();
        using SqliteTransaction trans = conn.BeginTransaction();
        var parameters = fileIds.Select(id => new { Id = id.ToString("N").ToLowerInvariant(), IsMissing = isMissing });
        conn.Execute("UPDATE cache.Files SET IsMissing = @IsMissing WHERE LOWER(REPLACE(Id, '-', '')) = @Id", parameters, trans);
        trans.Commit();
    }

    public void RemoveMissingFiles()
    {
        using SqliteConnection conn = _db.GetConnection();
        conn.Execute("DELETE FROM cache.Files WHERE IsMissing = 1");
    }

    /// <summary>
    /// Populates <see cref="FileEntry.Tags"/> for already-fetched files from plain
    /// scans of Tags/FileTags, stitched in memory by normalized GUID text.
    /// The previous LOWER(REPLACE(...)) join conditions defeated SQLite indexes
    /// (expressions on both join sides), turning whole-library queries into a
    /// FileTags scan per file row — seconds to tens of seconds on large libraries.
    /// Normalizing dashes/case in memory preserves the old case-insensitive,
    /// dash-format-agnostic GUID matching for legacy rows.
    /// </summary>
    private static void AttachTags(SqliteConnection conn, List<FileEntryDto> files)
    {
        if (files.Count == 0)
        {
            return;
        }

        List<Tag> allTags = conn.Query<Tag>("SELECT Id, Name, ColorHex, Emoji FROM Tags").ToList();
        foreach (Tag tag in allTags)
        {
            // Match the previous GROUP_CONCAT parsing, which mapped empty emoji to null.
            tag.Emoji = string.IsNullOrEmpty(tag.Emoji) ? null : tag.Emoji;
        }

        Dictionary<string, Tag> tagsByNormalizedId = allTags
            .GroupBy(tag => NormalizeGuid(tag.Id))
            .ToDictionary(group => group.Key, group => group.First());

        Dictionary<string, List<Guid>> tagIdsByNormalizedFileId = [];
        foreach ((string? fileId, string? tagId) in conn.Query<(string?, string?)>("SELECT FileId, TagId FROM cache.FileTags"))
        {
            if (fileId is null || tagId is null || !Guid.TryParse(tagId, out Guid parsedTagId))
            {
                continue;
            }

            string key = NormalizeGuidText(fileId);
            if (!tagIdsByNormalizedFileId.TryGetValue(key, out List<Guid>? tagIds))
            {
                tagIds = [];
                tagIdsByNormalizedFileId[key] = tagIds;
            }
            tagIds.Add(parsedTagId);
        }

        foreach (FileEntryDto file in files)
        {
            if (tagIdsByNormalizedFileId.TryGetValue(NormalizeGuid(file.Id), out List<Guid>? tagIds))
            {
                file.Tags = TagOrdering.ByName(tagIds
                    .Select(tagId => tagsByNormalizedId.TryGetValue(NormalizeGuid(tagId), out Tag? tag) ? tag : null)
                    .Where(tag => tag is not null)
                    .Cast<Tag>()
                    .ToList());
            }
        }
    }

    private static string NormalizeGuid(Guid id) => id.ToString("N");

    private static string NormalizeGuidText(string id) => id.Replace("-", "").ToLowerInvariant();

    private List<Tag> ParseTagData(string tagData)
    {
        return string.IsNullOrEmpty(tagData)
            ? []
            : TagOrdering.ByName(tagData.Split(";;", StringSplitOptions.RemoveEmptyEntries)
                .Select(ParseTagFromData)
                .Where(tag => tag is not null)
                .Cast<Tag>());
    }

    private Tag? ParseTagFromData(string tagData)
    {
        string[] parts = tagData.Split(':', 4);
        return parts.Length < 3 || !Guid.TryParse(parts[0], out Guid tagId)
            ? null
            : new Tag
            {
                Id = tagId,
                Name = parts[1],
                ColorHex = parts[2],
                Emoji = parts.Length > 3 && parts[3] != "" ? parts[3] : null
            };
    }

    private static string GetOrderByClause(SortBy sortBy, SortDirection direction)
    {
        string col = sortBy switch
        {
            SortBy.Name => "F.Name",
            SortBy.DateAdded => "F.DateAdded",
            SortBy.Size => "F.Size",
            SortBy.ModifiedTime => "F.ModifiedTime",
            SortBy.Rating => "F.Rating",
            _ => "F.Path"
        };

        string dir = direction == SortDirection.Desc ? "DESC" : "ASC";
        return $"ORDER BY {col} {dir}";
    }

    private class FileEntryDto : FileEntry
    {
        public string? TagData { get; set; }
    }
}