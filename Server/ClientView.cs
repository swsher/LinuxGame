// server's view of a client
using System.Net;
using System.Net.Sockets;

public class ClientView : IDisposable
{
    public enum ConnectionStatus
    {
        Unconnected,
        SemiConnected,
        FullyConnected
    }

    public TcpClient Client { get; set; } = new TcpClient();
    public UdpClient Udpclient { get; set; } = new UdpClient();
    public ConnectionStatus Status { get; set; } = ConnectionStatus.Unconnected;
    public String Name { get; set; } = new String("unnamed");
    public int Lobby { get; set; } = -1;
    public bool InGame { get; set; } = false;
    public int ID { get; set; } = -1;

    public override String ToString()
    {
        if(Lobby == -1)
        {
            return $"Name: {Name}, not in lobby, not in game.";
        }
        else
        {
            if (InGame)
            {
                return $"Name: {Name}, in lobby {Lobby+1}, in game.";
            }
            else
            {
                return $"Name: {Name}, in lobby {Lobby+1}, not in game.";
            }
        }
    }

    public void Dispose()
    {
        Client?.Dispose();
    }
}