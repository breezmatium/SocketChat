using System;
using System.Collections.Generic;
using System.Text;

namespace ChatSocket.Server.Packets.Impl;

public class LoginPacket(Guid guid) : BasePacket
{
    public Guid RoomId { get; } = guid;
}
