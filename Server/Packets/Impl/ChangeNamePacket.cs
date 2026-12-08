namespace ChatSocket.Server.Packets.Impl;

public class ChangeNamePacket(string name) : BasePacket
{
    public string Name { get; } = name;
}
