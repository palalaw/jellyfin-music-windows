using System.Windows;
using System.Windows.Threading;

namespace JellyfinMusic;

public partial class MainWindow
{
    // Called on the bridge's pipe thread; the work itself runs on the UI thread.
    private async Task HandleTaskbarCommandAsync(int command, CancellationToken ct)
    {
        await Dispatcher.InvokeAsync(
            () =>
            {
                if (closed || !taskbarVisible)
                    return;
                switch (command)
                {
                    case TaskbarCommand.Previous:
                        Previous_Click(this, new RoutedEventArgs());
                        break;
                    case TaskbarCommand.TogglePlay:
                        playback.Toggle();
                        break;
                    case TaskbarCommand.Next:
                        playback.Next();
                        break;
                    case TaskbarCommand.ShowWindow:
                        BringToFront();
                        break;
                }
            },
            DispatcherPriority.Normal,
            ct
        );
    }

    private async void StartTaskbarOnLoaded(object sender, RoutedEventArgs e)
    {
        PublishTaskbar();
        if (taskbarVisible)
            await taskbarRuntime.StartAsync();
    }

    private void PublishTaskbar() =>
        taskbar?.Publish(
            new(
                taskbarVisible,
                playback.IsPlaying,
                playback.Current is not null,
                playback.Current?.Title ?? "曲を選んでください",
                playback.Current?.Artist ?? ""
            )
        );

    // The status line only exists while the settings page is shown.
    private void RefreshTaskbarStatus()
    {
        if (taskbarStatus is not null)
            taskbarStatus.Text = taskbarRuntime.Failure
                ?? (
                    taskbar?.Failure is not null
                        ? "タスクバー通信を開始できません（別の本体が起動している可能性があります）"
                    : taskbar?.DisplayReady == true ? "タスクバー内UI：配置済み"
                    : taskbar?.Connected == true ? "タスクバー側と通信中（UI未配置）"
                    : "タスクバー側：未接続"
                );
    }

    // A hidden window must come back when the taskbar UI that could restore it is gone.
    private void ShowWindowIfTaskbarLost()
    {
        if (taskbar is not null && !IsVisible && !taskbar.DisplayReady && !closed)
        {
            Show();
            WindowState = WindowState.Normal;
        }
    }

    private void SaveTaskbarPreference()
    {
        if (store is null)
            return;
        try
        {
            PlayerPreferences.SaveTaskbar(taskbarVisible);
        }
        catch
        {
            Notice.Text = "タスクバー表示の設定を保存できませんでした。";
        }
    }
}
