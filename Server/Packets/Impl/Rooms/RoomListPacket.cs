using ChatSocket.Server.Models;
using System.Text.Json.Serialization;

namespace ChatSocket.Server.Packets.Impl.Rooms;

public class RoomListPacket : BasePacket
{
    public Dictionary<Guid, Tuple<string, int>> Rooms { get; } = new();

    [JsonConstructor]
    public RoomListPacket(Dictionary<Guid, Tuple<string, int>> rooms)
    => Rooms = rooms;

    public RoomListPacket(IReadOnlyList<Room> rooms)
    {
        Rooms = new();
        foreach (var room in rooms)
            Rooms.Add(room.Owner, Tuple.Create(room.Name, room.Members.Count));
    }
}
