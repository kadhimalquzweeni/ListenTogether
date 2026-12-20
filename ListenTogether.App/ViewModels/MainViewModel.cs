using System.ComponentModel;
using System.Collections.ObjectModel;
using System.IO;
using System.Net.Mail;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using ListenTogether.App.Hosting;
using ListenTogether.App.Networking;
using ListenTogether.App.Settings;
using ListenTogether.Infrastructure.Networking;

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
    private bool _minimizeToTray;
    private string _hostingCheckResult = string.Empty;
    private bool _canCopyHostingResult;
    private readonly UserSettingsStore _settingsStore;
    private readonly IHostReadinessChecker _hostReadinessChecker;
    private readonly IHomeServerLauncher _homeServerLauncher;
    private SignalRSessionClient? _friendsClient;
    private Uri? _friendsClientServerUri;
    private readonly FriendsServerEndpointResolver _friendsEndpointResolver = new();
    private string? _friendAccessToken;
    private string _friendCodeInput = string.Empty;
    private string _myFriendCode = string.Empty;
    private string _friendsStatus = "Connect to your server to manage friends.";
    private CancellationTokenSource? _presenceCancellation;
    private Task? _presenceTask;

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
        _displayName = settings.DisplayName;
        _friendAccessToken = settings.FriendAccessToken;
        _minimizeToTray = settings.MinimizeToTray ?? true;
        _acmeEmail = settings.AcmeEmail;

        CreateSessionCommand = new RelayCommand(CreateSession);
        JoinSessionCommand = new RelayCommand(JoinSession, () => !string.IsNullOrWhiteSpace(SessionCode));
        CheckHostingCommand = new MainAsyncRelayCommand(CheckHostingAsync, () => !IsCheckingHosting);
        StartServerCommand = new MainAsyncRelayCommand(StartServerAsync, () => !IsStartingServer && !IsStoppingServer);
        StopServerCommand = new MainAsyncRelayCommand(StopServerAsync, () => !IsStartingServer && !IsStoppingServer);
        AddFriendCommand = new MainAsyncRelayCommand(AddFriendAsync);
        RefreshFriendsCommand = new MainAsyncRelayCommand(RefreshFriendsAsync);
        RemoveFriendCommand = new MainAsyncRelayCommand(RemoveSelectedFriendAsync);
        ConnectToFriendCommand = new ParameterizedRelayCommand(parameter => ConnectToFriend(parameter as FriendItemViewModel));
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    public event EventHandler? CreateSessionRequested;
    public event EventHandler? JoinSessionRequested;
    public ObservableCollection<FriendItemViewModel> Friends { get; } = [];
    public ICommand AddFriendCommand { get; }
    public ICommand RefreshFriendsCommand { get; }
    public ICommand RemoveFriendCommand { get; }
    public ICommand ConnectToFriendCommand { get; }
    public string? FriendAccessToken => _friendAccessToken;

    public string FriendCodeInput { get => _friendCodeInput; set => SetProperty(ref _friendCodeInput, value?.Trim().ToUpperInvariant() ?? string.Empty); }
    public string MyFriendCode { get => _myFriendCode; private set => SetProperty(ref _myFriendCode, value); }
    public string FriendsStatus { get => _friendsStatus; private set => SetProperty(ref _friendsStatus, value); }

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

    public bool MinimizeToTray
    {
        get => _minimizeToTray;
        set => SetProperty(ref _minimizeToTray, value);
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

        AcmeEmail = email.Address;
        SaveSettings();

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
        try { _settingsStore.Save(new UserSettings(ServerUrl, DisplayName, _friendAccessToken, MinimizeToTray, AcmeEmail)); }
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
            await client.RegisterFriendPresenceAsync(_friendAccessToken);
            await UpdateFriendPresenceAsync(client);
            SaveSettings();
            StartPresenceUpdates();
        }
        catch (Exception ex) { FriendsStatus = "Couldn't load friends: " + ex.Message; }
    }

    private async Task UpdateFriendPresenceAsync(SignalRSessionClient client)
    {
        if (string.IsNullOrWhiteSpace(_friendAccessToken)) return;
        var presence = await client.GetFriendPresenceAsync(_friendAccessToken);
        var existing = Friends.ToDictionary(friend => friend.FriendCode, StringComparer.Ordinal);
        Friends.Clear();
        foreach (var friend in presence)
        {
            if (!existing.TryGetValue(friend.FriendCode, out var item))
                item = new FriendItemViewModel(friend.FriendCode, friend.DisplayName);
            item.Update(friend.DisplayName, friend.IsOnline, friend.IsHosting, friend.SessionCode);
            Friends.Add(item);
        }
        FriendsStatus = presence.Count == 0
            ? "No friends added yet. Share your code or add a friend's code."
            : $"{presence.Count} friend(s) saved. Status updates automatically.";
    }

    private void StartPresenceUpdates()
    {
        if (_presenceTask is { IsCompleted: false }) return;
        _presenceCancellation?.Dispose();
        _presenceCancellation = new CancellationTokenSource();
        _presenceTask = RunPresenceUpdatesAsync(_presenceCancellation.Token);
    }

    private async Task RunPresenceUpdatesAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        try
        {
            while (await timer.WaitForNextTickAsync(cancellationToken))
            {
                if (_friendsClient is null || string.IsNullOrWhiteSpace(_friendAccessToken)) continue;
                try { await UpdateFriendPresenceAsync(_friendsClient); }
                catch (Exception ex) { FriendsStatus = "Presence unavailable: " + ex.Message; }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
    }

    private void ConnectToFriend(FriendItemViewModel? friend)
    {
        if (friend is null || !friend.CanConnect || string.IsNullOrWhiteSpace(friend.SessionCode))
            return;
        SessionCode = friend.SessionCode;
        JoinSession();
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
            await client.RegisterFriendPresenceAsync(_friendAccessToken);
            var added = await client.AddFriendAsync(_friendAccessToken, FriendCodeInput);
            if (!Friends.Any(item => item.FriendCode == added.FriendCode))
                Friends.Add(new FriendItemViewModel(added.FriendCode, added.DisplayName));
            FriendCodeInput = string.Empty;
            FriendsStatus = $"{added.DisplayName} added to your friends.";
            await UpdateFriendPresenceAsync(client);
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

    private async Task<SignalRSessionClient> GetFriendsClientAsync()
    {
        var configuredUri = ValidateConnectionSettings()
            ?? throw new InvalidOperationException("Check your server address and display name.");
        var uri = await _friendsEndpointResolver.ResolveAsync(configuredUri);
        if (_friendsClient is not null && !Uri.Equals(_friendsClientServerUri, uri))
        {
            await _friendsClient.DisposeAsync();
            _friendsClient = null;
        }

        if (_friendsClient is null)
        {
            _friendsClient = new SignalRSessionClientFactory().Create(uri);
            _friendsClientServerUri = uri;
        }

        return _friendsClient;
    }

    public async ValueTask DisposeAsync()
    {
        if (_friendsClient is not null)
        {
            if (_presenceCancellation is not null)
            {
                await _presenceCancellation.CancelAsync();
                if (_presenceTask is not null) try { await _presenceTask; } catch (OperationCanceledException) { }
                _presenceCancellation.Dispose();
                _presenceCancellation = null;
            }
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

public sealed class FriendItemViewModel(string friendCode, string displayName) : INotifyPropertyChanged
{
    private string _displayName = displayName;
    private string _status = "Offline";
    private bool _canConnect;
    private string? _sessionCode;
    public event PropertyChangedEventHandler? PropertyChanged;
    public string FriendCode { get; } = friendCode;
    public string DisplayName => _displayName;
    public string Status => _status;
    public bool CanConnect => _canConnect;
    public string? SessionCode => _sessionCode;
    public void Update(string displayName, bool isOnline, bool isHosting, string? sessionCode)
    {
        Set(ref _displayName, displayName, nameof(DisplayName));
        Set(ref _status, !isOnline ? "Offline" : isHosting ? "Hosting" : !string.IsNullOrWhiteSpace(sessionCode) ? "Listening" : "Online", nameof(Status));
        Set(ref _canConnect, isOnline && isHosting && !string.IsNullOrWhiteSpace(sessionCode), nameof(CanConnect));
        Set(ref _sessionCode, sessionCode, nameof(SessionCode));
    }
    private void Set<T>(ref T field, T value, string property)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
    }
}

public sealed class ParameterizedRelayCommand(Action<object?> execute) : ICommand
{
    public event EventHandler? CanExecuteChanged;
    public bool CanExecute(object? parameter) => true;
    public void Execute(object? parameter) => execute(parameter);
}
