using System.Collections.Concurrent;

namespace ListenTogether.Server.Friends;

/// <summary>Tracks authenticated SignalR connections for friend presence. This state is intentionally transient.</summary>
public sealed class FriendPresenceRegistry
{
    private readonly ConcurrentDictionary<string, string> _connections = new(StringComparer.Ordinal);

    public void Register(string connectionId, string friendCode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionId);
        ArgumentException.ThrowIfNullOrWhiteSpace(friendCode);
        _connections[connectionId] = friendCode;
    }

    public void Remove(string connectionId) => _connections.TryRemove(connectionId, out _);

    public IReadOnlyList<string> GetConnections(string friendCode) =>
        _connections.Where(pair => string.Equals(pair.Value, friendCode, StringComparison.Ordinal))
            .Select(pair => pair.Key).ToArray();
}

public sealed record FriendPresenceSummary(
    string FriendCode,
    string DisplayName,
    bool IsOnline,
    bool IsHosting,
    string? SessionCode);
