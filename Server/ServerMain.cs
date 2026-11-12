public class ServerMain
{
    public async static Task<Server> BeginServer()
    {
        Console.WriteLine("Server Started");
        Server server = new Server();
        server.StartReceivingClients();
        server.BroadcastLobbyInfo();
        server.PrintServerInfo();
        return server;
    }
}