using ChatSocket.Server.Packets;
using ChatSocket.Server.Packets.Impl;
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
            var stream = client.GetStream();

            try
            {
                while (true)
                {
                    BasePacket? packet = await ReadPacketAsync(stream);

                    switch (packet)
                    {
                        case LoginPacket:
                            var loginPacket = (LoginPacket) packet;

                            var roomId = loginPacket.RoomId;

                            _roomService.AddMember(roomId, user.Id);
                            break;

                        case MessagePacket:
                            var messagePacket = (MessagePacket) packet;
                            var room = _roomService.GetRoomByMember(user.Id);

                            if (room == null)
                            {
                                await SendPacketAsync(new MessagePacket("[Server]: Гребень нахуй ты пишешь если ты не в руме"), user.Client.GetStream());
                                break;
                            }

                            if (user.Name == null)
                                throw new InvalidOperationException("Nickname is null");

                            await BroadcastPacketAsync(user.Id, new MessagePacket($"[{user.Name}]: {messagePacket.Text}"));

                            break;
                        case ChangeNamePacket:
                            var changeNamePacket = (ChangeNamePacket) packet;
                            string name = changeNamePacket.Name;
                            if (string.IsNullOrWhiteSpace(name))
                            {
                                await SendPacketAsync(new MessagePacket("[Server]: Кретин убейся"), user.Client.GetStream());
                                break;
                            }
                            await SendPacketAsync(new MessagePacket("[Server]: Ваше имя изменено"), user.Client.GetStream());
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
                Console.WriteLine($"[{user.Id}] Connection closed");
            }
            catch (IOException)
            {
                Console.WriteLine($"[{user.Id}] Connection refused");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[{user.Id}] Error '{ex.Message}'");
            }
            finally
            {
                _userService.RemoveUser(user.Id);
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

    public async Task BroadcastPacketAsync(Guid memberId, BasePacket packet)
    {
        foreach (var userId in _roomService.GetRoomByOwner(memberId)?.Members ?? [])
        {
            var user = _userService.GetUser(userId);
            if (user == null)
                continue;

            await SendPacketAsync(packet, user.Client.GetStream());
        }
    }
}
