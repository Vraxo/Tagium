using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Tagium.Core.Files;
using Tagium.Core.Settings;
using Tagium.Core.Tags;
using Tagium.Photino.Blazor;

namespace Tagium.Photino.Blazor.Tags;

public partial class TagSidebar : IDisposable
{
    private List<Tag> Tags = [];
    private bool IsTagSearchOpen { get; set; }
    private string TagFilter { get; set; } = string.Empty;

    private ElementReference _tagSearchInput;
    private ElementReference _tagSearchToggle;
    private bool _focusTagSearchInputAfterRender;
    private bool _focusTagSearchToggleAfterRender;

    private IEnumerable<Tag> FilteredTags => string.IsNullOrWhiteSpace(TagFilter)
        ? Tags
        // Search-as-you-type ranks the shortest matching names first ("trees" above "pine_trees").
        : TagOrdering.ByShortestName(Tags.Where(tag => tag.Name.Contains(TagFilter.Trim(), StringComparison.OrdinalIgnoreCase)));

    private bool HasNoTagSearchResults => !string.IsNullOrWhiteSpace(TagFilter)
        && !FilteredTags.Any();

    private bool IsAllFilesActive => string.IsNullOrEmpty(NavigationState.SearchText)
        && !NavigationState.IsMissingOnly
        && NavigationState.CurrentView == AppView.Files;

    private bool IsMissingActive => NavigationState.IsMissingOnly
        && NavigationState.CurrentView == AppView.Files;

    private string GetDisplayModeClass()
    {
        return Settings.Current.TagSidebarStyle.ToString().ToLowerInvariant();
    }

    private string GetTagSearchButtonLabel()
    {
        return IsTagSearchOpen ? "Close tag search" : "Search tags";
    }

    /// <summary>
    /// Sidebar filters are rendered as div rows, so Enter/Space have to be wired up by hand
    /// to match the click behaviour.
    /// </summary>
    private static void ActivateOnKey(KeyboardEventArgs e, Action action)
    {
        if (e.Key == "Enter" || e.Key == " ")
        {
            action();
        }
    }

    private void HandleTagKeyDown(KeyboardEventArgs e, Tag tag)
    {
        if ((e.Key == "F10" && e.ShiftKey) || e.Key == "ContextMenu")
        {
            ContextMenu.ShowTag(tag.Id, tag.Name, 0, 0, isKeyboardInvocation: true);
            return;
        }

        ActivateOnKey(e, () => BrowseTag(tag));
    }

    /// <summary>
    /// Narrow the file list to files that actually carry the tag. We scope the query with the
    /// <c>tag:</c> prefix rather than a bare name, because a bare term is a free-text filter that
    /// also matches file and directory names (so a folder named "wallpaper" would pull in files
    /// that were never tagged with it).
    /// </summary>
    private void BrowseTag(Tag tag) => SetSearch($"tag:{tag.Name}");

    /// <summary>True when the sidebar entry for <paramref name="tag"/> is the active filter.</summary>
    private bool IsTagActive(Tag tag) =>
        NavigationState.SearchText.Equals($"tag:{tag.Name}", StringComparison.OrdinalIgnoreCase)
        && !NavigationState.IsMissingOnly
        && NavigationState.CurrentView == AppView.Files;

    private void OpenTagContextMenu(MouseEventArgs e, Tag tag)
    {
        ContextMenu.ShowTag(tag.Id, tag.Name, e.ClientX, e.ClientY, isKeyboardInvocation: false);
    }

    // Settings are saved from another window, so this can run on that window's thread.
    // Marshal to this window's dispatcher: a direct StateHasChanged here throws, and the
    // exception stops the save notice from reaching the other windows.
    private void OnSettingsChanged() => _ = InvokeAsync(StateHasChanged);

    protected override void OnInitialized()
    {
        RefreshData();
        NavigationState.OnChange += RefreshOnStateChanged;
        Library.LibraryChanged += RefreshData;
        Settings.SettingsChanged += OnSettingsChanged;
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_focusTagSearchInputAfterRender)
        {
            _focusTagSearchInputAfterRender = false;
            await _tagSearchInput.FocusAsync();
        }

        if (_focusTagSearchToggleAfterRender)
        {
            _focusTagSearchToggleAfterRender = false;
            await _tagSearchToggle.FocusAsync();
        }
    }

    private void RefreshData()
    {
        _ = Task.Run(async () =>
        {
            List<Tag> tags = Library.GetTags();
            await InvokeAsync(() =>
            {
                Tags = tags;
                StateHasChanged();
            });
        });
    }

    // NavigationState.OnChange can raise from flows that are off the render dispatcher; marshal.
    private void RefreshOnStateChanged() => _ = InvokeAsync(StateHasChanged);

    private void ToggleTagSearch()
    {
        if (IsTagSearchOpen)
        {
            IsTagSearchOpen = false;
            TagFilter = string.Empty;
            _focusTagSearchInputAfterRender = false;
            return;
        }

        IsTagSearchOpen = true;
        _focusTagSearchInputAfterRender = true;
        _focusTagSearchToggleAfterRender = false;
    }

    private void HandleTagSearchKeyDown(KeyboardEventArgs args)
    {
        if (args.Key == "Escape")
        {
            IsTagSearchOpen = false;
            TagFilter = string.Empty;
            _focusTagSearchInputAfterRender = false;
            _focusTagSearchToggleAfterRender = true;
        }
    }

    private void ClearTagFilter()
    {
        TagFilter = string.Empty;
        _focusTagSearchInputAfterRender = true;
    }

    private void SetSearch(string text)
    {
        NavigationState.SetSearch(text);
    }

    public void Dispose()
    {
        NavigationState.OnChange -= RefreshOnStateChanged;
        Library.LibraryChanged -= RefreshData;
        Settings.SettingsChanged -= OnSettingsChanged;
    }
}
