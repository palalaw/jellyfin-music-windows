using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace JellyfinMusic;

public partial class MainWindow
{
    // Title and number of each visible track row, to mark the one that is playing.
    private readonly List<(TextBlock Title, TextBlock Number, Func<bool> IsCurrent)> trackRows = [];

    private void RenderAlbums(IReadOnlyList<Album> items, double offset)
    {
        var browser = new AlbumBrowser(items, BuildAlbumCard);
        PageScroll.Visibility = Visibility.Collapsed;
        AlbumHost.Visibility = Visibility.Visible;
        AlbumHost.Content = browser;
        browser.RestoreOffset(offset);
    }

    private static string AlbumMeta(Album album, params string[] more) =>
        string.Join(
            " · ",
            new[] { album.Year > 0 ? album.Year.ToString() : "", album.Genre }
                .Concat(more)
                .Where(s => s.Length > 0)
        );

    private FrameworkElement BuildAlbumCard(Album album)
    {
        var cover = new Grid();
        cover.Children.Add(Artwork(album, AlbumBrowser.CoverSize, 10));
        if (album.IsFavorite)
            cover.Children.Add(FavoriteBadge());
        var overlay = CoverPlayOverlay(album);
        cover.Children.Add(overlay);
        var content = new StackPanel { Width = AlbumBrowser.CoverSize };
        content.Children.Add(cover);
        var title = Label(album.Title);
        title.FontWeight = FontWeights.SemiBold;
        title.Margin = new Thickness(1, 10, 1, 3);
        content.Children.Add(title);
        var artist = Label(album.Artist, 12, "Muted");
        artist.Margin = new Thickness(1, 0, 1, 0);
        content.Children.Add(artist);
        var meta = AlbumMeta(album);
        var card = new Button
        {
            Style = Look("Card"),
            Content = content,
            ToolTip =
                $"{album.Title} — {album.Artist}"
                + (meta.Length > 0 ? Environment.NewLine + meta : ""),
        };
        AutomationProperties.SetName(card, $"アルバム {album.Title}、{album.Artist}");
        card.Click += async (_, _) => await RunAsync(() => OpenAlbumAsync(album));
        card.MouseEnter += (_, _) => overlay.Visibility = Visibility.Visible;
        card.MouseLeave += (_, _) => overlay.Visibility = Visibility.Collapsed;
        return card;
    }

    // As in Jellyfin Web: pointing at a cover offers a play button that starts the
    // album at once; clicking anywhere else on the card opens the album.
    private FrameworkElement CoverPlayOverlay(Album album)
    {
        var play = new Button
        {
            Style = Look("PlayButton"),
            IsTabStop = false,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Chrome.SetRadius(play, new CornerRadius(23));
        PlayerIcons.Set(play, "play", $"{album.Title} を再生");
        play.Click += async (_, e) =>
        {
            e.Handled = true;
            await RunAsync(() => PlayAlbumAsync(album));
        };
        return new Border
        {
            CornerRadius = new CornerRadius(10),
            Background = new SolidColorBrush(Color.FromArgb(0x73, 0x0F, 0x11, 0x14)),
            Visibility = Visibility.Collapsed,
            Child = play,
        };
    }

    private FrameworkElement FavoriteBadge() =>
        new Border
        {
            Width = 26,
            Height = 26,
            CornerRadius = new CornerRadius(13),
            Background = new SolidColorBrush(Color.FromArgb(0xCC, 0x0F, 0x11, 0x14)),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, 7, 7),
            Child = new ContentControl
            {
                Foreground = Tone("Accent"),
                Focusable = false,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Content = PlayerIcons.Create("heartFilled", 13),
            },
        };

    private void RenderAlbum(Album album)
    {
        // The page shows its own title next to the cover.
        HeaderPanel.Visibility = Visibility.Collapsed;
        Heading.Text = album.Title;
        Subtitle.Text = $"{album.Artist}  ·  {album.Tracks.Count} 曲";

        var info = new StackPanel
        {
            Margin = new Thickness(28, 0, 0, 2),
            VerticalAlignment = VerticalAlignment.Bottom,
        };
        info.Children.Add(Label("アルバム", 12, "Faint"));
        var title = Label(album.Title, 30);
        title.FontWeight = FontWeights.Bold;
        title.Margin = new Thickness(0, 6, 0, 6);
        info.Children.Add(title);
        info.Children.Add(Label(album.Artist, 15, "Muted"));
        var minutes = (int)Math.Round(album.Tracks.Sum(t => t.Seconds) / 60.0);
        var meta = Label(
            AlbumMeta(
                album,
                album.Tracks.Count > 0 ? $"{album.Tracks.Count} 曲" : "",
                minutes > 0 ? $"{minutes} 分" : ""
            ),
            12,
            "Faint"
        );
        meta.Margin = new Thickness(0, 8, 0, 18);
        info.Children.Add(meta);
        info.Children.Add(BuildAlbumActions(album));

        var hero = new Grid { Margin = new Thickness(0, 4, 0, 26) };
        hero.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        hero.ColumnDefinitions.Add(new ColumnDefinition());
        hero.Children.Add(Artwork(album, 190, 14));
        Grid.SetColumn(info, 1);
        hero.Children.Add(info);
        Page.Children.Add(hero);
        RenderTracks(album.Tracks);
    }

