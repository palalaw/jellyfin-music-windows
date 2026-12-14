using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace JellyfinMusic;

public partial class MainWindow
{
    private void RenderSettings()
    {
        Heading.Text = "設定";
        Subtitle.Text = AppInfo.Version;
        AddSection("Jellyfin");
        if (client is not null)
            AddConnectedActions();
        else
            AddLoginForm();
        if (store is not null)
        {
            AddSection("保存データ");
            AddStorageActions(store);
        }
        AddSection("タスクバー");
        AddTaskbarSettings();
        AddSection("アプリ");
        Page.Children.Add(ActionButton("完全終了", ExitApplication));
    }

    private void AddSection(string title)
    {
        var heading = Label(title, 12, "Faint");
        heading.FontWeight = FontWeights.SemiBold;
        heading.Margin = new Thickness(0, Page.Children.Count == 0 ? 0 : 22, 0, 12);
        Page.Children.Add(heading);
    }

    private static WrapPanel ButtonRow(params Button[] buttons)
    {
        var row = new WrapPanel();
        foreach (var button in buttons)
            row.Children.Add(button);
        return row;
    }

    private void AddConnectedActions()
    {
        var status = Label("接続済み", 15, "Accent");
        status.Margin = new Thickness(0, 0, 0, 12);
        Page.Children.Add(status);
        Page.Children.Add(
            ButtonRow(
                ActionButton("ライブラリを更新", () => _ = RunAsync(ReloadLibraryAsync)),
                ActionButton("ログアウト・保存情報を削除", () => _ = RunAsync(DisconnectAsync))
            )
        );
    }

    private void AddLoginForm()
    {
        var form = new StackPanel { Width = 420, HorizontalAlignment = HorizontalAlignment.Left };
        var address = new TextBox { Margin = new Thickness(0, 6, 0, 14) };
        var username = new TextBox { Margin = new Thickness(0, 6, 0, 14) };
        address.Text = savedConnection?.Address ?? "";
        username.Text = savedConnection?.Username ?? "";
        var password = new PasswordBox { Margin = new Thickness(0, 6, 0, 16) };
        AutomationProperties.SetName(address, "サーバーURL");
        AutomationProperties.SetName(username, "ユーザー名");
        AutomationProperties.SetName(password, "パスワード");
        form.Children.Add(Label("サーバーURL", 12, "Muted"));
        form.Children.Add(address);
        form.Children.Add(Label("ユーザー名", 12, "Muted"));
        form.Children.Add(username);
        form.Children.Add(Label("パスワード", 12, "Muted"));
        form.Children.Add(password);
        var connect = ActionButton("接続", () => { }, true);
        connect.IsEnabled = !connecting;
        connect.Click += async (_, _) =>
        {
            if (connecting)
                return;
            connecting = true;
            connect.IsEnabled = false;
            Notice.Text = "接続中…";
            await RunAsync(() => ConnectAsync(address.Text, username.Text, password.Password));
            password.Clear();
            connecting = false;
            connect.IsEnabled = true;
        };
        form.Children.Add(ButtonRow(connect, ActionButton("デモを表示（音声なし）", LoadDemo)));
        var note = Label(
            "接続情報を保存します。パスワードは保存せず、認証トークンをWindowsで暗号化します。",
            12,
            "Faint"
        );
        note.TextWrapping = TextWrapping.Wrap;
        note.Margin = new Thickness(0, 6, 0, 0);
        form.Children.Add(note);
        Page.Children.Add(form);
    }

    private void AddStorageActions(LocalStore local)
    {
        var row = ButtonRow(ActionButton("画像キャッシュを削除", () =>
            {
                pageCancellation.Cancel();
                local.ClearArtwork();
                imageCache.Clear();
                Notice.Text = "画像キャッシュを削除しました。";
            }));
        if (client is null)
            row.Children.Add(ActionButton("保存した接続情報を削除", () =>
                {
                    local.Forget();
                    savedConnection = null;
                    RenderPage();
                }));
        Page.Children.Add(row);
    }

    private void AddTaskbarSettings()
    {
        var toggle = new CheckBox
        {
            Content = "タスクバー内UIを表示（試験版）",
            IsChecked = taskbarVisible,
            Margin = new Thickness(0, 0, 0, 10),
        };
        toggle.Checked += async (_, _) =>
        {
            taskbarVisible = true;
            SaveTaskbarPreference();
            PublishTaskbar();
            await taskbarRuntime.StartAsync();
        };
        toggle.Unchecked += (_, _) =>
        {
            taskbarVisible = false;
            SaveTaskbarPreference();
            PublishTaskbar();
        };
        Page.Children.Add(toggle);
        taskbarStatus = Label(
            taskbar?.Connected == true ? "タスクバー側と通信中" : "タスクバー側：未接続",
            12,
            "Muted"
        );
        Page.Children.Add(taskbarStatus);
        var note = Label(
            taskbarRuntime.Available
                ? "タスクバー連携を同梱しています。UI配置済みの場合のみ × で常駐します。"
                : "試験版の連携DLLが必要です。UI配置済みの場合のみ × で常駐します。",
            12,
            "Faint"
        );
        note.Margin = new Thickness(0, 4, 0, 12);
        Page.Children.Add(note);
        Page.Children.Add(
            ActionButton("タスクバー通信を自己テスト", () =>
                _ = RunAsync(async () =>
                {
                    await TaskbarBridgeTest.RunAsync();
                    Notice.Text = "タスクバー通信の自己テスト：成功（Explorer表示は別途検証）";
                })
            )
        );
    }
}
