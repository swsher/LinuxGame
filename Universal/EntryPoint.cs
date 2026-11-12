public class EntryPoint
{
    public async static Task Main(string[] args)
    {   
        if(args.Length >= 1 && args[0] == "server")
        {
            Console.WriteLine("Running as Server");
            Server server = await ServerMain.BeginServer(); // mfers would stone me to death for this code
            await Task.Delay(-1, server.CloseTokenSource.Token);
        }
        else
        {
            Console.WriteLine("Running as Client");
            Client client = await ClientMain.BeginClient();
            await Task.Delay(-1, client.CloseTokenSource.Token);
        }
    }
}