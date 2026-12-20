using ListenTogether.Server.Friends;

namespace ListenTogether.Tests.Friends;

public sealed class FriendDirectoryTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "ListenTogetherTests", Guid.NewGuid().ToString("N"));
    private string PathName => Path.Combine(_root, "friends.json");

    [Fact]
    public void Register_GeneratesUniqueCodeAndPrivateToken()
    {
        var store = new FriendDirectory(PathName);
        var a = store.Register("Alice");
        var b = store.Register("Bob");
        Assert.Equal(10, a.FriendCode.Length);
        Assert.NotEqual(a.FriendCode, b.FriendCode);
        Assert.NotEqual(a.FriendCode, a.AccessToken);
        Assert.NotEmpty(a.AccessToken);
    }

    [Fact]
    public void Register_AuthenticatesExistingIdentityAndUpdatesName()
    {
        var store = new FriendDirectory(PathName);
        var original = store.Register("Old name");
        var restored = store.Register("New name", original.AccessToken);
        Assert.Equal(original.FriendCode, restored.FriendCode);
        Assert.Equal("New name", restored.DisplayName);
    }

    [Fact]
    public void AddFriend_CreatesBilateralRelationship()
    {
        var store = new FriendDirectory(PathName);
        var alice = store.Register("Alice");
        var bob = store.Register("Bob");
        store.AddFriend(alice.AccessToken, bob.FriendCode);
        Assert.Contains(store.GetFriends(alice.AccessToken), friend => friend.FriendCode == bob.FriendCode);
        Assert.Contains(store.GetFriends(bob.AccessToken), friend => friend.FriendCode == alice.FriendCode);
    }

    [Fact]
    public void RelationshipsSurviveServerDirectoryRestart()
    {
        var store = new FriendDirectory(PathName);
        var alice = store.Register("Alice");
        var bob = store.Register("Bob");
        store.AddFriend(alice.AccessToken, bob.FriendCode);
        var restarted = new FriendDirectory(PathName);
        Assert.Contains(restarted.GetFriends(alice.AccessToken), friend => friend.FriendCode == bob.FriendCode);
    }

    [Fact]
    public void RejectsInvalidTokenAndSelfFriendship()
    {
        var store = new FriendDirectory(PathName);
        var alice = store.Register("Alice");
        Assert.Throws<UnauthorizedAccessException>(() => store.GetFriends("invalid"));
        Assert.Throws<ArgumentException>(() => store.AddFriend(alice.AccessToken, alice.FriendCode));
    }

    [Fact]
    public void RejectsUnknownFriendCode()
    {
        var store = new FriendDirectory(PathName);
        var alice = store.Register("Alice");
        Assert.Throws<KeyNotFoundException>(() => store.AddFriend(alice.AccessToken, "AAAAAAAAAA"));
    }

    [Fact]
    public void RejectsInvalidDisplayName()
    {
        var store = new FriendDirectory(PathName);
        Assert.Throws<ArgumentException>(() => store.Register(" "));
        Assert.Throws<ArgumentException>(() => store.Register(new string('x', 33)));
    }


    [Fact]
    public void RemoveFriend_RemovesRelationshipForBothUsers()
    {
        var store = new FriendDirectory(PathName);
        var alice = store.Register("Alice");
        var bob = store.Register("Bob");
        store.AddFriend(alice.AccessToken, bob.FriendCode);

        store.RemoveFriend(alice.AccessToken, bob.FriendCode);

        Assert.DoesNotContain(store.GetFriends(alice.AccessToken), friend => friend.FriendCode == bob.FriendCode);
        Assert.DoesNotContain(store.GetFriends(bob.AccessToken), friend => friend.FriendCode == alice.FriendCode);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }
}
