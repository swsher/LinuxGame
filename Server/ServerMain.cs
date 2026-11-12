using System.Net;
using System.Net.Sockets;

public class ServerMain
{
    public static void BeginServer()
    {
        Console.WriteLine("Server Started");
        Server server = new Server();
        server.StartReceivingClients();
    }
}