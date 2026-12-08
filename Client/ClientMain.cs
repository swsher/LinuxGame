public class ClientMain
{
    public async static Task<Client> BeginClient()
    {
        Console.WriteLine("Client Started");
        Client client = new Client();
        client.ConnectToServer("127.0.0.1");
        client.ListenForSessionPackets();
        return client;
    }
}