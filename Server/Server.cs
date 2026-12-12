using ChatSocket.Server.Packets;
using ChatSocket.Server.Packets.Impl;
using ChatSocket.Server.Packets.Impl.Rooms;
using ChatSocket.Server.Services;
using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;

namespace ChatSocket.Server;

public class Server
{
    private readonly UserService _userService;
    private readonly RoomService _roomService;
    private readonly TcpListener _listener;

    public Server(ushort port)
    {
        _listener = new TcpListener(IPAddress.Any, port);
        _userService = new UserService();
        _roomService = new RoomService();
    }

    public async Task Start()
    {
        _listener.Start();
        while (true)
        {
            var client = await _listener.AcceptTcpClientAsync();
            _ = Task.Run(async () => await HandleClientAsync(client));
        }
    }

    public async Task HandleClientAsync(TcpClient client)
    {
        using (client)
        {

            var user = _userService.AddUser(client, "WAIT_REGISTER");
            var id = user.Id;

            BasePacket? packet = await user.ReadPacketAsync();
            if (!(packet is LoginPacket)) user.Disconnect();


            try
            {
                while (true)
                {
                    packet = await user.ReadPacketAsync();

                    switch (packet)
                    {
                        case JoinRoomPacket joinRoomPacket:
                            var roomId = joinRoomPacket.OwnerId;

                            if (_roomService.AddMember(roomId, user))
                            {
                                await user.WriteMessageAsync("[Server]: Вы вошли в комнату");
                            } else
                            {
                                await user.WriteMessageAsync("[Server]: Комнаты не существует");
                            }
                            break;

                        case MessagePacket messagePacket:
                            await _roomService.BroadcastMessageAsync(id, $"[{user.Name}]: {messagePacket.Text}", true);
                            break;
                        case RoomListPacket:
                            var rooms = _roomService.GetRooms();
                            var roomNames = rooms.Values.ToDictionary(room => room.OwnerId, room => room.Title);

                            await user.WritePacketAsync(new RoomListPacket(roomNames));
                            break;
                        case CreateRoomPacket createRoomPacket:
                            if (_roomService.AddRoom(createRoomPacket.Name, id))
                            {
                                await user.WriteMessageAsync("[Server]: Вы создали комнату");
                            } else
                            {
                                await user.WriteMessageAsync("[Server]: У вас уже есть комната");
                            }
                            break;
                        case LeaveRoomPacket leaveRoomPacket:
                            if (_roomService.RemoveRoom(user.Id))
                            {
                                await user.WriteMessageAsync("[Server]: Вы вышли из комнаты");
                            } else
                            {
                                await user.WriteMessageAsync("[Server]: У вас нету своей комнаты");
                            }
                            break;
                        case null:
                            throw new InvalidDataException("[Server]: Packet is null");
                        default:
                            throw new InvalidDataException("[Server]: Unknown packet");
                    }
                }
            }
            catch (EndOfStreamException)
            {
                Console.WriteLine($"[{id}] Connection closed");
            }
            catch (IOException)
            {
                Console.WriteLine($"[{id}] Connection refused");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[{id}] Error '{ex.Message}'");
            }
            finally
            {
                _userService.RemoveUser(id);
                var room = _roomService.GetRoom(id, true);
                if (room != null)
                {
                    _roomService.RemoveMember(id);
                    if (room.OwnerId == id)
                    {
                        await room.BroadcastMessageAsync("[Server]: Комната удалена");
                        _roomService.RemoveRoom(id);
                    } else
                    {
                        await room.BroadcastMessageAsync($"[Server]: Пользователь '{user.Name}' вышел");
                    }
                }
            }
        }
    }
}
