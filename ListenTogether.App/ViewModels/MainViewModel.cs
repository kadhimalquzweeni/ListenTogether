using System.ComponentModel;\nusing System.Collections.ObjectModel;
using System.IO;
using System.Net.Mail;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using ListenTogether.App.Hosting;
using ListenTogether.App.Networking;
using ListenTogether.App.Settings;\nusing ListenTogether.Infrastructure.Networking;\nusing ListenTogether.Server.Friends;

namespace ListenTogether.App.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged
{
    private string _sessionCode = string.Empty;
    private string _serverUrl = "http://localhost:5000";
    private string _displayName = Environment.UserName;
    private string _acmeEmail = string.Empty;
    private string _statusMessage = "Create a session to share your audio, or join a friend's session.";
    private bool _isCheckingHosting;
    private bool _isStartingServer;
    private bool _isStoppingServer;
    private bool _hideServerConsole;
    private string _hostingCheckResult = string.Empty;
    private bool _canCopyHostingResult;
    private readonly UserSettingsStore _settingsStore;
    private readonly IHostReadinessChecker _hostReadinessChecker;
    private readonly IHomeServerLauncher _homeServerLauncher;\n    private SignalRSessionClient? _friendsClient;\n    private string? _friendAccessToken;\n    private string _friendCodeInput = string.Empty;\n    private string _myFriendCode = string.Empty;\n    private string _friendsStatus = "Connect to your server to manage friends.";

