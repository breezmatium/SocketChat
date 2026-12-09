namespace ChatSocket.Server.Models;

public class Room(string name, Guid owner, List<Guid>? members = null)
{
    public string Name { get; } = name;
    public Guid Owner { get; } = owner;
    public List<Guid> Members { get; } = members ?? new() { owner };
}
