using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace JellyfinMusic;

public partial class MainWindow
{
    private FrameworkElement Artwork(Album album, double size, double radius)
    {
        var grid = new Grid
        {
            Width = size,
            Height = size,
            Background = Ink(album.Color),
            Clip = new RectangleGeometry(new Rect(0, 0, size, size), radius, radius),
        };
        var symbol = Label("♪", size * .32);
        symbol.Opacity = .75;
        symbol.VerticalAlignment = VerticalAlignment.Center;
        symbol.HorizontalAlignment = HorizontalAlignment.Center;
        grid.Children.Add(symbol);
        if (client is not null && !string.IsNullOrEmpty(album.ImageTag))
        {
            var image = new Image { Stretch = Stretch.UniformToFill };
            grid.Children.Add(image);
            _ = LoadArtworkAsync(image, album, client, pageCancellation.Token);
        }
        return grid;
    }

    private async Task LoadArtworkAsync(
        Image target,
        Album album,
        JellyfinClient source,
        CancellationToken ct
    )
    {
        try
        {
            if (imageCache.TryGetValue(album.Id, out var cached))
            {
                target.Source = cached;
                return;
            }
            await imageSlots.WaitAsync(ct);
            try
            {
                var key = store?.ArtworkKey(
                    source.Profile.Address.AbsoluteUri,
                    source.Export("").UserId,
                    album
                );
                var bytes = key is null ? null : store!.ReadArtwork(key);
                if (bytes is null)
                {
                    bytes = await source.GetArtworkAsync(album, ct);
                    ct.ThrowIfCancellationRequested();
                    if (key is not null)
                        store!.WriteArtwork(key, bytes);
                }
                ct.ThrowIfCancellationRequested();
                using var stream = new MemoryStream(bytes);
                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.StreamSource = stream;
                image.EndInit();
                image.Freeze();
                if (imageCache.Count >= 96)
                    imageCache.Clear();
                imageCache[album.Id] = image;
                target.Source = image;
            }
            finally
            {
                imageSlots.Release();
            }
        }
        catch
        { /* Missing artwork must not prevent browsing. */
        }
    }

    private void RefreshNowArtwork(Track? track)
    {
        var album = track is null
            ? null
            : libraryCache
                .Values.SelectMany(items => items)
                .Concat(albums)
                .FirstOrDefault(a => a.Id == track.AlbumId);
        var key = track is null
            ? null
            : $"{client?.Profile.Address}|{track.AlbumId}|{album?.ImageTag}";
        if (key == nowArtKey)
            return;
        nowArtKey = key;
        nowArtCancellation.Cancel();
        nowArtCancellation.Dispose();
        nowArtCancellation = new();
        // Separate from page cancellation: navigating must not interrupt the player cover.
        var grid = new Grid { Clip = new RectangleGeometry(new Rect(0, 0, 56, 56), 9, 9) };
        var fallback = Label("♪", 24, "Muted");
        fallback.HorizontalAlignment = HorizontalAlignment.Center;
        fallback.VerticalAlignment = VerticalAlignment.Center;
        grid.Children.Add(fallback);
        NowArt.Child = grid;
        NowArt.ToolTip = track?.Album;
        if (track is null || client is null || string.IsNullOrEmpty(track.AlbumId))
            return;
        album ??= new Album(track.AlbumId, track.Album, track.Artist, 0, "", track.Color, "", []);
        var image = new Image { Stretch = Stretch.UniformToFill };
        grid.Children.Add(image);
        _ = LoadArtworkAsync(image, album, client, nowArtCancellation.Token);
    }
}
