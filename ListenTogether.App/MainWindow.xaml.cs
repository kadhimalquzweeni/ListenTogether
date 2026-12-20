using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using ListenTogether.App.ViewModels;

namespace ListenTogether.App;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        LoadFullResolutionAppIcon();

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


    private void OnTitleBarMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left)
            return;

        if (e.ClickCount == 2)
        {
            ToggleWindowState();
            return;
        }

        if (WindowState == System.Windows.WindowState.Maximized)
            return;

        try
        {
            DragMove();
        }
        catch (InvalidOperationException)
        {
            // The window can change state while the drag is starting.
        }
    }

    private void OnMinimizeClick(object sender, RoutedEventArgs e) =>
        WindowState = System.Windows.WindowState.Minimized;

    private void OnMaximizeRestoreClick(object sender, RoutedEventArgs e) =>
        ToggleWindowState();

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    private void ToggleWindowState() =>
        WindowState = WindowState == System.Windows.WindowState.Maximized
            ? System.Windows.WindowState.Normal
            : System.Windows.WindowState.Maximized;

    private void UpdateMaximizeButton()
    {
        if (MaximizeButton is not null)
            MaximizeButton.Content = WindowState == System.Windows.WindowState.Maximized ? "❐" : "□";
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
