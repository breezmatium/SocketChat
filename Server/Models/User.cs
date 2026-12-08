using System.Net.Sockets;

namespace ChatSocket.Server.Models;

public class User(TcpClient client, string? name = null)
{
    public Guid Id { get; } = Guid.NewGuid();
    public TcpClient Client { get; } = client;

    public string? Name { get; set; } = name;
}
