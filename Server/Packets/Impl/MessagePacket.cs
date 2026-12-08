namespace ChatSocket.Server.Packets.Impl;

public class MessagePacket(string text) : BasePacket
{
    public string Text { get; } = text;
}
