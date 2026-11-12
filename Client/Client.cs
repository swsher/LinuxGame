using System.Net;
using System.Net.Sockets;

// Connection Process
// Client -> Server form tcp connection | Fail gracefully, inform user that server can't be connected to.
// Client semi-connected
// Server -> Client request name
// Client -> Server give name
// Client fully-connected
// Periodic Server -> Client lobby info 
// Client -> Server join/leave lobby
// Client -> Server start lobby
//
// Server -> Client init UDP
// 
//
//
public class Client : IDisposable
{
    
    public TcpClient Tcpclient { get; set; } = new TcpClient();
    public CancellationTokenSource CloseTokenSource { get; set; } = new CancellationTokenSource();

    public async void ConnectToServer()
    {
        Tcpclient = new TcpClient("127.0.0.1", 13001);
    }

    public async void SendSessionPacket(SessionPacket packet)
    {
        NetworkStream netStream = Tcpclient.GetStream();
        byte[] data = packet.SerializeToByteArray();
        await netStream.WriteAsync(data);
    }

    public async void GetName()
    {
        string? name = null;
        while(name == null) 
        {
            await Console.Out.WriteLineAsync("Enter name: ");
            name = await Task.Run(() => Console.ReadLine());
        }
        SessionPacket packet = new SessionPacket();
        packet.TypeOfSender = SessionPacket.SenderType.Client;
        packet.TypeOfPacket = SessionPacket.PacketType.RequestName;
        for(int i = 0; i < Math.Min(40, name.Length); ++i)
        {
            packet.CharString[i] = name[i];
        }
        SendSessionPacket(packet);
    }

    public async void ListenForSessionPackets()
    {
        NetworkStream netStream = Tcpclient.GetStream();
        byte[] data = new byte[SessionPacket.PacketSizeBytes];
        while(!CloseTokenSource.IsCancellationRequested)
        {
            await netStream.ReadExactlyAsync(data, 0, SessionPacket.PacketSizeBytes, CloseTokenSource.Token);
            SessionPacket packet = SessionPacket.DeserializeFromByteArray(data);
            switch(packet.TypeOfPacket)
            {
                case SessionPacket.PacketType.RequestName:
                    GetName();
                    break;
                case SessionPacket.PacketType.ValidName:
                    Console.Out.WriteLineAsync("Name accepted");
                    break;
                case SessionPacket.PacketType.InvalidName:
                    Console.Out.WriteLineAsync("Name rejected");
                    break;
            }
        }
    }

    public void Dispose()
    {
        CloseTokenSource.Cancel();
        Tcpclient.Dispose();
    }
}