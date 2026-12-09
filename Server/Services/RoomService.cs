using ChatSocket.Server.Models;

namespace ChatSocket.Server.Services;

public class RoomService
{
    private readonly List<Room> _rooms = new();

    public IReadOnlyList<Room> GetRooms() => _rooms.AsReadOnly();


    // Member = Any member including owner
    public Room? GetRoomByMember(Guid member)
    {
        return _rooms.FirstOrDefault(r => r.Members.Contains(member));
    }

    // Owner = only owner
    public Room? GetRoomByOwner(Guid owner)
    {
        return _rooms.FirstOrDefault(r => r.Owner == owner);
    }

    public Room? AddRoom(string name, Guid owner, List<Guid>? members = null)
    {
        if (MemberInRoom(owner))
            return null;

        if (members != null && !members.Contains(owner))
            members.Add(owner);

        var room = new Room(name, owner);
        _rooms.Add(room);
        return room;
    }

    public bool RemoveRoom(Guid owner)
    {
        var room = _rooms.FirstOrDefault(r => r.Owner == owner);

        if (room == null)
            return false;

        return _rooms.Remove(room);
    }

    public bool AddMember(Guid owner, Guid member)
    {
        var room = _rooms.FirstOrDefault(r => r.Owner == owner);

        if (room == null || MemberInRoom(member))
            return false;

        room.Members.Add(member);
        return true;
    }

    public bool MemberInRoom(Guid member)
    {
        return _rooms.Any(r => r.Members.Contains(member));
    }

    public bool RemoveMember(Guid member)
    {
        var room = _rooms.FirstOrDefault(r => r.Members.Contains(member));

        if (room == null)
            return false;

        return room.Members.Remove(member);
    }
}
