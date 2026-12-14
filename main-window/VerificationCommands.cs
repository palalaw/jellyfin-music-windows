using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace JellyfinMusic;

// Command-line modes for automated verification. None of them read or write
// the user's saved connection, and none take the single-instance lock.
public static class VerificationCommands
{
    public static int Run(string[] args)
    {
        var app = new Application();
        if (args.Length >= 2)
        {
            switch (args[0])
            {
                case "--switch-test":
                    return RunHeadless(app, () => SwitchTest.RunAsync(args[1]));
                case "--library-test":
                    return RunHeadless(app, () => IntegrationTest.VerifyLibrariesAsync(args[1]));
                case "--integration-test":
                    return RunHeadless(app, () => IntegrationTest.RunAsync(args[1]));
            }
        }
        var window = new MainWindow(false);
        if (args.Length >= 2)
        {
            switch (args[0])
            {
                case "--ui-test":
                    return RunUiTest(app, window, args[1]);
                case "--render-live":
                    return RenderLive(app, window, args[1], args.Length > 2 ? args[2] : "albums");
                case "--render":
                    // Render our own WPF visual tree to an artifact without showing a window
                    // or interacting with the user's desktop.
                    window.PreparePreview(args.Length > 2 ? args[2] : "albums");
                    Render(window, args[1]);
                    app.Shutdown();
                    return 0;
            }
        }
        // Unrecognised arguments: show the window without persistence.
        app.Run(window);
        return 0;
    }

    private static int RunHeadless(Application app, Func<Task<int>> test)
    {
        app.Dispatcher.InvokeAsync(async () =>
        {
            int code = await test();
            app.Shutdown(code);
        });
        return app.Run();
    }

    private static int RunUiTest(Application app, MainWindow window, string reportPath)
    {
        app.Dispatcher.InvokeAsync(async () =>
        {
            int code = 1;
            try
            {
                var report = await window.VerifyNavigationAsync();
                await File.WriteAllTextAsync(
                    reportPath,
                    JsonSerializer.Serialize(
                        report,
                        new JsonSerializerOptions { WriteIndented = true }
                    )
                );
                code = report["passed"] is true ? 0 : 1;
            }
            catch (Exception e)
            {
                await File.WriteAllTextAsync(reportPath, e.GetType().Name + ": " + e.Message);
            }
            app.Shutdown(code);
        });
        return app.Run();
    }

    // Connects with the JFM_TEST_* environment variables and renders a real library page.
    private static int RenderLive(Application app, MainWindow window, string path, string page)
    {
        app.Dispatcher.InvokeAsync(async () =>
        {
            int code = 0;
            try
            {
                await window.ConnectAsync(
                    Environment.GetEnvironmentVariable("JFM_TEST_SERVER") ?? "",
                    Environment.GetEnvironmentVariable("JFM_TEST_USER") ?? "",
                    Environment.GetEnvironmentVariable("JFM_TEST_PASSWORD") ?? ""
                );
                await window.PrepareLivePreviewAsync(page);
                Layout(window);
                await Task.Delay(4000);
                Render(window, path);
            }
            catch
            {
                code = 1;
            }
            finally
            {
                await window.CloseConnectionAsync();
                app.Shutdown(code);
            }
        });
        return app.Run();
    }

    private static FrameworkElement Layout(MainWindow window)
    {
        var root = (FrameworkElement)window.Content;
        root.Measure(new Size(1280, 820));
        root.Arrange(new Rect(0, 0, 1280, 820));
        root.UpdateLayout();
        return root;
    }

    private static void Render(MainWindow window, string path)
    {
        var root = Layout(window);
        var bitmap = new RenderTargetBitmap(1280, 820, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(root);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(path);
        png.Save(file);
    }
}
