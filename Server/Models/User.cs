using ChatSocket.Server.Packets;
using ChatSocket.Server.Packets.Impl;
using System.Buffers.Binary;
using System.Net.Sockets;
using System.Text.Json;

namespace ChatSocket.Server.Models;

public class User(TcpClient client, string name)
{
    public Guid Id { get; } = Guid.NewGuid();
    public string Name { get; set; } = name;

    private readonly TcpClient _client = client;
    private readonly NetworkStream _stream = client.GetStream();
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private int _isDisposed;

    public async Task<bool> WritePacketAsync(BasePacket packet, CancellationToken token = default)
    {
        if (!_client.Connected)
            return false;
        byte[] jsonBytes = JsonSerializer.SerializeToUtf8Bytes(packet);

        if (jsonBytes.Length > ushort.MaxValue)
            return false;

        byte[] buffer = new byte[2 + jsonBytes.Length];
        BinaryPrimitives.WriteUInt16LittleEndian(buffer, (ushort)jsonBytes.Length);
        jsonBytes.CopyTo(buffer, 2);

        await _writeLock.WaitAsync(token);

        try
        {
            if (!_client.Connected)
                return false;
            await _stream.WriteAsync(buffer, token);
        }
        finally
        {
            _writeLock.Release();
        }
        return true;
    }

    public async Task<bool> WriteMessageAsync(string text)
    {
        return await WritePacketAsync(new MessagePacket(text));
    }
    
    public async Task<BasePacket?> ReadPacketAsync(CancellationToken token = default)
    {
        if (!_client.Connected)
            return null;

        byte[] lengthBuffer = new byte[2];
        try
        {
            await _stream.ReadExactlyAsync(lengthBuffer, token);
        } catch (EndOfStreamException)
        {
            return null;
        }

        ushort length = BinaryPrimitives.ReadUInt16LittleEndian(lengthBuffer);
        if (length == 0) return null;

        byte[] payloadBuffer = new byte[length];
        await _stream.ReadExactlyAsync(payloadBuffer, token);

        return JsonSerializer.Deserialize<BasePacket>(payloadBuffer);
    }

    public bool Disconnect()
    {
        if (Interlocked.Exchange(ref _isDisposed, 1) == 1)
            return false;

        _client.Dispose();
        return true;
    }
}
