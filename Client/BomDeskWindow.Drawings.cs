using System.Windows;

namespace CertDesk.Client;

public partial class BomDeskWindow {
    private long drawingSelectionEpoch;

    private void RefreshDrawingAction(DraftPart row) {
        DrawingBtn.Visibility = embedded is not null && company is null ? Visibility.Visible : Visibility.Collapsed;
        DrawingBtn.IsEnabled = DrawingBtn.Visibility == Visibility.Visible && !offline && !editing && !working
            && doc is not null && row.Id.Length != 0 && rows.Contains(row);
    }

    private void DrawingClick(object sender, RoutedEventArgs e) {
        if (embedded is not { } repo || company is not null || blocked || offline || editing || working ||
            reviewState is not null || doc is not { } current || Sheet.SelectedItems.Count != 1 ||
            Sheet.SelectedItem is not DraftPart row || row.Id.Length == 0 || !rows.Contains(row)) return;

        var project = current.Id;
        var revision = current.Revision;
        var part = row.Id;
        var version = row.Version;
        var epoch = drawingSelectionEpoch;

        // Recheck the view after reading local storage and before presenting a modal for a selected row.
        bool StillCurrent() => IsLoaded && IsVisible && IsActive && working && !loading &&
            ReferenceEquals(embedded, repo) && company is null && !blocked && !offline && !editing &&
            reviewState is null && ReferenceEquals(doc, current) && current.Id == project &&
            current.Revision == revision && Sheet.SelectedItems.Count == 1 && ReferenceEquals(Sheet.SelectedItem, row) &&
            rows.Contains(row) && row.Id == part && row.Version == version && drawingSelectionEpoch == epoch;

        Dispatch(() => LocalDrawingWindow.Show(this, repo.Database.FilePath, project, revision, part, version,
            row.Number + " · " + row.Name, StillCurrent));
    }
}