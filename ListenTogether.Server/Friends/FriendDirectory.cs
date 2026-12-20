using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace ListenTogether.Server.Friends;

public sealed class FriendDirectory
{
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };
    private readonly object _sync = new();
    private readonly string _path;
    private StoreState _state;

    public FriendDirectory(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        _path = Path.GetFullPath(path);
        if (!File.Exists(_path)) { _state = new StoreState(); return; }
        try { _state = JsonSerializer.Deserialize<StoreState>(File.ReadAllText(_path), Options) ?? new StoreState(); }
        catch (JsonException ex) { throw new InvalidDataException("The friend directory file is invalid and was not changed.", ex); }
    }

    public FriendRegistration Register(string displayName, string? accessToken = null)
    {
        displayName = ValidateName(displayName);
        lock (_sync)
        {
            if (!string.IsNullOrWhiteSpace(accessToken))
            {
                var existing = Find(accessToken) ?? throw new UnauthorizedAccessException("Friend identity authentication failed.");
                existing.DisplayName = displayName;
                Save();
                return new(existing.FriendCode, accessToken, displayName);
            }
            string code;
            do { code = NewCode(); } while (_state.Profiles.ContainsKey(code));
            var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
                .TrimEnd('=').Replace('+', '-').Replace('/', '_');
            _state.Profiles.Add(code, new StoredProfile
            {
                FriendCode = code, DisplayName = displayName, AccessTokenHash = Hash(token)
            });
            Save();
            return new(code, token, displayName);
        }
    }


    public string GetFriendCode(string accessToken)
    {
        lock (_sync)
            return Find(accessToken)?.FriendCode
                ?? throw new UnauthorizedAccessException("Friend identity authentication failed.");
    }

    public FriendSummary AddFriend(string accessToken, string friendCode)
    {
        lock (_sync)
        {
            var owner = Find(accessToken) ?? throw new UnauthorizedAccessException("Friend identity authentication failed.");
            var code = NormalizeCode(friendCode);
            if (code == owner.FriendCode) throw new ArgumentException("You cannot add yourself.");
            if (!_state.Profiles.TryGetValue(code, out var friend))
                throw new KeyNotFoundException("That friend code was not found on this server.");
            owner.Friends.Add(code);
            friend.Friends.Add(owner.FriendCode);
            Save();
            return new(friend.FriendCode, friend.DisplayName);
        }
    }

    public void RemoveFriend(string accessToken, string friendCode)
    {
        lock (_sync)
        {
            var owner = Find(accessToken) ?? throw new UnauthorizedAccessException("Friend identity authentication failed.");
            var code = NormalizeCode(friendCode);
            if (!_state.Profiles.TryGetValue(code, out var friend)) throw new KeyNotFoundException("That friend code was not found on this server.");
            owner.Friends.Remove(code);
            friend.Friends.Remove(owner.FriendCode);
            Save();
        }
    }

    public IReadOnlyList<FriendSummary> GetFriends(string accessToken)
    {
        lock (_sync)
        {
            var owner = Find(accessToken) ?? throw new UnauthorizedAccessException("Friend identity authentication failed.");
            return owner.Friends.Where(_state.Profiles.ContainsKey).Select(code => _state.Profiles[code])
                .OrderBy(profile => profile.DisplayName, StringComparer.OrdinalIgnoreCase)
                .Select(profile => new FriendSummary(profile.FriendCode, profile.DisplayName)).ToArray();
        }
    }

    private StoredProfile? Find(string token)
    {
        if (string.IsNullOrWhiteSpace(token)) return null;
        var hash = Convert.FromHexString(Hash(token));
        return _state.Profiles.Values.FirstOrDefault(profile =>
            CryptographicOperations.FixedTimeEquals(Convert.FromHexString(profile.AccessTokenHash), hash));
    }

    private void Save()
    {
        var parent = Path.GetDirectoryName(_path) ?? throw new InvalidOperationException("Invalid friend directory path.");
        Directory.CreateDirectory(parent);
        var temp = _path + ".tmp";
        try { File.WriteAllText(temp, JsonSerializer.Serialize(_state, Options)); File.Move(temp, _path, true); }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    private static string ValidateName(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 32)
            throw new ArgumentException("Display names must contain between 1 and 32 characters.");
        return name.Trim();
    }
    private static string NormalizeCode(string code)
    {
        if (string.IsNullOrWhiteSpace(code)) throw new ArgumentException("A friend code is required.");
        var value = code.Trim().ToUpperInvariant();
        if (value.Length != 10 || value.Any(c => !Alphabet.Contains(c)))
            throw new ArgumentException("Friend codes must contain ten valid characters.");
        return value;
    }
    private static string NewCode()
    {
        Span<char> chars = stackalloc char[10];
        for (var i = 0; i < chars.Length; i++) chars[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
        return new string(chars);
    }
    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    public sealed class StoreState
    {
        public StoreState() { }
        public Dictionary<string, StoredProfile> Profiles { get; set; } = new(StringComparer.Ordinal);
    }
    public sealed class StoredProfile
    {
        public StoredProfile() { }
        public string FriendCode { get; set; } = "";
        public string DisplayName { get; set; } = "";
        public string AccessTokenHash { get; set; } = "";
        public HashSet<string> Friends { get; set; } = new(StringComparer.Ordinal);
    }
}

public sealed record FriendRegistration(string FriendCode, string AccessToken, string DisplayName);
public sealed record FriendSummary(string FriendCode, string DisplayName);
