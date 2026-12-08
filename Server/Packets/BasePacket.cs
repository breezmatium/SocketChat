using ChatSocket.Server.Packets.Impl;
using System.Text.Json.Serialization;

namespace ChatSocket.Server.Packets;


[JsonPolymorphic(TypeDiscriminatorPropertyName = "t")]
[JsonDerivedType(typeof(LoginPacket), "login")]
[JsonDerivedType(typeof(MessagePacket), "chat")]
public abstract class BasePacket { }
