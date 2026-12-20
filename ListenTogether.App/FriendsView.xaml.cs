using System.Windows;
using System.Windows.Controls;
using UserControl = System.Windows.Controls.UserControl;
using WpfMessageBox = System.Windows.MessageBox;
using ListenTogether.App.ViewModels;

namespace ListenTogether.App;

public partial class FriendsView : UserControl
{
    public event EventHandler? BackRequested;

    public FriendsView()
    {
        InitializeComponent();
    }

    private void OnBackClick(object sender, RoutedEventArgs e) => BackRequested?.Invoke(this, EventArgs.Empty);

    private void OnCopyFriendCodeClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel viewModel || string.IsNullOrWhiteSpace(viewModel.MyFriendCode))
        {
            WpfMessageBox.Show("Refresh your friends list to generate your friend code first.",
                "Listen Together", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        try { System.Windows.Clipboard.SetText(viewModel.MyFriendCode); }
        catch (Exception exception) when (exception is System.Runtime.InteropServices.ExternalException or InvalidOperationException)
        {
            WpfMessageBox.Show("Couldn't copy your friend code. Please try again.",
                "Listen Together", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}