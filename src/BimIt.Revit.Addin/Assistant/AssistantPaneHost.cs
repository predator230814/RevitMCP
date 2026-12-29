using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace BimIt.Revit.Addin.Assistant;

internal sealed class AssistantPaneHost : UserControl
{
    private readonly AssistantShell _shell;
    private readonly Grid _root = new();
    private readonly TextBlock _status = new()
    {
        TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(16),
        FontSize = 14,
        Text = "Open BIM-IT Assistant from the ribbon to start the local assistant.",
    };

    private WebView2? _webView;
    private volatile Window? _workspace;
    private readonly Button _return = new()
    {
        Content = "Return Assistant to pane",
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
        Padding = new Thickness(12, 6, 12, 6),
    };
    private CoreWebView2? _core;
    private int _initializeOnce;
    private int _disposed;
    private int _contentReady;
    private bool _openRequested;

    public AssistantPaneHost(AssistantShell shell)
    {
        ArgumentNullException.ThrowIfNull(shell);
        _shell = shell;
        _root.Children.Add(_status);
        _return.Click += (_, _) => _workspace?.Close();
        Content = _root;
        Loaded += OnLoaded;
    }

    public bool WebViewCreated => _webView is not null;

    public bool ContentReady => Volatile.Read(ref _contentReady) != 0;

    public void NotifyOpened()
    {
        _openRequested = true;
        TryCreateWebView();
    }

    public bool WorkspaceOpen => _workspace is not null;

    // Move the one initialized control. There is no second page, message source or composer.
    public bool OpenWorkspace()
    {
        if (_workspace is not null || _webView is null || !ContentReady)
        {
            return false;
        }

        var area = SystemParameters.WorkArea;
        var window = new Window
        {
            Title = "BIM-IT Workspace",
            Width = Math.Min(1440, area.Width * 0.9),
            Height = Math.Min(900, area.Height * 0.9),
            MinWidth = 860,
            MinHeight = 520,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
            ResizeMode = ResizeMode.CanResize,
            Background = System.Windows.Media.Brushes.Black,
        };
        _workspace = window;
        window.Closing += (_, _) => RestorePane(window);
        try
        {
            _root.Children.Remove(_webView);
            _root.Children.Add(_return);
            window.Content = _webView;
            window.Show();
            return true;
        }
        catch (Exception)
        {
            RestorePane(window);
            return false;
        }
    }

    private void RestorePane(Window window)
    {
        if (_workspace != window)
        {
            return;
        }

        _workspace = null;
        window.Content = null;
        _root.Children.Remove(_return);
        if (_webView is not null && !_root.Children.Contains(_webView))
        {
            _root.Children.Insert(0, _webView);
        }

        if (_disposed == 0)
        {
            _shell.WorkspaceClosed();
        }
    }

