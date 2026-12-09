namespace ChatSocket.Server.Packets.Impl.Rooms;

public class CreateRoomPacket(string name) : BasePacket
{
    public string Name { get; } = name;
}
