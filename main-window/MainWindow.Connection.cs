namespace JellyfinMusic;

public partial class MainWindow
{
    public async Task ConnectAsync(
        string address,
        string username,
        string password,
        SavedConnection? restore = null
    )
    {
        var next = new JellyfinClient(address);
        try
        {
            if (restore is null)
                await next.LoginAsync(username, password);
            else
                next.Restore(restore);
            var choices = await next.GetLibrariesAsync();
            var items = await next.GetAlbumsAsync();
            if (closed)
            {
                if (restore is null)
                    await next.LogoutAsync();
                next.Dispose();
                return;
            }
            if (store is not null)
            {
                var saved = next.Export(username);
                store.Save(saved);
                savedConnection = saved;
            }
            audio?.Dispose();
            var previous = client;
            client = next;
            demo = false;
            playback.Clear();
            audio = new(client, playback);
            audio.SetVolume(Volume.Value / 100);
            audio.Status += text => Notice.Text = text;
            albums = items.ToList();
            libraryId = "";
            libraryCache.Clear();
            libraryCache[libraryId] = albums;
            history.Clear();
            SetLibraryOptions(choices);
            imageCache.Clear();
            ConnectionStatus.Text = "接続済み";
            ConnectionStatus.Foreground = Tone("Accent");
            ConnectionDetail.Text = $"{albums.Count} アルバム";
            Notice.Text = "";
            Navigate(AlbumsView, false);
            if (previous is not null)
            {
                await previous.LogoutAsync();
                previous.Dispose();
            }
        }
        catch
        {
            if (restore is null)
                await next.LogoutAsync();
            next.Dispose();
            throw;
        }
    }

    private async Task DisconnectAsync()
    {
        store?.Forget();
        savedConnection = null;
        var old = client;
        client = null;
        audio?.Dispose();
        audio = null;
        playback.Clear();
        albums = [];
        demo = false;
        imageCache.Clear();
        libraryId = "";
        libraryCache.Clear();
        history.Clear();
        SetLibraryOptions([]);
        ConnectionStatus.Text = "未接続";
        ConnectionStatus.Foreground = Tone("Faint");
        ConnectionDetail.Text = "設定から接続";
        Notice.Text = "切断しました。";
        Navigate(SettingsView, false);
        if (old is not null)
        {
            await old.LogoutAsync();
            old.Dispose();
        }
    }

    private void LoadDemo()
    {
        if (client is not null)
            return;
        demo = true;
        albums = new DemoLibrary().Albums.ToList();
        foreach (var album in albums)
            playback.RegisterAlbum(album.Tracks);
        libraryId = "";
        libraryCache.Clear();
        libraryCache[""] = albums;
        history.Clear();
        SetLibraryOptions([new MusicLibrary("demo", "デモ")]);
        ConnectionStatus.Text = "デモ";
        ConnectionDetail.Text = "音声なし";
        Notice.Text = "デモモード（音声なし）";
        Navigate(AlbumsView, false);
    }

    public Task CloseConnectionAsync() => DisconnectAsync();
}
