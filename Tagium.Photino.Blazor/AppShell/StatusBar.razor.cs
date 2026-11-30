using Microsoft.AspNetCore.Components;
using Tagium.Core.Library;
using Tagium.Core.Metadata;
using Tagium.Core.Thumbnails;

namespace Tagium.Photino.Blazor.AppShell;

public partial class StatusBar : IDisposable
{
    private const string TagSyncEditedLabel = "Writing changes back to files";
    private const string TagSyncTagLabel = "Syncing physical files for the changed tag";

    /// <summary>Vertical distance between the bottom edges of stacked 3px tracks.</summary>
    private const int TrackStride = 5;

    /// <summary>Vertical distance between the bottom edges of stacked detail pills.</summary>
    private const int PillStride = 30;

    /// <summary>Gap between the bottom edge of the window and the lowest detail pill.</summary>
    private const int PillBottomBase = 10;

    [Inject] private LibraryScanService ScanService { get; set; } = default!;
    [Inject] private ThumbnailService ThumbnailService { get; set; } = default!;
    [Inject] private LibraryService Library { get; set; } = default!;

    private sealed record StatusOperation(string Class, string Label, string Icon, double Progress);

    private bool _scanInProgress;
    private int _scanProcessed;
    private int _scanTotal;
    private double _scanProgress;

    private bool _thumbnailQueueActive;
    private int _thumbnailProcessed;
    private int _thumbnailTotal;
    private double _thumbnailProgress;

    private bool _tagSyncInProgress;
    private int _tagSyncProcessed;
    private int _tagSyncTotal;
    private double _tagSyncProgress;
    private string _tagSyncReason = TagSyncEditedLabel;

    protected override void OnInitialized()
    {
        ScanService.ScanProgress += UpdateScanProgress;
        ScanService.ScanCompleted += HideScanProgress;
        ThumbnailService.QueueProgressChanged += UpdateThumbnailProgress;
        ThumbnailService.QueueCompleted += HideThumbnailProgress;
        Library.TagSyncProgress += UpdateTagSyncProgress;
        Library.TagSyncCompleted += HideTagSyncProgress;
    }

    /// <summary>
    /// Active operations in paint order (bottom-most first). Each active operation renders a thin
    /// track at the window's bottom edge plus a floating detail pill stacked above the previous one.
    /// </summary>
    private List<StatusOperation> GetActiveOperations()
    {
        List<StatusOperation> operations = [];

        if (_scanInProgress)
        {
            operations.Add(new StatusOperation(
                "scan-op",
                $"Scanning library… {_scanProcessed} / {_scanTotal}",
                "fa-magnifying-glass",
                _scanProgress));
        }

        if (_thumbnailQueueActive)
        {
            operations.Add(new StatusOperation(
                "thumbnail-op",
                $"Generating thumbnails… {_thumbnailProcessed} / {_thumbnailTotal}",
                "fa-image",
                _thumbnailProgress));
        }

        if (_tagSyncInProgress)
        {
            operations.Add(new StatusOperation(
                "tag-sync-op",
                $"{_tagSyncReason}… {_tagSyncProcessed} / {_tagSyncTotal}",
                "fa-arrows-rotate",
                _tagSyncProgress));
        }

        return operations;
    }

    private void UpdateScanProgress(int current, int total)
    {
        _ = InvokeAsync(() =>
        {
            _scanInProgress = true;
            _scanProcessed = current;
            _scanTotal = total;
            _scanProgress = total > 0 ? (double)current / total * 100 : 0;
            StateHasChanged();
        });
    }

    private void HideScanProgress()
    {
        _ = InvokeAsync(() =>
        {
            _scanInProgress = false;
            _scanProcessed = 0;
            _scanTotal = 0;
            _scanProgress = 0;
            StateHasChanged();
        });
    }

    private void UpdateThumbnailProgress(int processed, int total)
    {
        _ = InvokeAsync(() =>
        {
            _thumbnailQueueActive = true;
            _thumbnailProcessed = processed;
            _thumbnailTotal = total;
            _thumbnailProgress = total > 0 ? (double)processed / total * 100 : 0;
            StateHasChanged();
        });
    }

    private void HideThumbnailProgress()
    {
        _ = InvokeAsync(() =>
        {
            _thumbnailQueueActive = false;
            _thumbnailProcessed = 0;
            _thumbnailTotal = 0;
            _thumbnailProgress = 0;
            StateHasChanged();
        });
    }

    private void UpdateTagSyncProgress(int current, int total, FileSyncBatch? finishedBatch)
    {
        // A named batch is the one that just finished; the label belongs to whatever is draining now.
        if (finishedBatch.HasValue)
        {
            return;
        }

        _ = InvokeAsync(() =>
        {
            _tagSyncInProgress = true;
            _tagSyncProcessed = current;
            _tagSyncTotal = total;
            _tagSyncProgress = total > 0 ? (double)current / total * 100 : 0;
            _tagSyncReason = Library.TagSyncBatch switch
            {
                FileSyncBatch.TagUpdated => TagSyncTagLabel,
                _ => TagSyncEditedLabel
            };
            StateHasChanged();
        });
    }

    private void HideTagSyncProgress()
    {
        _ = InvokeAsync(() =>
        {
            _tagSyncInProgress = false;
            _tagSyncProcessed = 0;
            _tagSyncTotal = 0;
            _tagSyncProgress = 0;
            StateHasChanged();
        });
    }

    public void Dispose()
    {
        ScanService.ScanProgress -= UpdateScanProgress;
        ScanService.ScanCompleted -= HideScanProgress;
        ThumbnailService.QueueProgressChanged -= UpdateThumbnailProgress;
        ThumbnailService.QueueCompleted -= HideThumbnailProgress;
        Library.TagSyncProgress -= UpdateTagSyncProgress;
        Library.TagSyncCompleted -= HideTagSyncProgress;
    }
}
