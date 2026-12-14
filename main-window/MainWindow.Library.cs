using System.Windows.Controls;

namespace JellyfinMusic;

public partial class MainWindow
{
    private void SetLibraryOptions(IReadOnlyList<MusicLibrary> choices)
    {
        suppressControls = true;
        LibrarySelector.ItemsSource = new[] { new MusicLibrary("", "すべての音楽ライブラリ") }
            .Concat(choices)
            .ToArray();
        LibrarySelector.SelectedValue = libraryId;
        LibrarySelector.IsEnabled = (client is not null || demo) && !loadingLibrary;
        suppressControls = false;
    }

    private async void Library_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (
            !ready
            || suppressControls
            || LibrarySelector.SelectedItem is not MusicLibrary selected
            || selected.Id == libraryId
        )
            return;
        await RunAsync(() => SwitchLibraryAsync(selected.Id));
        suppressControls = true;
        LibrarySelector.SelectedValue = libraryId;
        suppressControls = false;
    }

    private async Task SwitchLibraryAsync(string target)
    {
        if (loadingLibrary)
            return;
        var previous = Capture();
        var active = client;
        loadingLibrary = true;
        LibrarySelector.IsEnabled =
            Back.IsEnabled =
            Search.IsEnabled =
            PageScroll.IsEnabled =
            AlbumHost.IsEnabled =
                false;
        Notice.Text = "ライブラリを読み込み中…";
        try
        {
            var items =
                libraryCache.TryGetValue(target, out var cached) ? cached
                : active is not null ? (await active.GetAlbumsAsync(target)).ToList()
                : albums;
            if (active != client || closed)
                return;
            history.Push(previous);
            libraryId = target;
            albums = items;
            libraryCache[target] = items;
            selectedAlbum = null;
            SetQuery("");
            if (view != FavoritesView)
                view = AlbumsView;
            ConnectionDetail.Text = $"{albums.Count} アルバム";
            Notice.Text = demo ? "デモモード（音声なし）" : "";
        }
        finally
        {
            loadingLibrary = false;
            if (!closed)
            {
                LibrarySelector.IsEnabled = client is not null || demo;
                PageScroll.IsEnabled = AlbumHost.IsEnabled = true;
                RenderPage(libraryId == previous.LibraryId ? previous.ScrollOffset : 0);
            }
        }
    }

    private async Task OpenAlbumAsync(Album album)
    {
        if (loadingLibrary)
            return;
        history.Push(Capture());
        selectedAlbum = album;
        RenderPage();
        var active = client;
        var scope = libraryId;
        if (active is not null && album.Tracks.Count == 0)
        {
            Notice.Text = "曲を読み込み中…";
            var tracks = await active.GetTracksAsync(album);
            if (active != client || closed || scope != libraryId)
                return;
            album = (albums.FirstOrDefault(a => a.Id == album.Id) ?? album) with
            {
                Tracks = tracks,
            };
            ReplaceAlbum(album);
            playback.RegisterAlbum(tracks);
            if (selectedAlbum?.Id == album.Id)
            {
                selectedAlbum = album;
                RenderPage();
            }
            Notice.Text = "";
        }
    }

    // Plays an album straight from the list, loading its tracks first when needed.
    private async Task PlayAlbumAsync(Album album)
    {
        if (loadingLibrary)
            return;
        album = albums.FirstOrDefault(a => a.Id == album.Id) ?? album;
        var tracks = album.Tracks;
        var active = client;
        var scope = libraryId;
        if (active is not null && tracks.Count == 0)
        {
            Notice.Text = "曲を読み込み中…";
            tracks = await active.GetTracksAsync(album);
            if (active != client || closed || scope != libraryId)
                return;
            ReplaceAlbum(album with { Tracks = tracks });
            Notice.Text = "";
        }
        if (tracks.Count == 0)
        {
            Notice.Text = "曲がありません。";
            return;
        }
        playback.RegisterAlbum(tracks);
        playback.Play(tracks);
    }

    private async Task ReloadLibraryAsync()
    {
        var active = client!;
        var scope = libraryId;
        var data = await active.GetAlbumsAsync(scope);
        if (client != active || closed || scope != libraryId)
            return;
        albums = data.ToList();
        libraryCache[scope] = albums;
        Navigate(AlbumsView);
    }

    private void ReplaceAlbum(Album album)
    {
        foreach (var list in libraryCache.Values.Append(albums).Distinct())
        {
            int index = list.FindIndex(a => a.Id == album.Id);
            if (index >= 0)
                list[index] = album with
                {
                    Tracks = album.Tracks.Count > 0 ? album.Tracks : list[index].Tracks,
                };
        }
    }

    private async Task ToggleFavoriteAsync(Album album)
    {
        var active = client;
        bool favorite = active is null
            ? !album.IsFavorite
            : await active.SetFavoriteAsync(album.Id, !album.IsFavorite);
        if (active != client || closed)
            return;
        album = (albums.FirstOrDefault(a => a.Id == album.Id) ?? album) with
        {
            IsFavorite = favorite,
        };
        ReplaceAlbum(album);
        if (selectedAlbum?.Id == album.Id)
            selectedAlbum = album;
        Notice.Text = favorite ? "お気に入りに追加しました。" : "お気に入りから解除しました。";
        RenderPage();
    }
}
