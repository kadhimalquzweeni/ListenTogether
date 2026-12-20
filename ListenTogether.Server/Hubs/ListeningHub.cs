using ListenTogether.Core.Sessions;
using ListenTogether.Server.Friends;
using ListenTogether.Server.Sessions;
using Microsoft.AspNetCore.SignalR;

namespace ListenTogether.Server.Hubs;

public sealed class ListeningHub(SessionRegistry sessions, FriendDirectory friends, FriendPresenceRegistry presence) : Hub
{
    public Task<FriendRegistration> RegisterFriend(string displayName, string? accessToken = null)
    {
        try { return Task.FromResult(friends.Register(displayName, accessToken)); }
        catch (Exception ex) when (ex is ArgumentException or UnauthorizedAccessException)
        { throw new HubException(ex.Message); }
    }

    public Task<FriendSummary> AddFriend(string accessToken, string friendCode)
    {
        try { return Task.FromResult(friends.AddFriend(accessToken, friendCode)); }
        catch (Exception ex) when (ex is ArgumentException or UnauthorizedAccessException or KeyNotFoundException)
        { throw new HubException(ex.Message); }
    }

    public Task RemoveFriend(string accessToken, string friendCode)
    {
        try { friends.RemoveFriend(accessToken, friendCode); return Task.CompletedTask; }
        catch (Exception ex) when (ex is ArgumentException or UnauthorizedAccessException or KeyNotFoundException)
        { throw new HubException(ex.Message); }
    }

    public Task<IReadOnlyList<FriendSummary>> GetFriends(string accessToken)
    {
        try { return Task.FromResult(friends.GetFriends(accessToken)); }
        catch (UnauthorizedAccessException ex) { throw new HubException(ex.Message); }
    }


    public Task RegisterFriendPresence(string accessToken)
    {
        try
        {
            var friendCode = friends.GetFriendCode(accessToken);
            presence.Register(Context.ConnectionId, friendCode);
            return Task.CompletedTask;
        }
        catch (UnauthorizedAccessException ex) { throw new HubException(ex.Message); }
    }

    public Task<IReadOnlyList<FriendPresenceSummary>> GetFriendPresence(string accessToken)
    {
        try
        {
            var result = friends.GetFriends(accessToken).Select(friend =>
            {
                var connections = presence.GetConnections(friend.FriendCode);
                var sessionCode = connections.Select(connectionId =>
                        sessions.TryGetSessionCode(connectionId, out var code) ? code : null)
                    .FirstOrDefault(code => code is not null);
                var isHosting = connections.Any(sessions.IsHost);
                return new FriendPresenceSummary(friend.FriendCode, friend.DisplayName,
                    connections.Count > 0, isHosting, isHosting ? sessionCode : null);
            }).ToArray();
            return Task.FromResult<IReadOnlyList<FriendPresenceSummary>>(result);
        }
        catch (UnauthorizedAccessException ex) { throw new HubException(ex.Message); }
    }

    public async Task<SessionInvitation> CreateSession(string displayName)
    {
        try
        {
            var invitation = sessions.CreateSession(Context.ConnectionId, displayName);
            try { await Groups.AddToGroupAsync(Context.ConnectionId, invitation.Code, Context.ConnectionAborted); return invitation; }
            catch { sessions.RemoveConnection(Context.ConnectionId); throw; }
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException) { throw new HubException(ex.Message); }
    }

    public async Task<SessionJoinResult> JoinSession(string code, string displayName)
    {
        try
        {
            var result = sessions.JoinSession(Context.ConnectionId, code, displayName);
            try
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, result.Invitation.Code, Context.ConnectionAborted);
                await Clients.OthersInGroup(result.Invitation.Code).SendAsync("ParticipantJoined", result.JoinedParticipant, Context.ConnectionAborted);
                return result;
            }
            catch { sessions.RemoveConnection(Context.ConnectionId); throw; }
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or KeyNotFoundException) { throw new HubException(ex.Message); }
    }

    public async Task PublishPeerCandidate(PeerCandidate candidate)
    {
        if (candidate is null || !candidate.IsValid) throw new HubException("The peer candidate is invalid.");
        if (!sessions.TryGetSessionCode(Context.ConnectionId, out var code))
            throw new HubException("Join a listening session before publishing peer candidates.");
        await Clients.OthersInGroup(code).SendAsync("PeerCandidateReceived", new PeerCandidateMessage(Context.ConnectionId, candidate), Context.ConnectionAborted);
    }

    public string GetConnectionId() => Context.ConnectionId;

    public async Task PublishPeerKeyOffer(PeerKeyOffer offer)
    {
        if (offer is null || offer.PublicKey is null || offer.PublicKey.Length is < 64 or > 512 ||
            offer.Nonce is null || offer.Nonce.Length != 32 ||
            !string.Equals(offer.FromConnectionId, Context.ConnectionId, StringComparison.Ordinal) ||
            !sessions.TryGetPeerSession(offer.SessionId, Context.ConnectionId, offer.ToConnectionId))
            throw new HubException("The peer key offer is invalid or the target is not in this session.");
        await Clients.Client(offer.ToConnectionId).SendAsync("PeerKeyOfferReceived", new PeerKeyOfferMessage(Context.ConnectionId, offer), Context.ConnectionAborted);
    }

    public async Task PublishPeerKeyProof(Guid sessionId, string toConnectionId, byte[] transcriptHash, byte[] proof)
    {
        if (transcriptHash is null || transcriptHash.Length != 32 || proof is null || proof.Length != 32 ||
            !sessions.TryGetPeerSession(sessionId, Context.ConnectionId, toConnectionId))
            throw new HubException("The peer key confirmation is invalid or the target is not in this session.");
        await Clients.Client(toConnectionId).SendAsync("PeerKeyProofReceived",
            new PeerKeyProofMessage(sessionId, Context.ConnectionId, toConnectionId, transcriptHash, proof), Context.ConnectionAborted);
    }

    public async Task LeaveSession()
    {
        presence.Remove(Context.ConnectionId);
        presence.Remove(Context.ConnectionId);
        var departure = sessions.RemoveConnection(Context.ConnectionId);
        if (departure is null) return;
        if (departure.IsHost) await Clients.Group(departure.Code).SendAsync("SessionEnded", "The host ended the listening session.");
        else await Clients.OthersInGroup(departure.Code).SendAsync("ParticipantLeft", departure.Participant);
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, departure.Code, Context.ConnectionAborted);
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var departure = sessions.RemoveConnection(Context.ConnectionId);
        if (departure is not null)
        {
            if (departure.IsHost) await Clients.Group(departure.Code).SendAsync("SessionEnded", "The host disconnected.");
            else await Clients.OthersInGroup(departure.Code).SendAsync("ParticipantLeft", departure.Participant);
        }
        await base.OnDisconnectedAsync(exception);
    }
}
