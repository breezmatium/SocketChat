namespace ChatSocket.Server.Packets.Impl;

public class LoginPacket(string name) : BasePacket
{
    public string Name { get; } = name;
}
