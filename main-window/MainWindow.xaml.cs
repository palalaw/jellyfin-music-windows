using System.Net.Http;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace JellyfinMusic;

// The window is split across MainWindow.*.cs by concern:
//   Navigation  page switching, back history, RenderPage
//   Library     library switching, album loading, favorites
//   Pages       album grid, album detail and track rows
//   Settings    settings page
//   Connection  connect / disconnect / demo mode
//   Player      bottom player bar
//   Artwork     cover loading and caching
//   Taskbar     taskbar bridge and its status
//   Widgets     small control factories
//   Preview     off-screen rendering for verification
public partial class MainWindow : Window
{
    private const string AlbumsView = "albums";
    private const string FavoritesView = "favorites";
    private const string QueueView = "queue";
    private const string SettingsView = "settings";

    private readonly LocalStore? store;
    private TaskbarBridge? taskbar;
    private readonly TaskbarRuntime taskbarRuntime = new();
    private bool taskbarVisible,
        exitRequested;
    private TextBlock? taskbarStatus;
    private SavedConnection? savedConnection;
    private List<Album> albums = [];
    private readonly PlaybackSession playback = new();
    private JellyfinClient? client;
    private AudioPlayback? audio;
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly SemaphoreSlim imageSlots = new(4);
    private readonly Dictionary<string, BitmapSource> imageCache = [];
    private CancellationTokenSource pageCancellation = new();
    private CancellationTokenSource nowArtCancellation = new();
    private string? nowArtKey;
    private string view = AlbumsView;
    private bool refreshing,
        ready,
        demo,
        connecting,
        closed,
        seekDragging;
    private readonly NavigationHistory history = new();
    private readonly Dictionary<string, List<Album>> libraryCache = [];
    private string libraryId = "";
    private bool suppressControls,
        loadingLibrary;
    private string lastQuery = "";
    private int renderVersion;
    private long queueRevision = -1;
    private int queueCount = -1;
    private Album? selectedAlbum;

    public MainWindow(bool persistent = false)
    {
        InitializeComponent();
        ready = true;
        ApplyIcons();
        HookSeekDrag();
        if (persistent)
        {
            store = new LocalStore();
            try
            {
                savedConnection = store.Load();
            }
            catch
            {
                Notice.Text = "保存した接続情報を読み込めません。再ログインしてください。";
            }
            taskbar = new TaskbarBridge(HandleTaskbarCommandAsync);
            LoadViewPreference();
            restoringSession = savedConnection is not null;
        }
        SetSortOptions();
        Closing += OnClosing;
        playback.Changed += RefreshPlayback;
        timer.Tick += OnTimerTick;
        timer.Start();
        Closed += OnClosed;
        HookBackNavigation();
        SourceInitialized += (_, _) => UseDarkTitleBar();
        SetLibraryOptions([]);
        RenderPage();
        RefreshPlayback();
        if (savedConnection is not null)
            Loaded += ReconnectOnLoaded;
        if (persistent)
        {
            taskbarVisible = PlayerPreferences.LoadTaskbar(taskbarRuntime.Available);
            Loaded += StartTaskbarOnLoaded;
        }
    }

    private void ApplyIcons()
    {
        foreach (
            var (button, icon, label) in new[]
            {
                (SettingsNav, "settings", "設定"),
                (Back, "back", "戻る"),
                (ShuffleButton, "shuffle", "シャッフル"),
                (PrevButton, "previous", "前の曲"),
                (NextButton, "next", "次の曲"),
                (AlbumLoopButton, "albumLoop", "アルバムループ"),
                (TrackLoopButton, "trackLoop", "1曲ループ"),
                (QueueButton, "queue", "キューを開く"),
            }
        )
            PlayerIcons.Set(button, icon, label);
        VolumeIcon.Content = PlayerIcons.Create("volume", 18);
        VolumeIcon.ToolTip = "音量";
    }

    private void HookSeekDrag()
    {
        Seek.AddHandler(
            Thumb.DragStartedEvent,
            new DragStartedEventHandler((_, _) => seekDragging = true)
        );
        Seek.AddHandler(
            Thumb.DragCompletedEvent,
            new DragCompletedEventHandler(
                (_, _) =>
                {
                    seekDragging = false;
                    playback.Seek(Seek.Value);
                }
            )
        );
    }

    // With the taskbar UI in place, closing the window only hides it.
    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (!exitRequested && taskbarVisible && taskbar?.DisplayReady == true)
        {
            e.Cancel = true;
            Hide();
        }
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        closed = true;
        taskbar?.Dispose();
        pageCancellation.Cancel();
        nowArtCancellation.Cancel();
        nowArtCancellation.Dispose();
        timer.Stop();
        audio?.Dispose();
        client?.Dispose();
    }

    private void OnTimerTick(object? sender, EventArgs e)
    {
        if (demo)
            playback.Tick(1);
        RefreshTaskbarStatus();
        ShowWindowIfTaskbarLost();
    }

    private async void ReconnectOnLoaded(object sender, RoutedEventArgs e)
    {
        if (client is null && !connecting)
        {
            connecting = true;
            await RunAsync(() =>
                ConnectAsync(
                    savedConnection!.Address,
                    savedConnection.Username,
                    "",
                    savedConnection
                )
            );
            connecting = false;
            await RunAsync(RestoreSessionAsync);
            if (view == SettingsView)
                RenderPage(CurrentOffset);
        }
        restoringSession = false;
        SaveViewPreference();
    }

    // Runs a UI-triggered operation and reports failures in the notice line.
    private async Task RunAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (OperationCanceledException)
        {
            if (!closed)
                Notice.Text = "通信がタイムアウトしました。再試行してください。";
        }
        catch (ArgumentException e)
        {
            if (!closed)
                Notice.Text = e.Message;
        }
        catch (HttpRequestException)
        {
            if (!closed)
                Notice.Text = "通信に失敗しました。接続先・認証情報を確認してください。";
        }
        catch
        {
            if (!closed)
                Notice.Text = "処理に失敗しました。設定を確認して再試行してください。";
        }
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(
        nint hwnd,
        int attribute,
        ref int value,
        int size
    );

    // Matches the title bar to the dark window. Ignored where unsupported.
    private void UseDarkTitleBar()
    {
        const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        int enabled = 1;
        _ = DwmSetWindowAttribute(
            new WindowInteropHelper(this).Handle,
            DWMWA_USE_IMMERSIVE_DARK_MODE,
            ref enabled,
            sizeof(int)
        );
    }

    public void BringToFront()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }

    public void ExitApplication()
    {
        exitRequested = true;
        Close();
    }
}
