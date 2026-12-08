using ChatSocket.Server.Models;
using System.Net.Sockets;

namespace ChatSocket.Server.Services;

public class UserService
{
    private readonly List<User> _users = new();

    public IReadOnlyList<User> GetUsers() => _users.AsReadOnly();

    public User? GetUser(Guid guid)
    {
        return _users.FirstOrDefault(u => u.Id == guid);
    }

    public User CreateUser(TcpClient client, string? name = null)
    {
        var user = new User(client, name);

        _users.Add(user);

        return user;
    }

    public bool UpdateUser(Guid guid, string name)
    {
        var user = _users.FirstOrDefault(u => u.Id == guid);
        if (user == null)
            return false;

        user.Name = name;

        return true;
    }

    public bool RemoveUser(Guid guid)
    {
        var user = _users.FirstOrDefault(u => u.Id == guid);

        if (user == null)
            return false;

        return _users.Remove(user);
    }
}
