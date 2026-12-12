using ChatSocket.Server.Models;
using ChatSocket.Server.Packets;
using ChatSocket.Server.Packets.Impl;
using System.Collections.Concurrent;
using System.Net.Sockets;

namespace ChatSocket.Server.Services;

public class UserService
{
    private readonly ConcurrentDictionary<Guid, User> _users = new();
    private readonly IReadOnlyDictionary<Guid, User> _readOnlyUsers;

    public IReadOnlyDictionary<Guid, User> GetUsers() => _readOnlyUsers;

    public UserService()
    {
        _readOnlyUsers = _users.AsReadOnly();
    }

    public User? GetUser(Guid guid)
    {
        return _users.GetValueOrDefault(guid);
    }

    public User AddUser(TcpClient client, string name)
    {
        var user = new User(client, name);
        return _users.GetOrAdd(user.Id, user);
    }

    public bool UpdateUser(Guid guid, string name)
    {
        if (_users.TryGetValue(guid, out var user))
        {
            user.Name = name;
            return true;
        }

        return false;
    }

    public bool RemoveUser(Guid guid)
    {
        if (_users.TryRemove(guid, out var user))
        {
            user.Disconnect();
            return true;
        }

        return false;
    }

    public async Task<bool> WritePacketAsync(Guid id, BasePacket packet)
    {
        var user = _users.Values.FirstOrDefault(u => u.Id == id);
        if (user == null)
            return false;

        return await user.WritePacketAsync(packet);
    }

    public async Task<bool> WriteMessageAsync(Guid id, string text)
    {
        return await WritePacketAsync(id, new MessagePacket(text));
    }
}
