namespace ChatSocket.Server.Models;

public class Room(Guid owner, List<Guid>? members = null)
{
    public Guid Owner { get; } = owner;
    public List<Guid> Members { get; } = members ?? new() { owner };
}
