using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Tagium.Core.Settings;
using Tagium.Core.Tags;
using Tagium.Photino.Blazor;

namespace Tagium.Photino.Blazor.Tags;

public partial class TagManagerView
{
    private List<Tag> Tags = [];
    private Dictionary<Guid, List<string>> _aliases = [];
    private readonly Dictionary<Guid, string> _aliasInputs = [];
    private readonly Dictionary<Guid, string?> _aliasErrors = [];
    private string NewTagName = "";
    private string TagSearch = "";
    private bool UnusedOnly;
    private bool IsGraphView => NavigationState.IsTagGraphView;
    private bool _isLoading = true;
    private bool _isDisposed;
    private Guid? ActiveColorPickerId;

    private static readonly List<string> EmptyAliases = [];

    private static readonly List<string> Palette =
    [
        "#e53935",
        "#d81b60",
        "#8e24aa",
        "#5e35b1",
        "#3949ab",
        "#1e88e5",
        "#039be5",
        "#00acc1",
        "#00897b",
        "#43a047",
        "#7cb342",
        "#c0ca33",
        "#fdd835",
        "#ffb300",
        "#fb8c00",
        "#f4511e",
        "#6d4c41",
        "#757575",
        "#546e7a",
        "#FFFFFF",
        "#000000"
    ];

    private bool CanAddTag => !string.IsNullOrWhiteSpace(NewTagName);

    private IEnumerable<Tag> FilteredTags
    {
        get
        {
            string filter = TagSearch.Trim();
            IEnumerable<Tag> matches = Tags.Where(tag =>
                (!UnusedOnly || tag.FileCount == 0)
                && (filter.Length == 0
                    || tag.Name.Contains(filter, StringComparison.OrdinalIgnoreCase)
                    || (tag.Emoji?.Contains(filter, StringComparison.OrdinalIgnoreCase) ?? false)
                    || HasAliasMatch(tag.Id, filter)));

            // While filtering, rank the shortest matching names first; otherwise keep the configured sort.
            return filter.Length == 0
                ? matches
                : TagOrdering.ByShortestName(matches);
        }
    }

    private int FilteredTagCount => FilteredTags.Count();

    // Settings are saved from another window, so this can run on that window's thread.
    // Marshal to this window's dispatcher: a direct StateHasChanged here throws, and the
    // exception stops the save notice from reaching the other windows.
    private void OnSettingsChanged() => _ = InvokeAsync(StateHasChanged);

    protected override void OnInitialized()
    {
        RefreshTags();
        Library.LibraryChanged += RefreshTags;
        Settings.SettingsChanged += OnSettingsChanged;
    }

    private void RefreshTags()
    {
        _ = Task.Run(async () =>
        {
            List<Tag> tags = Library.GetTags(Settings.Current.TagSortBy, Settings.Current.TagSortDirection);
            Dictionary<Guid, List<string>> aliases = Library.GetAliasesByTagIds(tags.Select(tag => tag.Id));
            await InvokeAsync(() =>
            {
                if (_isDisposed)
                {
                    return;
                }

                Tags = tags;
                _aliases = aliases;
                PruneAliasState(tags);
                _isLoading = false;
                StateHasChanged();
            });
        });
    }

    private void PruneAliasState(List<Tag> tags)
    {
        HashSet<Guid> ids = tags.Select(tag => tag.Id).ToHashSet();
        foreach (Guid key in _aliasInputs.Keys.Where(id => !ids.Contains(id)).ToList())
        {
            _ = _aliasInputs.Remove(key);
        }

        foreach (Guid key in _aliasErrors.Keys.Where(id => !ids.Contains(id)).ToList())
        {
            _ = _aliasErrors.Remove(key);
        }
    }

    private List<string> GetAliases(Guid tagId)
    {
        return _aliases.GetValueOrDefault(tagId) ?? EmptyAliases;
    }

    private string GetAliasInput(Guid tagId)
    {
        return _aliasInputs.GetValueOrDefault(tagId) ?? string.Empty;
    }

    private string? GetAliasError(Guid tagId)
    {
        return _aliasErrors.GetValueOrDefault(tagId);
    }

    private bool HasAliasMatch(Guid tagId, string filter)
    {
        return _aliases.TryGetValue(tagId, out List<string>? aliases)
            && aliases.Any(alias => alias.Contains(filter, StringComparison.OrdinalIgnoreCase));
    }

