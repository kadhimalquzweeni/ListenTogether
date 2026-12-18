using System.Windows;
using System.Windows.Controls;
using ListenTogether.App.ViewModels;

namespace ListenTogether.App;

public partial class ListeningWindow : UserControl
{
    private readonly ListeningViewModel _viewModel;

    public ListeningWindow(Uri serverUri, string displayName, string sessionCode)
    {
        InitializeComponent();

        _viewModel = new ListeningViewModel(serverUri, displayName, sessionCode);
        DataContext = _viewModel;
        Loaded += OnLoaded;
    }

    public event EventHandler? BackRequested;

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnLoaded;
        await _viewModel.ConnectAsync();
    }

    private async void OnLeaveClick(object sender, RoutedEventArgs e)
    {
        await _viewModel.LeaveAsync();
        BackRequested?.Invoke(this, EventArgs.Empty);
    }

    public async ValueTask DisposeAsync()
    {
        Loaded -= OnLoaded;
        await _viewModel.DisposeAsync();
    }
}