    public bool Post(string json)
    {
        if (!Dispatcher.CheckAccess())
        {
            var surface = _workspace;
            var postedSnapshot = json;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                // Opening and closing each publish a fresh snapshot. A delayed update
                // from the previous window must not turn the pane back into a canvas.
                if (surface == _workspace && Post(postedSnapshot))
                {
                    _shell.NoteApprovalDelivered(postedSnapshot);
                }
            }));
            return false;
        }

        if (Volatile.Read(ref _disposed) != 0 || _core is null || Volatile.Read(ref _contentReady) == 0)
        {
            return false;
        }

        try
        {
            // A displaced draft or an Add-in review must be presented back in the pane.
            if (_workspace is { } window && !_shell.CanPresentWorkspace)
            {
                window.Close();
                return false; // RestorePane posts the current pane snapshot, including any review.
            }

            _core.PostWebMessageAsJson(json);
            return true;
        }
        catch (Exception)
        {
            // A failed post cannot reach Revit or the approval authority.
            return false;
        }
    }

    public void DisposeSurface()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        Loaded -= OnLoaded;
        _workspace?.Close();
        Detach();
        if (_webView is not null)
        {
            _root.Children.Remove(_webView);
            _webView.Dispose();
            _webView = null;
        }
    }

    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        TryCreateWebView();
    }

    private void TryCreateWebView()
    {
        if (!AssistantWebViewLifecycle.ShouldCreate(_openRequested, IsLoaded, _webView is not null || Volatile.Read(ref _initializeOnce) != 0))
        {
            return;
        }

        if (Interlocked.Exchange(ref _initializeOnce, 1) != 0)
        {
            return;
        }

        WebView2 webView;
        try
        {
            webView = new WebView2();
        }
        catch (Exception)
        {
            ReleaseFailed();
            return;
        }

        _webView = webView;
        _root.Children.Insert(0, webView);
        _ = InitializeAsync(webView);
    }

    private async Task InitializeAsync(WebView2 webView)
    {
        try
        {
            if (Volatile.Read(ref _disposed) != 0)
            {
                return;
            }

            string runtimeVersion;
            try
            {
                runtimeVersion = CoreWebView2Environment.GetAvailableBrowserVersionString();
            }
            catch (WebView2RuntimeNotFoundException)
            {
                ReleaseFailed();
                return;
            }

            if (string.IsNullOrWhiteSpace(runtimeVersion))
            {
                ReleaseFailed();
                return;
            }

            var assemblyDirectory = Path.GetDirectoryName(typeof(AssistantPaneHost).Assembly.Location);
            var uiFolder = assemblyDirectory is null ? null : Path.Combine(assemblyDirectory, "assistant-ui");
            if (uiFolder is null || !File.Exists(Path.Combine(uiFolder, "index.html")))
            {
                ReleaseFailed();
                return;
            }

            var userData = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "RevitMCP",
                "AssistantUi",
                Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture));
            Directory.CreateDirectory(userData);
            var environment = await CoreWebView2Environment.CreateAsync(browserExecutableFolder: null, userDataFolder: userData);
            await webView.EnsureCoreWebView2Async(environment);
            if (Volatile.Read(ref _disposed) != 0 || webView.CoreWebView2 is null)
            {
                ReleaseFailed();
                return;
            }

            _core = webView.CoreWebView2;
            _core.Settings.AreHostObjectsAllowed = AssistantWebViewSecurity.HostObjectsAllowed;
            _core.Settings.IsWebMessageEnabled = AssistantWebViewSecurity.WebMessagesEnabled;
            _core.Settings.AreDefaultScriptDialogsEnabled = AssistantWebViewSecurity.ScriptDialogsEnabled;
            _core.Settings.AreDevToolsEnabled = AssistantWebViewSecurity.DevToolsEnabled;
            _core.Settings.IsStatusBarEnabled = false;
            _core.WebMessageReceived += OnWebMessageReceived;
            _core.NavigationStarting += OnNavigationStarting;
            _core.NewWindowRequested += OnNewWindowRequested;
            _core.SetVirtualHostNameToFolderMapping(
                AssistantContent.LocalHostName,
                uiFolder,
                CoreWebView2HostResourceAccessKind.DenyCors);
            _core.NavigationCompleted += OnNavigationCompleted;
            _core.Navigate(AssistantContent.IndexUri);
        }
        catch (Exception)
        {
            ReleaseFailed();
        }
    }

    private void OnNavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs args)
    {
        if (Volatile.Read(ref _disposed) != 0 || _core is null || !args.IsSuccess || !AssistantOrigin.IsLocal(_core.Source))
        {
            ReleaseFailed();
            return;
        }

        Volatile.Write(ref _contentReady, 1);
        _status.Visibility = Visibility.Collapsed;
        _shell.NotifyContentReady();
    }

    private void OnWebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs args)
    {
        if (Volatile.Read(ref _disposed) != 0 || Volatile.Read(ref _contentReady) == 0 || !AssistantOrigin.IsLocal(args.Source))
        {
            return;
        }

        try
        {
            _shell.ReceivePageMessage(args.WebMessageAsJson);
        }
        catch (Exception)
        {
            // Malformed page events are ignored. They cannot approve a write.
        }
    }

    private void OnNavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs args)
    {
        if (!AssistantNavigationPolicy.IsAllowed(args.Uri))
        {
            args.Cancel = true;
        }
    }

    private static void OnNewWindowRequested(object? sender, CoreWebView2NewWindowRequestedEventArgs args)
    {
        if (AssistantWindowPolicy.BlockNewWindow)
        {
            args.Handled = true;
        }
    }

    private void ReleaseFailed()
    {
        Volatile.Write(ref _contentReady, 0);
        _workspace?.Close();
        Detach();
        if (_webView is not null)
        {
            _root.Children.Remove(_webView);
            _webView.Dispose();
            _webView = null;
        }

        Volatile.Write(ref _contentReady, 0);
        _status.Text = "BIM-IT Assistant could not open its local view.";
        _status.Visibility = Visibility.Visible;
        _shell.NotifyApprovalSurfaceFailed();
    }

    private void Detach()
    {
        if (_core is null)
        {
            return;
        }

        _core.WebMessageReceived -= OnWebMessageReceived;
        _core.NavigationStarting -= OnNavigationStarting;
        _core.NewWindowRequested -= OnNewWindowRequested;
        _core.NavigationCompleted -= OnNavigationCompleted;
        _core = null;
    }
}
