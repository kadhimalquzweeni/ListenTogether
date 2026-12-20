using System.IO;
using System.Text.Json;
using System.Security.Cryptography;
using System.Text;

namespace ListenTogether.App.Settings;

/// <summary>
/// Persists non-sensitive desktop preferences such as the server address and display name.
/// </summary>
public sealed class UserSettingsStore
{
    private const string DefaultServerUrl = "http://localhost:5000";
    private readonly string _settingsPath;
    private readonly string? _discoveredServerAddressPath;
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public UserSettingsStore(string? settingsPath = null, string? discoveredServerAddressPath = null)
    {
        _settingsPath = settingsPath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "ListenTogether",
            "settings.json");

        _discoveredServerAddressPath = discoveredServerAddressPath ??
            (settingsPath is null
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "ListenTogether", "server-address.txt")
                : null);
    }

    public UserSettings Load()
    {
        var discoveredServerUrl = LoadDiscoveredServerUrl();
        if (!File.Exists(_settingsPath))
            return CreateDefaults(discoveredServerUrl);

        try
        {
            var json = File.ReadAllText(_settingsPath);
            var settings = JsonSerializer.Deserialize<UserSettings>(json);
            if (settings is null ||
                !Uri.TryCreate(settings.ServerUrl, UriKind.Absolute, out var uri) ||
                uri.Scheme is not ("http" or "https") ||
                string.IsNullOrWhiteSpace(settings.DisplayName) ||
                settings.DisplayName.Trim().Length > 32)
            {
                return CreateDefaults(discoveredServerUrl);
            }

            return new UserSettings(
                discoveredServerUrl ?? uri.ToString().TrimEnd('/'),
                settings.DisplayName.Trim(), UnprotectToken(settings.FriendAccessToken), settings.MinimizeToTray ?? true, settings.AcmeEmail ?? string.Empty);
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return CreateDefaults(discoveredServerUrl);
        }
    }

    public void Save(UserSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        if (!Uri.TryCreate(settings.ServerUrl, UriKind.Absolute, out var uri) ||
            uri.Scheme is not ("http" or "https"))
        {
            throw new ArgumentException("The server address must be an absolute HTTP or HTTPS URL.", nameof(settings));
        }

        if (string.IsNullOrWhiteSpace(settings.DisplayName) || settings.DisplayName.Trim().Length > 32)
            throw new ArgumentException("Display names must contain between 1 and 32 characters.", nameof(settings));

        var directory = Path.GetDirectoryName(_settingsPath)
            ?? throw new InvalidOperationException("The settings path has no parent directory.");
        Directory.CreateDirectory(directory);

        var temporaryPath = _settingsPath + ".tmp";
        try
        {
            var normalized = new UserSettings(uri.ToString().TrimEnd('/'), settings.DisplayName.Trim(), ProtectToken(settings.FriendAccessToken), settings.MinimizeToTray ?? true, settings.AcmeEmail?.Trim() ?? string.Empty);
            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(normalized, JsonOptions));
            File.Move(temporaryPath, _settingsPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
                File.Delete(temporaryPath);
        }
    }

    private string? LoadDiscoveredServerUrl()
    {
        if (string.IsNullOrWhiteSpace(_discoveredServerAddressPath) ||
            !File.Exists(_discoveredServerAddressPath))
        {
            return null;
        }

        try
        {
            var value = File.ReadAllText(_discoveredServerAddressPath).Trim();
            return Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
                   uri.Scheme == Uri.UriSchemeHttps &&
                   !string.IsNullOrWhiteSpace(uri.Host)
                ? uri.ToString().TrimEnd('/')
                : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static string? ProtectToken(string? token)
    {
        if (string.IsNullOrWhiteSpace(token)) return null;
        return Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(token), null, DataProtectionScope.CurrentUser));
    }

    private static string? UnprotectToken(string? encryptedToken)
    {
        if (string.IsNullOrWhiteSpace(encryptedToken)) return null;
        try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(encryptedToken), null, DataProtectionScope.CurrentUser)); }
        catch (CryptographicException) { return null; }
        catch (FormatException) { return null; }
    }

    private static UserSettings CreateDefaults(string? discoveredServerUrl = null)
    {
        var displayName = Environment.UserName;
        if (displayName.Length > 32)
            displayName = displayName[..32];

        return new UserSettings(discoveredServerUrl ?? DefaultServerUrl, displayName, MinimizeToTray: true);
    }
}

public sealed record UserSettings(string ServerUrl, string DisplayName, string? FriendAccessToken = null, bool? MinimizeToTray = null, string AcmeEmail = "");
