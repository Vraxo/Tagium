using Tagium.Core.Files;
using Tagium.Core.Library;
using Tagium.Core.Tags;

namespace Tagium.SharpGpui;

/// <summary>
/// Owns workspace navigation and library filter state. Rendering components consume
/// this state through properties; they do not share mutable fields with the shell.
/// </summary>
public sealed class ShellNavigationState
{
    public AppView CurrentView { get; private set; } = AppView.Files;
    public string ActiveSection { get; private set; } = "All Media";
    public string? ActiveFolderPath { get; private set; }
    public Guid? ActiveTagId { get; private set; }
    public string SearchQuery { get; private set; } = "";
    public bool MissingOnly { get; private set; }

    /// <summary>
    /// Raised for navigation commands, not for each keystroke in the library search.
    /// The shell uses it to move focus out of text inputs after a navigation action.
    /// </summary>
    public event Action? Navigated;

    public void SwitchView(AppView view)
    {
        CurrentView = view;
        ActiveSection = view == AppView.Tags ? "Tag Graph" : "All Media";
        NotifyNavigated();
    }

    public void ShowAllFiles()
    {
        CurrentView = AppView.Files;
        ActiveSection = "All Media";
        ActiveFolderPath = null;
        ActiveTagId = null;
        MissingOnly = false;
        SearchQuery = "";
        NotifyNavigated();
    }

    public void ShowMissingFiles()
    {
        CurrentView = AppView.Files;
        ActiveSection = "Missing Files";
        ActiveFolderPath = null;
        ActiveTagId = null;
        MissingOnly = true;
        SearchQuery = "";
        NotifyNavigated();
    }

    public void SelectFolder(FolderNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        CurrentView = AppView.Folders;
        ActiveSection = "All Media";
        ActiveFolderPath = node.Path;
        ActiveTagId = null;
        MissingOnly = false;
        SearchQuery = "";
        NotifyNavigated();
    }

    public void SelectTag(Tag tag)
    {
        ArgumentNullException.ThrowIfNull(tag);
        CurrentView = AppView.Files;
        ActiveSection = "All Media";
        ActiveFolderPath = null;
        MissingOnly = false;
        ActiveTagId = tag.Id;
        SearchQuery = $"tag:{tag.Name}";
        NotifyNavigated();
    }

    /// <summary>
    /// Selects a GPUI tool or quick view. Quick views reset conflicting sidebar
    /// filters; tool views preserve the current library query.
    /// </summary>
    public void SetActiveSection(string section, AppView view, bool resetFilters = false)
    {
        ActiveSection = section;
        CurrentView = view;
        if (resetFilters)
        {
            ActiveFolderPath = null;
            ActiveTagId = null;
            MissingOnly = false;
            SearchQuery = "";
        }
        NotifyNavigated();
    }

    /// <summary>Sets the main query while preserving the existing manual-search semantics.</summary>
    public void SetSearch(string? value)
    {
        value ??= "";
        if (SearchQuery == value)
        {
            return;
        }

        SearchQuery = value;
        PrepareManualSearch();
    }

    /// <summary>Clears the main search text without discarding unrelated workspace filters.</summary>
    public void ClearSearch()
    {
        SearchQuery = "";
        ActiveTagId = null;
    }

    public void BackspaceSearch()
    {
        if (SearchQuery.Length > 0)
        {
            SearchQuery = SearchQuery[..^1];
        }
        PrepareManualSearch();
    }

    public void AppendSearch(string value)
    {
        SearchQuery += value;
        PrepareManualSearch();
    }

    private void PrepareManualSearch()
    {
        ActiveTagId = null;
        MissingOnly = false;
        ActiveFolderPath = null;
        CurrentView = AppView.Files;
        ActiveSection = "All Media";
    }

    private void NotifyNavigated() => Navigated?.Invoke();
}
