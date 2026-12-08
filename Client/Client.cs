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
    
    public enum ClientState
    {
        Unconnected,
        Connected,
        Named,
        InLobby,
        InGame,    
    }

    public TcpClient Tcpclient { get; set; } = new TcpClient();
    public UdpClient Udpclient { get; set; } = new UdpClient();
    public CancellationTokenSource CloseTokenSource { get; set; } = new CancellationTokenSource();
    public ClientState State { get; set; } = ClientState.Unconnected;
    public Game ClientGame { get; set; } = new Game();
    public Game.Action CurrentAction { get; set; } = Game.Action.Nothing; // as thread unsafe as physically possible heart
    public int[] PlayerPositions { get; set; } = []; // more thread unsafety

    public async void ConnectToServer(String hostname)
    {
        Tcpclient = new TcpClient(hostname, 13001);
        Udpclient = new UdpClient(13002);
        Udpclient.Connect(hostname, 13003);
        State = ClientState.Connected;
    }

    // the sins keep getting worse
    // wasting a whole thread to wait for input skull
    public async void ReadKeyInput()
    {
        while(!CloseTokenSource.IsCancellationRequested)
        {
            ConsoleKey keyPress = (await Task.Run(() => Console.ReadKey(false))).Key;
            if(State == ClientState.Named)
            {
                switch(keyPress)
                {
                    case ConsoleKey.D1:
                        JoinLobby(0);
                        break;
                    case ConsoleKey.D2:
                        JoinLobby(1);
                        break;
                    case ConsoleKey.D3:
                        JoinLobby(2);
                        break;
                    case ConsoleKey.D4:
                        JoinLobby(3);
                        break;
                }
            }
            else if(State == ClientState.InGame)
            {
                switch(keyPress)
                {
                    case ConsoleKey.D:
                        CurrentAction = Game.Action.MoveRight;
                        break;
                    case ConsoleKey.A:
                        CurrentAction = Game.Action.MoveLeft;
                        break;
                }
            }
        }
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

    public async void JoinLobby(int lobby)
    {
        SessionPacket packet = new SessionPacket();
        packet.TypeOfSender = SessionPacket.SenderType.Client;
        packet.TypeOfPacket = SessionPacket.PacketType.RequestLobby;
        packet.Value = lobby;
        SendSessionPacket(packet);
    }

    public async void PrintLobbyInfo(SessionPacket packet)
    {
        Console.WriteLine("\n\n\n\n\n\nLobbies");
        string[] lobbyString = new string(packet.CharString).Split(",");
        foreach ((int i, string lobby) in lobbyString.Index())
        {
            if(i > 3)
            {
                break;
            }
            string[] lobbyInfo = lobby.Split("/");
            Console.WriteLine($"Lobby {i+1}: Players {lobbyInfo[0]}/{lobbyInfo[1]}");
        }   
    }

    public async void SendGamePacket(GamePacket packet)
    {
        byte[] data = packet.SerializeToByteArray();
        await Udpclient.SendAsync(data, data.Length);    
    }

    public async void ListenForGamePackets()
    {
        while(State == ClientState.InGame)
        {
           byte[] data = (await Udpclient.ReceiveAsync()).Buffer;
           PlayerPositions = GamePacket.GetPositionsFromByteArray(data);
           ClientGame.UpdateAliveInfo(GamePacket.GetAliveFromByteArray(data));
        }    
    }

    public async void UpdateGameState(SessionPacket packet)
    {
        switch(packet.CharString[0])
        {
            case 't':
                ClientGame.UpdateFPTInfo((int)packet.Value);
                break;
            case 'm':
                ClientGame.UpdateFMInfo((int)packet.Value);
                break;
            case 'b':
                for(int i = 1; i < 21; ++i)
                {
                    bool[] blocks = new bool[20];
                    if(packet.CharString[i] == 't')
                    {
                        blocks[i] = true;
                    }
                }
                break;
        }
    }

    public async void DoCountdown()
    {
        State = ClientState.InGame;
        Console.WriteLine("Game beginning in 5");
        await Task.Delay(1000);
        Console.WriteLine("Game beginning in 4");
        await Task.Delay(1000);
        Console.WriteLine("Game beginning in 3");
        await Task.Delay(1000);
        Console.WriteLine("Game beginning in 2");
        await Task.Delay(1000);
        Console.WriteLine("Game beginning in 1");
        await Task.Delay(1000);
        Console.WriteLine("Game beginning");
    }

    public async void StartGame(SessionPacket packet)
    {
        ClientGame.InitGame(4, (int)packet.Value);
        const long ticksPerFrame = 333333;
        while(State == ClientState.InGame)
        {
            long startTime = DateTime.Now.Ticks;
            ClientGame.DoTick(CurrentAction);
            ClientGame.PrintGame(PlayerPositions);

            GamePacket clientUpdate = new GamePacket();
            clientUpdate.Alive = ClientGame.Alive ? 1 : 0;
            clientUpdate.Positions[0] = ClientGame.Alive ? (byte)ClientGame.PlayerPos : (byte)255;
            SendGamePacket(clientUpdate);

            long endTime = DateTime.Now.Ticks;
            long ticksToWait = Math.Max(ticksPerFrame-(endTime-startTime), 0);
            await Task.Delay((int)ticksToWait/10000);
        }
    }

    public async void EndGame(SessionPacket packet)
    {
        Console.WriteLine($"Game winner: {packet.CharString}");
        State = ClientState.Named;    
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
                    State = ClientState.Named;
                    ReadKeyInput();
                    break;
                case SessionPacket.PacketType.InvalidName:
                    Console.Out.WriteLineAsync("Name rejected");
                    break;
                case SessionPacket.PacketType.SendLobbyInfo:
                    PrintLobbyInfo(packet);
                    break;
                case SessionPacket.PacketType.ValidLobby:
                    Console.Out.WriteLineAsync("\nLobby join accepted");
                    State = ClientState.InLobby;
                    break;
                case SessionPacket.PacketType.InvalidLobby:
                    Console.Out.WriteLineAsync("\nLobby join rejected");
                    break;
                case SessionPacket.PacketType.BeginCountdown:
                    DoCountdown();
                    break;
                case SessionPacket.PacketType.StartGame:
                    StartGame(packet);
                    break;
                case SessionPacket.PacketType.EndGame:
                    EndGame(packet);
                    break;
                case SessionPacket.PacketType.SendGameState:
                    UpdateGameState(packet);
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