namespace JellyfinMusic;

public partial class MainWindow
{
    public void PreparePreview(string page)
    {
        timer.Stop();
        LoadDemo();
        if (page == "album")
        {
            selectedAlbum = albums[0];
            playback.Loop = LoopMode.Album;
            playback.Play(selectedAlbum.Tracks);
            playback.Seek(74);
            playback.Toggle();
        }
        else
        {
            view = page;
            if (page == "favorites")
                albums[0] = albums[0] with { IsFavorite = true };
        }
        RenderPage();
    }

    public async Task PrepareLivePreviewAsync(string page)
    {
        if (page == "player" && albums.Count > 0)
        {
            await OpenAlbumAsync(
                albums.FirstOrDefault(a => !string.IsNullOrEmpty(a.ImageTag)) ?? albums[0]
            );
            // Visual verification only: no audio output or server playback session.
            audio?.Dispose();
            audio = null;
            playback.Play(selectedAlbum!.Tracks);
            playback.Toggle();
            Navigate(QueueView);
        }
        else if (page == "album" && albums.Count > 0)
            await OpenAlbumAsync(albums[0]);
        else
            Navigate(page == "favorites" ? FavoritesView : AlbumsView);
    }
}
