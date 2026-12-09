using System.Text;
using System.Text.Json;
using Tagium.Core.Files;
using Tagium.Core.Settings;
using Tagium.Core.Tags;

namespace Tagium.Core.Maintenance;

[RegisterSingleton]
public class DataExportService
{
    private readonly FileRepository _fileRepo;
    private readonly TagRepository _tagRepo;
    private readonly FileTagRepository _fileTagRepo;

    public DataExportService(FileRepository fileRepo, TagRepository tagRepo, FileTagRepository fileTagRepo)
    {
        _fileRepo = fileRepo;
        _tagRepo = tagRepo;
        _fileTagRepo = fileTagRepo;
    }

    public async Task ExportJsonAsync(string path)
    {
        DatabaseExport data = BuildExportData();
        string json = JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true });
        await File.WriteAllTextAsync(path, json);
    }

    public async Task ExportCsvAsync(string path)
    {
        DatabaseExport data = BuildExportData();
        Dictionary<Guid, string> tagLookup = data.Tags.ToDictionary(t => t.Id, t => t.Name);
        Dictionary<string, List<string>> aliasesByName = data.Tags
            .Where(t => t.Aliases.Count > 0)
            .ToDictionary(t => t.Name, t => t.Aliases, StringComparer.OrdinalIgnoreCase);
        StringBuilder sb = new();

        _ = sb.AppendLine("Id,Path,Name,Hash,DateAdded,IsMissing,Size,ModifiedTime,Rating,Title,Description,Tags,TagAliases");

        foreach (FileExportData file in data.Files)
        {
            string tags = string.Join(";", file.TagIds.Select(id => tagLookup.GetValueOrDefault(id, "unknown")));
            Dictionary<string, List<string>> fileAliases = [];
            foreach (Guid tagId in file.TagIds)
            {
                string name = tagLookup.GetValueOrDefault(tagId, "unknown");
                if (aliasesByName.TryGetValue(name, out List<string>? aliases))
                {
                    fileAliases[name] = aliases;
                }
            }

            string tagAliases = JsonSerializer.Serialize(fileAliases);
            string line = $"{file.Id},\"{Escape(file.Path)}\",\"{Escape(file.Name)}\",{file.Hash},{file.DateAdded},{file.IsMissing},{file.Size},{file.ModifiedTime},{file.Rating},\"{Escape(file.Title ?? string.Empty)}\",\"{Escape(file.Description ?? string.Empty)}\",\"{Escape(tags)}\",\"{Escape(tagAliases)}\"";
            _ = sb.AppendLine(line);
        }

        await File.WriteAllTextAsync(path, sb.ToString());
    }

    private DatabaseExport BuildExportData()
    {
        List<FileEntry> files = _fileRepo.GetAll(SortBy.Path, SortDirection.Asc);
        List<Tag> tags = _tagRepo.GetAll();
        Dictionary<Guid, List<string>> aliasesByTag = _tagRepo.GetAliasesByTagIds(tags.Select(t => t.Id).ToList());
        foreach (Tag tag in tags)
        {
            tag.Aliases = aliasesByTag.GetValueOrDefault(tag.Id) ?? [];
        }

        DatabaseExport export = new() { Tags = tags };

        foreach (FileEntry f in files)
        {
            List<Guid> tagIds = _fileTagRepo.GetTagIdsForFile(f.Id);

            export.Files.Add(new FileExportData
            {
                Id = f.Id,
                Path = f.Path,
                Name = f.Name,
                Hash = f.Hash,
                DateAdded = f.DateAdded,
                IsMissing = f.IsMissing,
                Size = f.Size,
                ModifiedTime = f.ModifiedTime,
                Rating = f.Rating,
                Title = f.Title,
                Description = f.Description,
                TagIds = tagIds
            });
        }
        return export;
    }

    private static string Escape(string s)
    {
        return s.Replace("\"", "\"\"");
    }
}