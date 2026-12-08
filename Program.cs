using ChatSocket.Server;

var server = new Server(1337);

_ = Task.Run(server.Start);

while (true)
{
    string input = Console.ReadLine() ?? "";
    if (string.IsNullOrWhiteSpace(input))
        continue;


}