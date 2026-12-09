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
            var user = _userService.CreateUser(client);
            var id = user.Id;
            var stream = client.GetStream();

            try
            {
                while (true)
                {
                    BasePacket? packet = await ReadPacketAsync(stream);

                    switch (packet)
                    {
                        case JoinRoomPacket:
                            var loginPacket = (JoinRoomPacket) packet;

                            var roomId = loginPacket.OwnerId;

                            if (_roomService.GetRoomByOwner(roomId)?.Members?.Count >= 10)
                            {
                                await SendMessageAsync("[Server]: Комната заполнена", stream);
                            }
                            else if (_roomService.AddMember(roomId, user.Id))
                            {
                                await SendMessageAsync("[Server]: Вы вошли в комнату", stream);
                            } else
                            {
                                await SendMessageAsync("[Server]: Подключение не удалось", stream);
                            }
                            break;

                        case MessagePacket:
                            var messagePacket = (MessagePacket) packet;
                            var room = _roomService.GetRoomByMember(user.Id);

                            if (room == null)
                            {
                                await SendMessageAsync("[Server]: Вы не находитесь в комнате", stream);
                                break;
                            }

                            if (user.Name == null)
                                throw new InvalidOperationException("Nickname is null");

                            await BroadcastPacketAsync(user.Id, new MessagePacket($"[{user.Name}]: {messagePacket.Text}"));

                            break;
                        case LoginPacket:
                            var changeNamePacket = (LoginPacket) packet;
                            string name = changeNamePacket.Name;
                            if (string.IsNullOrWhiteSpace(name))
                            {
                                await SendPacketAsync(new MessagePacket("[Server]: Некорректное имя"), stream);
                                break;
                            }
                            user.Name = name;
                            await SendPacketAsync(new MessagePacket("[Server]: Вы вошли"), stream);
                            break;
                        case RoomListPacket:
                            var rooms = _roomService.GetRooms();
                            await SendPacketAsync(new RoomListPacket(rooms), stream);
                            break;
                        case CreateRoomPacket:
                            var createRoomPacket = (CreateRoomPacket) packet;
                            room = _roomService.AddRoom(createRoomPacket.Name, user.Id);
                            if (room == null)
                            {
                                await SendMessageAsync("[Server]: У вас уже есть комната", stream);
                            }
                            else
                            {
                                await SendMessageAsync("[Server]: Вы создали комнату", stream);
                            }
                            break;
                        case DeleteRoomPacket:
                            var removed = _roomService.RemoveRoom(user.Id);
                            if (!removed)
                            {
                                await SendMessageAsync("[Server]: У вас нет своей комнаты", stream);
                            } else
                            {
                                await SendMessageAsync("[Server]: Комната удалена", stream);
                            }
                            break;
                        case null:
                            throw new InvalidDataException("Packet is null");
                        default:
                            throw new InvalidDataException("Unknown packet");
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
                var room = _roomService.GetRoomByMember(id);
                if (room != null)
                {
                    _roomService.RemoveMember(id);
                    if (room.Owner == id)
                    {
                        _roomService.RemoveRoom(id);
                        await BroadcastMessageAsync(id, "[Server]: Комната удалена");
                    } else
                    {
                        await BroadcastMessageAsync(id, $"[Server]: Пользователь '{user.Name}' вышел");
                    }
                }
            }
        }
    }

    public async Task<BasePacket?> ReadPacketAsync(NetworkStream stream)
    {
        byte[] lengthBuffer = new byte[2];
        await stream.ReadExactlyAsync(lengthBuffer);

        ushort packetLength = BinaryPrimitives.ReadUInt16LittleEndian(lengthBuffer);

        byte[] payload = new byte[packetLength];
        await stream.ReadExactlyAsync(payload);

        var packet = JsonSerializer.Deserialize<BasePacket>(payload);

        return packet;
    }

    public async Task SendPacketAsync(BasePacket packet, NetworkStream stream)
    {
        byte[] jsonBytes = JsonSerializer.SerializeToUtf8Bytes(packet);

        if (jsonBytes.Length > ushort.MaxValue)
            throw new ArgumentException("Пакет превышает 64 КБ.");

        byte[] buffer = new byte[2 + jsonBytes.Length];
        BinaryPrimitives.WriteUInt16LittleEndian(buffer, (ushort)jsonBytes.Length);
        jsonBytes.CopyTo(buffer, 2);

        await stream.WriteAsync(buffer);
    }

    public async Task SendMessageAsync(string text, NetworkStream stream)
    {
        await SendPacketAsync(new MessagePacket(text), stream);
    }

    public async Task BroadcastPacketAsync(Guid memberId, BasePacket packet)
    {
        foreach (var userId in _roomService.GetRoomByMember(memberId)?.Members ?? [])
        {
            var user = _userService.GetUser(userId);
            if (user == null)
                continue;

            await SendPacketAsync(packet, user.Client.GetStream());
        }
    }

    public async Task BroadcastMessageAsync(Guid memberId, string text)
    {
        await BroadcastPacketAsync(memberId, new MessagePacket(text));
    }
}
