using System.Windows;
using System.Windows.Media.Imaging;
using ListenTogether.App.ViewModels;
using Forms = System.Windows.Forms;

namespace ListenTogether.App;

public partial class MainWindow : Window
{
    private Forms.NotifyIcon? _trayIcon;
    private Forms.ContextMenuStrip? _trayContextMenu;
    public MainWindow()
    {
        InitializeComponent();
        LoadFullResolutionAppIcon();
        InitializeTrayIcon();

        var viewModel = new MainViewModel();
        viewModel.CreateSessionRequested += OnCreateSessionRequested;
        viewModel.JoinSessionRequested += OnJoinSessionRequested;
        DataContext = viewModel;
        Loaded += async (_, _) => await viewModel.RefreshFriendsAsync();
        Closing += (_, _) => viewModel.SaveSettings();
        Closed += OnMainWindowClosed;
        StateChanged += (_, _) => UpdateMaximizeButton();
        UpdateMaximizeButton();
    }


    private void OnMinimizeClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel { MinimizeToTray: true })
        {
            Hide();
            if (_trayIcon is not null) _trayIcon.Visible = true;
            return;
        }
        WindowState = System.Windows.WindowState.Minimized;
    }

    private void OnMaximizeRestoreClick(object sender, RoutedEventArgs e) =>
        ToggleWindowState();

    private void OnCloseClick(object sender, RoutedEventArgs e) => ExitApplication();

    private void InitializeTrayIcon()
    {
        var iconUri = new Uri("pack://application:,,,/Assets/Icons/ListenTogether.ico", UriKind.Absolute);
        var iconResource = System.Windows.Application.GetResourceStream(iconUri)
            ?? throw new InvalidOperationException("The Listen Together notification icon could not be loaded.");

        using (iconResource.Stream)
        {
            _trayIcon = new Forms.NotifyIcon
            {
                Icon = new System.Drawing.Icon(iconResource.Stream),
                Text = "Listen Together",
                Visible = false
            };
        }

        _trayContextMenu = new Forms.ContextMenuStrip();
        _trayContextMenu.Items.Add("Open Listen Together", null, (_, _) => RestoreFromTray());
        _trayContextMenu.Items.Add(new Forms.ToolStripSeparator());
        _trayContextMenu.Items.Add("Exit", null, (_, _) => ExitApplication());
        _trayIcon.ContextMenuStrip = _trayContextMenu;
        _trayIcon.DoubleClick += (_, _) => RestoreFromTray();
    }

    private void RestoreFromTray()
    {
        Show();
        if (WindowState == System.Windows.WindowState.Minimized)
            WindowState = System.Windows.WindowState.Maximized;
        Activate();
        Topmost = true;
        Topmost = false;
        Focus();
        if (_trayIcon is not null) _trayIcon.Visible = false;
    }

    private void ExitApplication()
    {
        if (_trayIcon is not null) _trayIcon.Visible = false;
        Close();
    }

    private void DisposeTrayIcon()
    {
        if (_trayIcon is not null)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            _trayIcon = null;
        }
        _trayContextMenu?.Dispose();
        _trayContextMenu = null;
    }

    private void ToggleWindowState() =>
        WindowState = WindowState == System.Windows.WindowState.Maximized
            ? System.Windows.WindowState.Normal
            : System.Windows.WindowState.Maximized;

    private void UpdateMaximizeButton()
    {
        if (MaximizeIcon is null || RestoreIcon is null)
            return;

        var isMaximized = WindowState == System.Windows.WindowState.Maximized;
        MaximizeIcon.Visibility = isMaximized ? Visibility.Collapsed : Visibility.Visible;
        RestoreIcon.Visibility = isMaximized ? Visibility.Visible : Visibility.Collapsed;
        MaximizeButton.ToolTip = isMaximized ? "Restore" : "Maximise";
    }

    private void LoadFullResolutionAppIcon()
    {
        var iconUri = new Uri("pack://application:,,,/Assets/Icons/ListenTogether.ico", UriKind.Absolute);
        var decoder = new IconBitmapDecoder(iconUri, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        var highestResolutionFrame = decoder.Frames
            .OrderByDescending(frame => (long)frame.PixelWidth * frame.PixelHeight)
            .First();

        AppLogoImage.Source = highestResolutionFrame;
    }

    private void OnPasteInviteDetailsClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel viewModel)
            return;

        try
        {
            if (!System.Windows.Clipboard.ContainsText())
            {
                viewModel.TryApplyInviteDetails(null);
                return;
            }

            viewModel.TryApplyInviteDetails(System.Windows.Clipboard.GetText());
        }
        catch (Exception exception) when (exception is System.Runtime.InteropServices.ExternalException or InvalidOperationException)
        {
            System.Windows.MessageBox.Show(this, "Couldn't read the clipboard. Please copy the invite details again and retry.",
                "ListenTogether", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void OnCopyServerAddressClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel viewModel ||
            !Uri.TryCreate(viewModel.ServerUrl?.Trim(), UriKind.Absolute, out var serverUri) ||
            serverUri.Scheme is not ("http" or "https"))
        {
            System.Windows.MessageBox.Show(this, "Enter a valid HTTP or HTTPS server address first.",
                "Listen Together", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        try
        {
            System.Windows.Clipboard.SetText(serverUri.ToString().TrimEnd('/'));
            System.Windows.MessageBox.Show(this,
                "Server address copied. Send it to your friend so they can use your server when creating a session.",
                "Listen Together", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception exception) when (exception is System.Runtime.InteropServices.ExternalException or InvalidOperationException)
        {
            System.Windows.MessageBox.Show(this, "Couldn't copy the server address. Please try again.",
                "Listen Together", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }


    private void OnCopyHostingDetailsClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel viewModel ||
            string.IsNullOrWhiteSpace(viewModel.HostingCheckResult))
            return;

        try
        {
            System.Windows.Clipboard.SetText(viewModel.HostingCheckResult);
        }
        catch (Exception exception) when (exception is System.Runtime.InteropServices.ExternalException or InvalidOperationException)
        {
            System.Windows.MessageBox.Show(this, "Couldn't copy the hosting check details. Please try again.",
                "ListenTogether", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private FriendsView? _activeFriendsView;

    private void OnOpenFriendsClick(object sender, RoutedEventArgs e)
    {
        if (_activeFriendsView is not null) return;
        _activeFriendsView = new FriendsView { DataContext = DataContext };
        _activeFriendsView.BackRequested += OnFriendsBackRequested;
        HomeView.Visibility = Visibility.Collapsed;
        FriendsView.Content = _activeFriendsView;
        FriendsView.Visibility = Visibility.Visible;
        if (DataContext is MainViewModel viewModel) _ = viewModel.RefreshFriendsAsync();
    }

    private void OnFriendsBackRequested(object? sender, EventArgs e)
    {
        if (_activeFriendsView is null) return;
        _activeFriendsView.BackRequested -= OnFriendsBackRequested;
        _activeFriendsView = null;
        FriendsView.Content = null;
        FriendsView.Visibility = Visibility.Collapsed;
        HomeView.Visibility = Visibility.Visible;
    }

    private AudioSourceWindow? _activeAudioSourceView;
    private ListeningWindow? _activeListeningView;

    private void OnCreateSessionRequested(object? sender, EventArgs e)
    {
        if (DataContext is not MainViewModel viewModel)
            return;
        var serverUri = viewModel.ValidateConnectionSettings();
        if (serverUri is null)
            return;

        _activeAudioSourceView = new AudioSourceWindow(serverUri, viewModel.DisplayName, viewModel.FriendAccessToken);
        _activeAudioSourceView.BackRequested += OnAudioSourceBackRequested;
        HomeView.Visibility = Visibility.Collapsed;
        SessionView.Content = _activeAudioSourceView;
        SessionView.Visibility = Visibility.Visible;
    }

    private async void OnMainWindowClosed(object? sender, EventArgs e)
    {
        DisposeTrayIcon();
        if (DataContext is MainViewModel mainViewModel)
            await mainViewModel.DisposeAsync();

        if (_activeFriendsView is not null)
        {
            _activeFriendsView.BackRequested -= OnFriendsBackRequested;
            _activeFriendsView = null;
            FriendsView.Content = null;
        }

        if (_activeAudioSourceView is not null)
        {
            var hostView = _activeAudioSourceView;
            _activeAudioSourceView = null;
            hostView.BackRequested -= OnAudioSourceBackRequested;
            SessionView.Content = null;
            await hostView.DisposeAsync();
        }

        if (_activeListeningView is not null)
        {
            var listenerView = _activeListeningView;
            _activeListeningView = null;
            listenerView.BackRequested -= OnListeningBackRequested;
            SessionView.Content = null;
            await listenerView.DisposeAsync();
        }
    }

    private async void OnAudioSourceBackRequested(object? sender, EventArgs e)
    {
        if (_activeAudioSourceView is null)
            return;

        var view = _activeAudioSourceView;
        _activeAudioSourceView = null;
        view.BackRequested -= OnAudioSourceBackRequested;
        SessionView.Content = null;
        SessionView.Visibility = Visibility.Collapsed;
        HomeView.Visibility = Visibility.Visible;
        await view.DisposeAsync();
    }

    private void OnJoinSessionRequested(object? sender, EventArgs e)
    {
        if (DataContext is not MainViewModel viewModel)
            return;
        var serverUri = viewModel.ValidateConnectionSettings();
        if (serverUri is null)
            return;

        if (_activeAudioSourceView is not null || _activeListeningView is not null)
            return;

        _activeListeningView = new ListeningWindow(serverUri, viewModel.DisplayName, viewModel.SessionCode, viewModel.FriendAccessToken);
        _activeListeningView.BackRequested += OnListeningBackRequested;
        HomeView.Visibility = Visibility.Collapsed;
        SessionView.Content = _activeListeningView;
        SessionView.Visibility = Visibility.Visible;
    }
    private async void OnListeningBackRequested(object? sender, EventArgs e)
    {
        if (_activeListeningView is null)
            return;

        var view = _activeListeningView;
        _activeListeningView = null;
        view.BackRequested -= OnListeningBackRequested;
        SessionView.Content = null;
        SessionView.Visibility = Visibility.Collapsed;
        HomeView.Visibility = Visibility.Visible;
        await view.DisposeAsync();
    }
}
