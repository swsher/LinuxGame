public class ClientMain
{
    public async static Task<Client> BeginClient()
    {
        Console.WriteLine("Client Started\nEnter server hostname or ip address:");
        Client client = new Client();
        client.ConnectToServer(Console.ReadLine());
        client.ListenForSessionPackets();
        return client;
    }
}