    private StackPanel BuildAlbumActions(Album album)
    {
        var actions = new StackPanel { Orientation = Orientation.Horizontal };
        var play = CaptionButton(
            "play",
            "再生",
            demo ? "デモ再生" : "アルバムを再生",
            () =>
            {
                playback.RegisterAlbum(album.Tracks);
                playback.Play(album.Tracks);
            },
            true
        );
        play.IsEnabled = album.Tracks.Count > 0;
        actions.Children.Add(play);
        var add = CaptionButton("add", "キューに追加", "キューに追加", () =>
        {
            playback.RegisterAlbum(album.Tracks);
            playback.Enqueue(album.Tracks);
            Notice.Text = "キューに追加しました。";
        });
        add.IsEnabled = album.Tracks.Count > 0;
        actions.Children.Add(add);
        var favorite = IconButton(
            album.IsFavorite ? "heartFilled" : "heart",
            album.IsFavorite ? "お気に入りから解除" : "お気に入りに追加",
            () => { }
        );
        favorite.Foreground = Tone(album.IsFavorite ? "Accent" : "Text");
        favorite.Click += async (_, _) =>
        {
            favorite.IsEnabled = false;
            await RunAsync(() => ToggleFavoriteAsync(album));
            if (!closed)
                favorite.IsEnabled = true;
        };
        actions.Children.Add(favorite);
        return actions;
    }

    private void RenderTracks(IReadOnlyList<Track> tracks, bool queue = false)
    {
        if (tracks.Count == 0)
        {
            Page.Children.Add(Label(queue ? "キューは空です。" : "曲がありません。", 14, "Muted"));
            return;
        }
        for (var i = 0; i < tracks.Count; i++)
            Page.Children.Add(BuildTrackRow(tracks, i, queue));
        HighlightCurrentTrack();
    }

    // The whole row plays the track; the trailing icon adds to or removes from the queue.
    private Grid BuildTrackRow(IReadOnlyList<Track> tracks, int index, bool queue)
    {
        var track = tracks[index];
        var number = Label((index + 1).ToString(), 13, "Faint");
        number.VerticalAlignment = VerticalAlignment.Center;
        number.HorizontalAlignment = HorizontalAlignment.Center;
        var title = Label(track.Title);
        var meta = Label(queue ? $"{track.Artist} · {track.Album}" : track.Artist, 12, "Muted");
        meta.Margin = new Thickness(0, 3, 0, 0);
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(title);
        text.Children.Add(meta);
        Grid.SetColumn(text, 1);
        var duration = Label(track.Duration, 12, "Muted");
        duration.VerticalAlignment = VerticalAlignment.Center;
        duration.HorizontalAlignment = HorizontalAlignment.Right;
        Grid.SetColumn(duration, 2);

        var layout = new Grid();
        foreach (var width in new[] { 46, 0, 60, 56 })
            layout.ColumnDefinitions.Add(
                new ColumnDefinition
                {
                    Width =
                        width == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(width),
                }
            );
        layout.Children.Add(number);
        layout.Children.Add(text);
        layout.Children.Add(duration);
        var play = new Button
        {
            Style = Look("Row"),
            Content = layout,
            ToolTip = track.Title,
        };
        AutomationProperties.SetName(play, track.Title);
        play.Click += (_, _) =>
        {
            if (queue)
                playback.Select(index);
            else
            {
                playback.RegisterAlbum(tracks);
                playback.Play(tracks, index);
            }
        };

        var extra = IconButton(
            queue ? "remove" : "add",
            queue ? "キューから削除" : "キューに追加",
            () =>
            {
                if (queue)
                {
                    playback.Remove(index);
                    RenderPage();
                }
                else
                {
                    playback.RegisterAlbum(tracks);
                    playback.Enqueue([track]);
                    Notice.Text = "キューに追加しました。";
                }
            }
        );
        extra.Foreground = Tone("Muted");
        extra.HorizontalAlignment = HorizontalAlignment.Right;
        extra.VerticalAlignment = VerticalAlignment.Center;
        extra.Margin = new Thickness(0, 0, 9, 0);

        var row = new Grid { Margin = new Thickness(0, 0, 0, 2) };
        row.Children.Add(play);
        row.Children.Add(extra);
        trackRows.Add(
            (
                title,
                number,
                queue ? () => playback.Index == index : () => playback.Current?.Id == track.Id
            )
        );
        return row;
    }

    private void HighlightCurrentTrack()
    {
        foreach (var (title, number, isCurrent) in trackRows)
        {
            bool current = isCurrent();
            title.Foreground = Tone(current ? "Accent" : "Text");
            title.FontWeight = current ? FontWeights.SemiBold : FontWeights.Normal;
            number.Foreground = Tone(current ? "Accent" : "Faint");
        }
    }
}
