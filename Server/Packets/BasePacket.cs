using ChatSocket.Server.Packets.Impl;
using ChatSocket.Server.Packets.Impl.Rooms;
using System.Text.Json.Serialization;

namespace ChatSocket.Server.Packets;


[JsonPolymorphic(TypeDiscriminatorPropertyName = "t")]
[JsonDerivedType(typeof(JoinRoomPacket), "join_room")]
[JsonDerivedType(typeof(MessagePacket), "chat")]
[JsonDerivedType(typeof(LoginPacket), "login")]
[JsonDerivedType(typeof(CreateRoomPacket), "create_room")]
[JsonDerivedType(typeof(RoomListPacket), "rooms")]
[JsonDerivedType(typeof(DeleteRoomPacket), "delete_room")]
public abstract class BasePacket { }
