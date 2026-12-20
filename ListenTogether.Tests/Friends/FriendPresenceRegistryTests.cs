using ListenTogether.Server.Friends;

namespace ListenTogether.Tests.Friends;

public sealed class FriendPresenceRegistryTests
{
    [Fact]
    public void Register_TracksAuthenticatedConnectionsForFriend()
    {
        var presence = new FriendPresenceRegistry();

        presence.Register("connection-1", "FRIENDCODE1");
        presence.Register("connection-2", "FRIENDCODE1");

        Assert.Equal(2, presence.GetConnections("FRIENDCODE1").Count);
        Assert.Empty(presence.GetConnections("FRIENDCODE2"));
    }

    [Fact]
    public void Remove_OnlyRemovesTheDisconnectedConnection()
    {
        var presence = new FriendPresenceRegistry();
        presence.Register("connection-1", "FRIENDCODE1");
        presence.Register("connection-2", "FRIENDCODE1");

        presence.Remove("connection-1");

        Assert.Equal(new[] { "connection-2" }, presence.GetConnections("FRIENDCODE1"));
    }

    [Fact]
    public void Register_ReassociatesConnectionWhenIdentityChanges()
    {
        var presence = new FriendPresenceRegistry();
        presence.Register("connection-1", "FRIENDCODE1");

        presence.Register("connection-1", "FRIENDCODE2");

        Assert.Empty(presence.GetConnections("FRIENDCODE1"));
        Assert.Equal(new[] { "connection-1" }, presence.GetConnections("FRIENDCODE2"));
    }
}