    private bool CanAddAlias(Guid tagId)
    {
        return !string.IsNullOrWhiteSpace(GetAliasInput(tagId));
    }

    private void SetAliasInput(Guid tagId, string? value)
    {
        _aliasInputs[tagId] = value ?? string.Empty;
    }

    private void HandleAliasKeyUp(KeyboardEventArgs e, Guid tagId)
    {
        if (e.Key == "Enter")
        {
            AddAlias(tagId);
        }
    }

    private void AddAlias(Guid tagId)
    {
        string alias = GetAliasInput(tagId).Trim();
        if (alias.Length == 0)
        {
            return;
        }

        if (Library.AddTagAlias(tagId, alias))
        {
            _ = _aliasInputs.Remove(tagId);
            _ = _aliasErrors.Remove(tagId);
            return;
        }

        _aliasErrors[tagId] = "Alias already in use by a tag or another alias.";
        if (!_isDisposed)
        {
            StateHasChanged();
        }
    }

    private void RemoveAlias(Guid tagId, string alias)
    {
        Library.RemoveTagAlias(tagId, alias);
        _ = _aliasErrors.Remove(tagId);
    }

    private void HandleKeyUp(KeyboardEventArgs e)
    {
        if (e.Key == "Enter")
        {
            AddTag();
        }
    }

    private void AddTag()
    {
        string name = NewTagName.Trim();
        if (name.Length == 0)
        {
            return;
        }

        NewTagName = "";
        TagSearch = "";
        Library.AddTag(name);
    }

    private void DeleteTag(Guid id)
    {
        if (ActiveColorPickerId == id)
        {
            ActiveColorPickerId = null;
        }

        Library.DeleteTag(id);
    }

    private void UpdateTagName(Tag tag, string? newName)
    {
        string name = newName?.Trim() ?? "";
        if (name.Length == 0 || string.Equals(name, tag.Name, StringComparison.Ordinal))
        {
            return;
        }

        tag.Name = name;
        Library.UpdateTag(tag);
    }

    private void UpdateTagEmoji(Tag tag, string? newEmoji)
    {
        string? emoji = string.IsNullOrWhiteSpace(newEmoji) ? null : newEmoji.Trim();
        if (string.Equals(tag.Emoji, emoji, StringComparison.Ordinal))
        {
            return;
        }

        tag.Emoji = emoji;
        Library.UpdateTag(tag);
    }

    private void ToggleColorPicker(Guid id)
    {
        ActiveColorPickerId = ActiveColorPickerId == id ? null : id;
    }

    private void UpdateTagColor(Tag tag, string color)
    {
        if (string.Equals(tag.ColorHex, color, StringComparison.OrdinalIgnoreCase))
        {
            ActiveColorPickerId = null;
            return;
        }

        tag.ColorHex = color;
        Library.UpdateTag(tag);
        ActiveColorPickerId = null;
    }

    private void ToggleSort(TagSortBy sortBy)
    {
        Settings.Update(settings =>
        {
            if (settings.TagSortBy == sortBy)
            {
                settings.TagSortDirection = settings.TagSortDirection == SortDirection.Asc
                    ? SortDirection.Desc
                    : SortDirection.Asc;
            }
            else
            {
                settings.TagSortBy = sortBy;
                settings.TagSortDirection = SortDirection.Asc;
            }
        });

        RefreshTags();
    }

    private string GetSortArrow(TagSortBy sortBy)
    {
        if (Settings.Current.TagSortBy != sortBy)
        {
            return "↕";
        }

        return Settings.Current.TagSortDirection == SortDirection.Asc ? "↑" : "↓";
    }

    private string GetAriaSort(TagSortBy sortBy)
    {
        if (Settings.Current.TagSortBy != sortBy)
        {
            return "none";
        }

        return Settings.Current.TagSortDirection == SortDirection.Asc ? "ascending" : "descending";
    }

    private void BrowseTag(Tag tag)
    {
        NavigationState.SetSearch($"tag:{tag.Name}");
    }

    private void SetGraphView(bool graphView)
    {
        NavigationState.SetTagGraphView(graphView);
    }

    private void ClearSearch()
    {
        TagSearch = "";
    }

    private void ClearFilters()
    {
        TagSearch = "";
        UnusedOnly = false;
    }

    public void Dispose()
    {
        _isDisposed = true;
        Library.LibraryChanged -= RefreshTags;
        Settings.SettingsChanged -= OnSettingsChanged;
    }
}
