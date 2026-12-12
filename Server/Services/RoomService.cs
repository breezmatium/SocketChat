using ChatSocket.Server.Models;
using ChatSocket.Server.Packets;
using ChatSocket.Server.Packets.Impl;
using System.Collections.Concurrent;

namespace ChatSocket.Server.Services;

public class RoomService
{
    private readonly ConcurrentDictionary<Guid, Room> _rooms = new();
    private readonly IReadOnlyDictionary<Guid, Room> _readOnlyRooms;

    public RoomService()
    {
        _readOnlyRooms = _rooms.AsReadOnly();
    }

    public IReadOnlyDictionary<Guid, Room> GetRooms() => _readOnlyRooms;


    public Room? GetRoom(Guid id, bool searchInMembers = false)
    {
        return _rooms.Values.FirstOrDefault(
            (room) => room.OwnerId == id || (searchInMembers && room.ContainsMember(id))
        );
    }

    public bool AddRoom(string name, Guid id)
    {
        if (IsMemberInRoom(id))
            return false;

        var room = new Room(name, id);
        return _rooms.TryAdd(id, room);
    }

    public bool RemoveRoom(Guid id)
    {
        return _rooms.TryRemove(id, out _);
    }

    public bool AddMember(Guid id, User user)
    {
        var room = _rooms.Values.FirstOrDefault(r => r.OwnerId == id);

        if (room == null)
            return false;

        return room.AddMember(user);
    }

    public bool IsMemberInRoom(Guid id)
    {
        return _rooms.Values.Any(r => r.ContainsMember(id));
    }

    public bool RemoveMember(Guid id)
    {
        var room = _rooms.Values.FirstOrDefault(r => r.ContainsMember(id));

        if (room == null)
            return false;

        return room.RemoveMember(id);
    }

    public async Task<bool> BroadcastPacketAsync(Guid id, BasePacket packet, bool searchInMembers = false)
    {
        var room = GetRoom(id, searchInMembers);

        if (room == null)
            return false;

        await room.BroadcastPacketAsync(packet);
        return true;
    }

    public async Task<bool> BroadcastMessageAsync(Guid id, string text, bool searchInMembers = false)
    {
        return await BroadcastPacketAsync(id, new MessagePacket(text), searchInMembers);
    }
}