    public MainViewModel(
        UserSettingsStore? settingsStore = null,
        IHostReadinessChecker? hostReadinessChecker = null,
        IHomeServerLauncher? homeServerLauncher = null)
    {
        _settingsStore = settingsStore ?? new UserSettingsStore();
        _hostReadinessChecker = hostReadinessChecker ?? new HostReadinessChecker();
        _homeServerLauncher = homeServerLauncher ?? new HomeServerLauncher();
        var settings = _settingsStore.Load();
        _serverUrl = settings.ServerUrl;
        _displayName = settings.DisplayName;\n        _friendAccessToken = settings.FriendAccessToken;

        CreateSessionCommand = new RelayCommand(CreateSession);
        JoinSessionCommand = new RelayCommand(JoinSession, () => !string.IsNullOrWhiteSpace(SessionCode));
        CheckHostingCommand = new MainAsyncRelayCommand(CheckHostingAsync, () => !IsCheckingHosting);
        StartServerCommand = new MainAsyncRelayCommand(StartServerAsync, () => !IsStartingServer && !IsStoppingServer);
        StopServerCommand = new MainAsyncRelayCommand(StopServerAsync, () => !IsStartingServer && !IsStoppingServer);\n        AddFriendCommand = new MainAsyncRelayCommand(AddFriendAsync);\n        RefreshFriendsCommand = new MainAsyncRelayCommand(RefreshFriendsAsync);\n        RemoveFriendCommand = new MainAsyncRelayCommand(RemoveSelectedFriendAsync);
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    public event EventHandler? CreateSessionRequested;
    public event EventHandler? JoinSessionRequested;\n    public ObservableCollection<FriendItemViewModel> Friends { get; } = [];\n    public ICommand AddFriendCommand { get; }\n    public ICommand RefreshFriendsCommand { get; }\n    public ICommand RemoveFriendCommand { get; }\n\n    public string FriendCodeInput { get => _friendCodeInput; set => SetProperty(ref _friendCodeInput, value?.Trim().ToUpperInvariant() ?? string.Empty); }\n    public string MyFriendCode { get => _myFriendCode; private set => SetProperty(ref _myFriendCode, value); }\n    public string FriendsStatus { get => _friendsStatus; private set => SetProperty(ref _friendsStatus, value); }

    public string SessionCode
    {
        get => _sessionCode;
        set
        {
            if (SetProperty(ref _sessionCode, value?.Trim().ToUpperInvariant() ?? string.Empty))
                (JoinSessionCommand as RelayCommand)?.RaiseCanExecuteChanged();
        }
    }

    public string ServerUrl
    {
        get => _serverUrl;
        set => SetProperty(ref _serverUrl, value);
    }

    public string DisplayName
    {
        get => _displayName;
        set => SetProperty(ref _displayName, value);
    }

    public string AcmeEmail
    {
        get => _acmeEmail;
        set => SetProperty(ref _acmeEmail, value);
    }

    public bool HideServerConsole
    {
        get => _hideServerConsole;
        set => SetProperty(ref _hideServerConsole, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public string HostingCheckResult
    {
        get => _hostingCheckResult;
        private set => SetProperty(ref _hostingCheckResult, value);
    }

    public bool CanCopyHostingResult
    {
        get => _canCopyHostingResult;
        private set => SetProperty(ref _canCopyHostingResult, value);
    }

    public bool IsCheckingHosting
    {
        get => _isCheckingHosting;
        private set
        {
            if (SetProperty(ref _isCheckingHosting, value))
                (CheckHostingCommand as MainAsyncRelayCommand)?.RaiseCanExecuteChanged();
        }
    }

    public bool IsStartingServer
    {
        get => _isStartingServer;
        private set
        {
            if (SetProperty(ref _isStartingServer, value))
            {
                (StartServerCommand as MainAsyncRelayCommand)?.RaiseCanExecuteChanged();
                (StopServerCommand as MainAsyncRelayCommand)?.RaiseCanExecuteChanged();
            }
        }
    }

    public ICommand CreateSessionCommand { get; }
    public ICommand JoinSessionCommand { get; }
    public ICommand CheckHostingCommand { get; }
    public ICommand StartServerCommand { get; }
    public ICommand StopServerCommand { get; }

    public bool IsStoppingServer
    {
        get => _isStoppingServer;
        private set
        {
            if (SetProperty(ref _isStoppingServer, value))
            {
                (StartServerCommand as MainAsyncRelayCommand)?.RaiseCanExecuteChanged();
                (StopServerCommand as MainAsyncRelayCommand)?.RaiseCanExecuteChanged();
            }
        }
    }

    public async Task StartServerAsync()
    {
        if (IsStartingServer || IsStoppingServer)
            return;

        if (!MailAddress.TryCreate(AcmeEmail?.Trim(), out var email) ||
            !string.Equals(email.Address, AcmeEmail?.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            StatusMessage = "Enter a valid email address for Caddy's Let's Encrypt certificate account.";
            return;
        }

        IsStartingServer = true;
        HostingCheckResult = string.Empty;
        CanCopyHostingResult = false;
        StatusMessage = "Starting the ListenTogether server, STUN service and HTTPS endpoint…";

        try
        {
            var result = await _homeServerLauncher.StartAsync(email.Address, HideServerConsole);
            if (!string.IsNullOrWhiteSpace(result.ServerUrl))
                ServerUrl = result.ServerUrl;

            StatusMessage = result.Message;
            if (!result.Started)
            {
                HostingCheckResult = result.Message;
                CanCopyHostingResult = true;
            }
        }
        catch (Exception exception)
        {
            StatusMessage = "Couldn't start the home server: " + exception.Message;
            HostingCheckResult = StatusMessage;
            CanCopyHostingResult = true;
        }
        finally
        {
            IsStartingServer = false;
        }
    }

    public async Task StopServerAsync()
    {
        if (IsStartingServer || IsStoppingServer)
            return;

        IsStoppingServer = true;
        HostingCheckResult = string.Empty;
        CanCopyHostingResult = false;
        StatusMessage = "Stopping the ListenTogether server, STUN service and HTTPS endpoint…";

        try
        {
            var result = await _homeServerLauncher.StopAsync(HideServerConsole);
            StatusMessage = result.Message;
            if (!result.Stopped)
            {
                HostingCheckResult = result.Message;
                CanCopyHostingResult = true;
            }
        }
        catch (Exception exception)
        {
            StatusMessage = "Couldn't stop the home server: " + exception.Message;
            HostingCheckResult = StatusMessage;
            CanCopyHostingResult = true;
        }
        finally
        {
            IsStoppingServer = false;
        }
    }

    public async Task CheckHostingAsync()
    {
        if (IsCheckingHosting)
            return;

        HostingCheckResult = string.Empty;
        CanCopyHostingResult = false;

        if (!Uri.TryCreate(ServerUrl?.Trim(), UriKind.Absolute, out var serverUri) ||
            serverUri.Scheme is not ("http" or "https"))
        {
            StatusMessage = "Enter a valid server address before checking hosting.";
            return;
        }

        IsCheckingHosting = true;
        StatusMessage = "Checking server health and UDP STUN connectivity…";
        try
        {
            var result = await _hostReadinessChecker.CheckAsync(serverUri);
            StatusMessage = (result.CanHost ? "READY TO HOST — " : "NOT READY TO HOST — ") + result.Message;
            HostingCheckResult = result.CanHost ? string.Empty : StatusMessage;
            CanCopyHostingResult = !result.CanHost;
        }
        catch (Exception exception)
        {
            StatusMessage = "HOST CHECK FAILED — " + exception.Message;
            HostingCheckResult = StatusMessage;
            CanCopyHostingResult = true;
        }
        finally
        {
            IsCheckingHosting = false;
        }
    }

    public void SaveSettings()
    {
        try { _settingsStore.Save(new UserSettings(ServerUrl, DisplayName, _friendAccessToken)); }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            StatusMessage = "Couldn't save settings: " + exception.Message;
        }
    }


    public async Task RefreshFriendsAsync()
    {
        try
        {
            var client = await GetFriendsClientAsync();
            var registration = await client.RegisterFriendAsync(DisplayName, _friendAccessToken);
            _friendAccessToken = registration.AccessToken;
            MyFriendCode = registration.FriendCode;
            var friends = await client.GetFriendsAsync(_friendAccessToken);
            Friends.Clear();
            foreach (var friend in friends) Friends.Add(new FriendItemViewModel(friend.FriendCode, friend.DisplayName));
            FriendsStatus = friends.Count == 0 ? "No friends added yet. Share your code or add a friend's code." : $"{friends.Count} friend(s) saved. Presence will be added next.";
            SaveSettings();
        }
        catch (Exception ex) { FriendsStatus = "Couldn't load friends: " + ex.Message; }
    }

    public async Task AddFriendAsync()
    {
        if (string.IsNullOrWhiteSpace(FriendCodeInput)) { FriendsStatus = "Enter your friend's 10-character friend code."; return; }
        try
        {
            var client = await GetFriendsClientAsync();
            var registration = await client.RegisterFriendAsync(DisplayName, _friendAccessToken);
            _friendAccessToken = registration.AccessToken;
            MyFriendCode = registration.FriendCode;
            var added = await client.AddFriendAsync(_friendAccessToken, FriendCodeInput);
            if (!Friends.Any(item => item.FriendCode == added.FriendCode))
                Friends.Add(new FriendItemViewModel(added.FriendCode, added.DisplayName));
            FriendCodeInput = string.Empty;
            FriendsStatus = $"{added.DisplayName} added to your friends.";
            SaveSettings();
        }
        catch (Exception ex) { FriendsStatus = "Couldn't add friend: " + ex.Message; }
    }

    private FriendItemViewModel? _selectedFriend;
    public FriendItemViewModel? SelectedFriend { get => _selectedFriend; set => SetProperty(ref _selectedFriend, value); }

    private async Task RemoveSelectedFriendAsync()
    {
        if (SelectedFriend is null) return;
        try
        {
            var client = await GetFriendsClientAsync();
            await client.RemoveFriendAsync(_friendAccessToken!, SelectedFriend.FriendCode);
            Friends.Remove(SelectedFriend);
            FriendsStatus = "Friend removed.";
            SelectedFriend = null;
        }
        catch (Exception ex) { FriendsStatus = "Couldn't remove friend: " + ex.Message; }
    }

    private Task<SignalRSessionClient> GetFriendsClientAsync()
    {
        var uri = ValidateConnectionSettings() ?? throw new InvalidOperationException("Check your server address and display name.");
        if (_friendsClient is null)
            _friendsClient = new SignalRSessionClientFactory().Create(uri);
        return Task.FromResult(_friendsClient);
    }

    public async ValueTask DisposeAsync()
    {
        if (_friendsClient is not null)
        {
            await _friendsClient.DisposeAsync();
            _friendsClient = null;
        }
    }

    public bool TryApplyInviteDetails(string? text)
    {
        if (!InviteDetailsParser.TryParse(text, out var details) || details is null)
        {
            StatusMessage = "The clipboard doesn't contain valid ListenTogether invite details.";
            return false;
        }

        ServerUrl = details.ServerUrl;
        SessionCode = details.InviteCode;
        StatusMessage = "Invite details loaded. Select Join session when you're ready.";
        return true;
    }

    public Uri? ValidateConnectionSettings()
    {
        if (!Uri.TryCreate(ServerUrl?.Trim(), UriKind.Absolute, out var uri) ||
            uri.Scheme is not ("http" or "https"))
        {
            StatusMessage = "Enter a valid server address beginning with http:// or https://.";
            return null;
        }

        if (string.IsNullOrWhiteSpace(DisplayName) || DisplayName.Trim().Length > 32)
        {
            StatusMessage = "Enter a display name between 1 and 32 characters.";
            return null;
        }

        return uri;
    }

    private void CreateSession()
    {
        var serverUri = ValidateConnectionSettings();
        if (serverUri is null)
            return;

        StatusMessage = "Choose which audio sources you want to share.";
        CreateSessionRequested?.Invoke(this, EventArgs.Empty);
    }

    private void JoinSession()
    {
        var serverUri = ValidateConnectionSettings();
        if (serverUri is null)
            return;

        if (SessionCode.Length != 8)
        {
            StatusMessage = "Session codes contain eight characters.";
            return;
        }

        StatusMessage = $"Connecting to session {SessionCode}…";
        JoinSessionRequested?.Invoke(this, EventArgs.Empty);
    }

    private bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        return true;
    }
}

public sealed class RelayCommand(Action execute, Func<bool>? canExecute = null) : ICommand
{
    public event EventHandler? CanExecuteChanged;
    public bool CanExecute(object? parameter) => canExecute?.Invoke() ?? true;
    public void Execute(object? parameter) => execute();
    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}

public sealed class MainAsyncRelayCommand(Func<Task> execute, Func<bool>? canExecute = null) : ICommand
{
    public event EventHandler? CanExecuteChanged;
    public bool CanExecute(object? parameter) => canExecute?.Invoke() ?? true;
    public async void Execute(object? parameter) => await execute();
    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}

public sealed class FriendItemViewModel(string friendCode, string displayName)
{
    public string FriendCode { get; } = friendCode;
    public string DisplayName { get; } = displayName;
    public string Status => "Offline";
}
