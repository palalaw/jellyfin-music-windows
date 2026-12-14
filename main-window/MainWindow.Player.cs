using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace JellyfinMusic;

public partial class MainWindow
{
    private void RefreshPlayback()
    {
        if (!ready || closed)
            return;
        PublishTaskbar();
        refreshing = true;
        var track = playback.Current;
        NowTitle.Text = track?.Title ?? "曲を選んでください";
        NowTitle.ToolTip = track?.Title;
        NowArtist.Text = track is null ? "" : track.Artist + (demo ? " · デモ" : "");
        NowArt.Background = track is null ? Tone("Raised") : Ink(track.Color);
        RefreshNowArtwork(track);
        PlayerIcons.Set(
            PlayButton,
            playback.IsPlaying ? "pause" : "play",
            playback.IsPlaying ? "一時停止" : "再生"
        );
        PlayButton.IsEnabled =
            PrevButton.IsEnabled =
            NextButton.IsEnabled =
            Seek.IsEnabled =
                track is not null;
        Seek.Maximum = track?.Seconds ?? 1;
        if (!seekDragging)
            Seek.Value = playback.Position;
        Elapsed.Text = TimeSpan.FromSeconds(playback.Position).ToString(@"m\:ss");
        Duration.Text = track?.Duration ?? "0:00";
        SetToggle(AlbumLoopButton, playback.Loop == LoopMode.Album);
        SetToggle(TrackLoopButton, playback.Loop == LoopMode.Track);
        AlbumLoopButton.ToolTip =
            playback.Loop == LoopMode.Album ? "アルバムループ：オン" : "アルバムループ：オフ";
        TrackLoopButton.ToolTip =
            playback.Loop == LoopMode.Track ? "1曲ループ：オン" : "1曲ループ：オフ";
        refreshing = false;
        HighlightCurrentTrack();
        if (
            view == QueueView
            && (queueRevision != playback.Revision || queueCount != playback.Queue.Count)
        )
            RenderPage(CurrentOffset);
    }

    private void Play_Click(object sender, RoutedEventArgs e) => playback.Toggle();

    private void Previous_Click(object sender, RoutedEventArgs e) => playback.Previous();

    private void Next_Click(object sender, RoutedEventArgs e) => playback.Next();

    private void Seek_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (ready && !refreshing)
            playback.Seek(e.NewValue);
    }

    private void Volume_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (ready)
            audio?.SetVolume(e.NewValue / 100);
    }

    private void Shuffle_Click(object sender, RoutedEventArgs e)
    {
        playback.Shuffle = !playback.Shuffle;
        SetToggle(ShuffleButton, playback.Shuffle);
        ShuffleButton.ToolTip = playback.Shuffle ? "シャッフル：オン" : "シャッフル：オフ";
    }

    private void AlbumLoop_Click(object sender, RoutedEventArgs e)
    {
        playback.Loop = playback.Loop == LoopMode.Album ? LoopMode.Off : LoopMode.Album;
        RefreshPlayback();
    }

    private void TrackLoop_Click(object sender, RoutedEventArgs e)
    {
        playback.Loop = playback.Loop == LoopMode.Track ? LoopMode.Off : LoopMode.Track;
        RefreshPlayback();
    }
}
