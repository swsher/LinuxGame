public class ClientMain
{
    public async static Task<Client> BeginClient()
    {
        Console.WriteLine("Client Started");
        Client client = new Client();
        client.ConnectToServer();
        client.ListenForSessionPackets();
        return client;
    }
}