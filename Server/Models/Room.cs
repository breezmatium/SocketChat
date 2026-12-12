using ChatSocket.Server.Packets;
using ChatSocket.Server.Packets.Impl;
using System.Collections.Concurrent;

namespace ChatSocket.Server.Models;

public class Room(string title, Guid ownerId)
{
    public string Title { get; } = title;
    public Guid OwnerId { get; } = ownerId;
    public ConcurrentDictionary<Guid, User> _members = new();

    public async Task BroadcastPacketAsync(BasePacket packet)
    {
        foreach (var (_, member) in _members)
        {
            await member.WritePacketAsync(packet);
        }
    }

    public async Task BroadcastMessageAsync(string text)
    {
        await BroadcastPacketAsync(new MessagePacket(text));
    }

    public bool AddMember(User user)
    {
        return _members.TryAdd(user.Id, user);
    }

    public bool RemoveMember(Guid id)
    {
        return _members.TryRemove(id, out _);
    }

    public bool ContainsMember(Guid guid)
    {
        return _members.ContainsKey(guid);
    }
}
