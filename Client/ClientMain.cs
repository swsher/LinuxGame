public class ClientMain
{
    public static void BeginClient()
    {
        Console.WriteLine("Client Started");
        SessionPacket packet = new SessionPacket();
        SessionPacket.SendPacket(packet, "127.0.0.1", 13001);
    }
}