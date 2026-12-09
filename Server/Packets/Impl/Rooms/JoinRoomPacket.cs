namespace ChatSocket.Server.Packets.Impl.Rooms;

public class JoinRoomPacket(Guid ownerId) : BasePacket
{
    public Guid OwnerId { get; } = ownerId;
}
