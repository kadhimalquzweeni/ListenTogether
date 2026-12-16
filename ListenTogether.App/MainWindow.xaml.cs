using System.Windows;
using System.Windows.Media.Imaging;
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
        Closing += (_, _) => viewModel.SaveSettings();
        Closed += OnMainWindowClosed;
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

    private AudioSourceWindow? _activeAudioSourceView;

    private void OnCreateSessionRequested(object? sender, EventArgs e)
    {
        if (DataContext is not MainViewModel viewModel)
            return;
        var serverUri = viewModel.ValidateConnectionSettings();
        if (serverUri is null)
            return;

        _activeAudioSourceView = new AudioSourceWindow(serverUri, viewModel.DisplayName);
        _activeAudioSourceView.BackRequested += OnAudioSourceBackRequested;
        HomeView.Visibility = Visibility.Collapsed;
        SessionView.Content = _activeAudioSourceView;
        SessionView.Visibility = Visibility.Visible;
    }

    private async void OnMainWindowClosed(object? sender, EventArgs e)
    {
        if (_activeAudioSourceView is null)
            return;

        var view = _activeAudioSourceView;
        _activeAudioSourceView = null;
        view.BackRequested -= OnAudioSourceBackRequested;
        SessionView.Content = null;
        await view.DisposeAsync();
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

        var window = new ListeningWindow(serverUri, viewModel.DisplayName, viewModel.SessionCode) { Owner = this };
        window.ShowDialog();
    }
}
