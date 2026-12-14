using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace JellyfinMusic;

public partial class MainWindow
{
    private double CurrentOffset =>
        AlbumHost.Visibility == Visibility.Visible && AlbumHost.Content is AlbumBrowser browser
            ? browser.Offset
            : PageScroll.VerticalOffset;

    private NavigationState Capture() =>
        new(view, selectedAlbum?.Id, Search.Text, libraryId, CurrentOffset);

    private void SetQuery(string text)
    {
        suppressControls = true;
        Search.Text = text;
        lastQuery = text;
        suppressControls = false;
    }

    private void Navigate(string target, bool remember = true)
    {
        if (loadingLibrary)
            return;
        if (remember && (target != view || selectedAlbum is not null || Search.Text.Length > 0))
            history.Push(Capture());
        view = target;
        selectedAlbum = null;
        SetQuery("");
        RenderPage();
    }

    private void Back_Click(object sender, RoutedEventArgs e) => GoBack();

    private void GoBack()
    {
        if (loadingLibrary || history.Pop() is not { } state)
            return;
        libraryId = state.LibraryId;
        if (libraryCache.TryGetValue(libraryId, out var cached))
            albums = cached;
        suppressControls = true;
        LibrarySelector.SelectedValue = libraryId;
        suppressControls = false;
        view = state.View;
        SetQuery(state.Query);
        selectedAlbum = albums.FirstOrDefault(a => a.Id == state.AlbumId);
        ConnectionDetail.Text = $"{albums.Count} アルバム";
        RenderPage(state.ScrollOffset);
    }

    private void Albums_Click(object sender, RoutedEventArgs e) => Navigate(AlbumsView);

    private void Favorites_Click(object sender, RoutedEventArgs e) => Navigate(FavoritesView);

    private void Queue_Click(object sender, RoutedEventArgs e) => Navigate(QueueView);

    private void Settings_Click(object sender, RoutedEventArgs e) => Navigate(SettingsView);

    private void Search_Changed(object sender, TextChangedEventArgs e)
    {
        if (ready && !suppressControls)
        {
            if (selectedAlbum is not null)
                history.Push(Capture() with { Query = lastQuery });
            lastQuery = Search.Text;
            selectedAlbum = null;
            RenderPage();
        }
    }

    private void RenderPage(double offset = 0)
    {
        if (!ready || closed)
            return;
        int version = ++renderVersion;
        Dispatcher.BeginInvoke(
            DispatcherPriority.Loaded,
            new Action(() =>
            {
                if (version == renderVersion && PageScroll.Visibility == Visibility.Visible)
                    PageScroll.ScrollToVerticalOffset(offset);
            })
        );
        pageCancellation.Cancel();
        pageCancellation.Dispose();
        pageCancellation = new();
        Page.Children.Clear();
        trackRows.Clear();
        HeaderPanel.Visibility = Visibility.Visible;
        AlbumHost.Content = null;
        AlbumHost.Visibility = Visibility.Collapsed;
        PageScroll.Visibility = Visibility.Visible;
        Search.IsEnabled = view is not QueueView and not SettingsView && !loadingLibrary;
        Back.IsEnabled = history.CanGoBack && !loadingLibrary;
        PageScroll.ScrollToVerticalOffset(offset);
        HighlightNavigation();
        SortSelector.Visibility = Visibility.Collapsed;
        SaveViewPreference();
        if (view == SettingsView)
        {
            RenderSettings();
            return;
        }
        if (view == QueueView)
        {
            RenderQueue();
            return;
        }
        if (selectedAlbum is not null)
        {
            RenderAlbum(selectedAlbum);
            return;
        }
        RenderAlbumList(offset);
    }

    private void HighlightNavigation()
    {
        foreach (
            var (tab, name) in new[]
            {
                (AlbumsNav, AlbumsView),
                (FavoritesNav, FavoritesView),
                (QueueNav, QueueView),
            }
        )
        {
            tab.Background = view == name ? Tone("Selected") : Brushes.Transparent;
            tab.Foreground = Tone(view == name ? "Accent" : "Muted");
        }
        SettingsNav.Background = view == SettingsView ? Tone("Selected") : Brushes.Transparent;
        SettingsNav.Foreground = Tone(view == SettingsView ? "Accent" : "Text");
    }

    private void RenderQueue()
    {
        queueRevision = playback.Revision;
        queueCount = playback.Queue.Count;
        Heading.Text = "再生キュー";
        Subtitle.Text = $"{playback.Queue.Count} 曲";
        RenderTracks(playback.Queue, true);
    }

    private void RenderAlbumList(double offset)
    {
        var query = Search.Text.Trim();
        SortSelector.Visibility = Visibility.Visible;
        var filtered = Sorted(
                albums.Where(a =>
                    (view != FavoritesView || a.IsFavorite)
                    && (
                        a.Title.Contains(query, StringComparison.OrdinalIgnoreCase)
                        || a.Artist.Contains(query, StringComparison.OrdinalIgnoreCase)
                    )
                )
            )
            .ToArray();
        Heading.Text = view == FavoritesView ? "お気に入りのアルバム" : "アルバム";
        Subtitle.Text = $"{filtered.Length} アルバム";
        if (filtered.Length == 0)
        {
            var empty = Label(
                query.Length > 0 ? "一致するアルバムがありません。"
                    : view == FavoritesView ? "お気に入りのアルバムはありません。"
                    : client is null && !demo ? "Jellyfinに接続してください。"
                    : "アルバムがありません。",
                14,
                "Muted"
            );
            empty.Margin = new Thickness(2, 0, 0, 16);
            Page.Children.Add(empty);
            if (client is null && !demo)
                Page.Children.Add(ActionButton("接続設定", () => Navigate(SettingsView), true));
        }
        if (filtered.Length > 0)
            RenderAlbums(filtered, offset);
    }

    private const int WM_APPCOMMAND = 0x0319;

    // Back: BrowserBack / Alt+Left keys, mouse XButton1, the BrowseBack command
    // and WM_APPCOMMAND from media keyboards. Ctrl+F focuses the search box.
    private void HookBackNavigation()
    {
        PreviewKeyDown += (_, e) =>
        {
            if (BackInput.IsBack(e.Key, e.SystemKey, Keyboard.Modifiers))
            {
                GoBack();
                e.Handled = true;
                return;
            }
            if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control)
            {
                if (!Search.IsEnabled)
                    Navigate(AlbumsView);
                Search.Focus();
                Search.SelectAll();
                e.Handled = true;
            }
        };
        PreviewMouseUp += (_, e) =>
        {
            if (e.ChangedButton == MouseButton.XButton1)
            {
                GoBack();
                e.Handled = true;
            }
        };
        CommandBindings.Add(
            new CommandBinding(
                NavigationCommands.BrowseBack,
                (_, e) =>
                {
                    GoBack();
                    e.Handled = true;
                },
                (_, e) =>
                {
                    e.CanExecute = history.CanGoBack && !loadingLibrary;
                    e.Handled = true;
                }
            )
        );
        SourceInitialized += (_, _) =>
        {
            if (PresentationSource.FromVisual(this) is HwndSource source)
                source.AddHook(
                    (nint hwnd, int msg, nint wParam, nint lParam, ref bool handled) =>
                    {
                        if (msg == WM_APPCOMMAND && BackInput.IsBackAppCommand(lParam))
                        {
                            GoBack();
                            handled = true;
                            return (nint)1;
                        }
                        return nint.Zero;
                    }
                );
        };
    }
}
