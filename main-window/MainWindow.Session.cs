using System.Windows;
using System.Windows.Controls;

namespace JellyfinMusic;

public enum AlbumSort
{
    Name,
    Artist,
    YearNewest,
    YearOldest,
    Added,
}

public sealed record SortChoice(AlbumSort Id, string Name);

// Album order, and remembering the tab, library and order between launches.
public partial class MainWindow
{
    private AlbumSort sort = AlbumSort.Name;

    // The last list tab shown; the queue and settings are not restored.
    private string listView = AlbumsView;

    // Library to reopen once the saved connection is back.
    private string startLibraryId = "";

    // True from startup until the saved connection has been restored, so the
    // intermediate pages do not overwrite what is about to be restored.
    private bool restoringSession;
    private ViewPreference? savedView;

    private void SetSortOptions()
    {
        suppressControls = true;
        SortSelector.ItemsSource = new SortChoice[]
        {
            new(AlbumSort.Name, "名前順"),
            new(AlbumSort.Artist, "アーティスト順"),
            new(AlbumSort.YearNewest, "新しい年から"),
            new(AlbumSort.YearOldest, "古い年から"),
            new(AlbumSort.Added, "追加が新しい順"),
        };
        SortSelector.SelectedValue = sort;
        suppressControls = false;
    }

    private void Sort_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (
            !ready
            || suppressControls
            || SortSelector.SelectedValue is not AlbumSort chosen
            || chosen == sort
        )
            return;
        sort = chosen;
        RenderPage();
    }

    // Name order is the server's sort-name order, in which the albums arrive.
    // The other orders are stable, so ties keep that order.
    private IEnumerable<Album> Sorted(IEnumerable<Album> items) =>
        sort switch
        {
            AlbumSort.Artist => items.OrderBy(
                a => a.Artist,
                StringComparer.CurrentCultureIgnoreCase
            ),
            AlbumSort.YearNewest => items.OrderByDescending(a => a.Year),
            AlbumSort.YearOldest => items.OrderBy(a => a.Year > 0 ? a.Year : int.MaxValue),
            AlbumSort.Added => items.OrderByDescending(a => a.Added ?? DateTime.MinValue),
            _ => items,
        };

    private void LoadViewPreference()
    {
        savedView = PlayerPreferences.LoadView();
        if (savedView is null)
            return;
        if (Enum.TryParse<AlbumSort>(savedView.Sort, out var saved))
            sort = saved;
        if (savedView.View == FavoritesView)
            view = listView = FavoritesView;
        startLibraryId = savedView.LibraryId;
    }

    // Called after the saved connection has been restored at startup.
    private async Task RestoreSessionAsync()
    {
        if (client is null)
            return;
        if (listView == FavoritesView)
            view = FavoritesView;
        if (
            startLibraryId.Length > 0
            && LibrarySelector.Items.OfType<MusicLibrary>().Any(l => l.Id == startLibraryId)
        )
        {
            await SwitchLibraryAsync(startLibraryId);
            suppressControls = true;
            LibrarySelector.SelectedValue = libraryId;
            suppressControls = false;
        }
        // Restoring is not something to go back from.
        history.Clear();
        RenderPage();
    }

    private void SaveViewPreference()
    {
        if (store is null || demo || restoringSession)
            return;
        if (view is AlbumsView or FavoritesView)
            listView = view;
        // While disconnected, keep the library that will be restored on reconnect.
        var current = new ViewPreference(
            listView,
            client is null ? startLibraryId : libraryId,
            sort.ToString()
        );
        if (current == savedView)
            return;
        try
        {
            PlayerPreferences.SaveView(current);
            savedView = current;
            startLibraryId = current.LibraryId;
        }
        catch
        { /* Not being able to remember the view must not interrupt browsing. */
        }
    }
}
