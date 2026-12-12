namespace ChatSocket.Server.Packets.Impl.Rooms;

public class RoomListPacket(IReadOnlyDictionary<Guid, string> rooms) : BasePacket
{
    public IReadOnlyDictionary<Guid, string> Rooms { get; } = rooms;
}
