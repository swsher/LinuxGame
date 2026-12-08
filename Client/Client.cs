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
        Tcpclient = new TcpClient(hostname.Trim(), 13001);
        Udpclient = new UdpClient(13002);
        byte[] data = new byte[SessionPacket.PacketSizeBytes];
        await Tcpclient.GetStream().ReadExactlyAsync(data, 0, SessionPacket.PacketSizeBytes);
        int port = (int)SessionPacket.DeserializeFromByteArray(data).Value;
        Console.WriteLine(port);
        Udpclient.Connect(hostname.Trim(), port);
        State = ClientState.Connected;
    }

    // the sins keep getting worse
    // wasting a whole thread to wait for input skull
    public async void ReadKeyInput()
    {
        while(!CloseTokenSource.IsCancellationRequested)
        {
            ConsoleKey keyPress = (await Task.Run(() => Console.ReadKey(true))).Key;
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
                    case ConsoleKey.RightArrow:
                        CurrentAction = Game.Action.MoveRight;
                        break;
                    case ConsoleKey.A:
                    case ConsoleKey.LeftArrow:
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
        if(State == ClientState.Named)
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
        } else
        {
            Console.WriteLine("\n\n\nIn lobby, waiting for round to start");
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
           //Console.WriteLine(GamePacket.GetAliveFromByteArray(data));
           //Console.WriteLine(PlayerPositions[0]);
        }    
    }

    public async void UpdateGameState(SessionPacket packet)
    {
        switch(packet.CharString[0])
        {
            case 't':
                //Console.WriteLine($"Updated fpt: {packet.Value}");
                ClientGame.UpdateFPTInfo((int)packet.Value);
                break;
            case 'm':
                //Console.WriteLine($"Updated fm: {packet.Value}");
                ClientGame.UpdateFMInfo((int)packet.Value);
                break;
            case 'b':
                //Console.Write("Updated blocks: ");
                //Console.WriteLine(packet.CharString);
                bool[] blocks = new bool[20];
                for(int i = 1; i < 21; ++i)
                {
                    if(packet.CharString[i] == 't')
                    {
                        blocks[i-1] = true;
                    }
                }
                ClientGame.NewBlocks(blocks);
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
        ClientGame.InitGame((int)packet.Value);
        ListenForGamePackets();
        const long ticksPerFrame = 333333;
        while(State == ClientState.InGame)
        {
            long startTime = DateTime.Now.Ticks;
            ClientGame.DoTick(CurrentAction);
            CurrentAction = Game.Action.Nothing;
            ClientGame.PrintGame(PlayerPositions);

            GamePacket clientUpdate = new GamePacket();
            clientUpdate.Alive = ClientGame.Alive ? 1 : 0;
            clientUpdate.Positions = [ClientGame.Alive ? (byte)ClientGame.PlayerPos : (byte)255];
            SendGamePacket(clientUpdate);

            long endTime = DateTime.Now.Ticks;
            long ticksToWait = Math.Max(ticksPerFrame-(endTime-startTime), 0);
            await Task.Delay((int)ticksToWait/10000);
        }
    }

    public async void EndGame(SessionPacket packet)
    {
        Console.Write($"Game winner: ");
        Console.WriteLine(packet.CharString);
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