using ChatSocket.Server;

var server = new Server(1337);

await server.Start();