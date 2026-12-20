using System.Windows;
using System.Windows.Controls;
using UserControl = System.Windows.Controls.UserControl;
using ListenTogether.App.ViewModels;
using ListenTogether.Infrastructure.Audio;

namespace ListenTogether.App;

public partial class AudioSourceWindow : UserControl
{
    private readonly AudioSourceViewModel _viewModel;
    private readonly Uri _serverUri;

    public AudioSourceWindow(Uri serverUri, string displayName, string? friendAccessToken = null)
    {
        InitializeComponent();
        _serverUri = serverUri ?? throw new ArgumentNullException(nameof(serverUri));

        _viewModel = new AudioSourceViewModel(
            new WindowsAudioSourceDiscovery(),
            new WasapiAudioCaptureFactory(),
            serverUri,
            displayName,
            friendAccessToken: friendAccessToken);

        DataContext = _viewModel;
        Loaded += OnLoaded;

    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        await _viewModel.RefreshAsync();
    }

    public event EventHandler? BackRequested;

    public async Task DisposeAsync()
    {
        Loaded -= OnLoaded;
        try { await _viewModel.DisposeAsync(); }
        catch { /* Teardown has been attempted; the view is leaving the visual tree. */ }
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => BackRequested?.Invoke(this, EventArgs.Empty);

    private void OnCopyCodeClick(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_viewModel.SessionCode))
            return;

        var details = $"ListenTogether invite\nServer: {_serverUri.ToString().TrimEnd('/')}\nInvite code: {_viewModel.SessionCode}";
        System.Windows.Clipboard.SetText(details);
    }

}
