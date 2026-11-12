public class EntryPoint
{
    public static void Main(string[] args)
    {   
        if(args.Length >= 1 && args[0] == "server")
        {
            Console.WriteLine("Running as Server");
            ServerMain.BeginServer();
        }
        else
        {
            Console.WriteLine("Running as Client");
            ClientMain.BeginClient();
        }
    }
}