using System.Net;
using System.Net.Sockets;

public sealed class Server : IDisposable
{
    public TcpListener Listener { get; set; } = new TcpListener(IPAddress.Any, 13001);
    public ClientView[] ClientList { get; set; } = new ClientView[64];
    public CancellationTokenSource CloseTokenSource { get; set; } = new CancellationTokenSource();
    public Lobby[] Lobbies { get; set; } = Lobby.GetDefaultLobbies();

    public async void SendSessionPacket(int clientID, SessionPacket packet)
    {
        NetworkStream netStream = ClientList[clientID].Client.GetStream();
        byte[] data = packet.SerializeToByteArray();
        await netStream.WriteAsync(data);
    }

    public async void SetClientName(int clientID, SessionPacket packet)
    {
        string name = new(packet.CharString); 
        foreach (ClientView client in ClientList)
        {
            if(client?.Name == name)
            {
                SessionPacket invalidPacket = new SessionPacket();
                invalidPacket.TypeOfSender = SessionPacket.SenderType.Server;
                invalidPacket.TypeOfPacket = SessionPacket.PacketType.InvalidName;
                SendSessionPacket(clientID, invalidPacket);
                RequestName(clientID);
                return;
            }
        }
        ClientList[clientID].Name = name;
        ClientList[clientID].Status = ClientView.ConnectionStatus.FullyConnected;
        SessionPacket validPacket = new SessionPacket();
        validPacket.TypeOfSender = SessionPacket.SenderType.Server;
        validPacket.TypeOfPacket = SessionPacket.PacketType.ValidName;
        SendSessionPacket(clientID, validPacket);
    }
    
    public async void SendValidLobby(int clientID)
    {
        SessionPacket packet = new SessionPacket();
        packet.TypeOfSender = SessionPacket.SenderType.Server;
        packet.TypeOfPacket = SessionPacket.PacketType.ValidLobby;
        SendSessionPacket(clientID, packet); 
    }

    public async void SendInvalidLobby(int clientID)
    {
        SessionPacket packet = new SessionPacket();
        packet.TypeOfSender = SessionPacket.SenderType.Server;
        packet.TypeOfPacket = SessionPacket.PacketType.InvalidLobby;
        SendSessionPacket(clientID, packet); 
    }

    public async void SetClientLobby(int clientID, SessionPacket packet)
    {
        if(packet.Value == -1)
        {
            --Lobbies[ClientList[clientID].Lobby].Members;
            ClientList[clientID].Lobby = -1;
            SendValidLobby(clientID);
            return;
        }
        Lobby lobbyToJoin = Lobbies[packet.Value]; // vulnerabilities everywhere heart
        if(lobbyToJoin.Members < lobbyToJoin.MaxSize && !lobbyToJoin.InGame)
        {
            ++lobbyToJoin.Members;
            int lobbyID = (int)packet.Value;
            ClientList[clientID].Lobby = lobbyID;
            SendValidLobby(clientID);
            if(lobbyToJoin.Members == lobbyToJoin.MaxSize)
            {
                ClientView[] lobbyView = new ClientView[Lobbies[lobbyID].MaxSize];
                int index = 0;
                foreach(ClientView? c in ClientList)
                {
                    if(c == null)
                    {
                        continue;
                    }
                    if(c.Lobby == lobbyID)
                    {
                        lobbyView[index] = c;
                        ++index;
                        c.InGame = true;
                    }
                }
                StartGame(lobbyView);
            }    
        }
        else
        {
            SendInvalidLobby(clientID);
        }
    }

    public async void StartGame(ClientView[] lobbyView)
    {
        SessionPacket countdownPacket = new SessionPacket();
        countdownPacket.TypeOfSender = SessionPacket.SenderType.Server;
        countdownPacket.TypeOfPacket = SessionPacket.PacketType.BeginCountdown;
        foreach(ClientView c in lobbyView)
        {
            SendSessionPacket(c.ID, countdownPacket);    
        }
        await Task.Delay(5200);

        SessionPacket startPacket = new SessionPacket();
        startPacket.TypeOfSender = SessionPacket.SenderType.Server;
        startPacket.TypeOfPacket = SessionPacket.PacketType.StartGame;
        startPacket.Value = 10;
        foreach(ClientView c in lobbyView)
        {
            SendSessionPacket(c.ID, startPacket);    
        }
        CancellationTokenSource endGameToken = new CancellationTokenSource();
        HandleGame(lobbyView, endGameToken.Token);

        int alivePlayers = lobbyView.Length;
        bool[] playerAlive = new bool[lobbyView.Length];
        for(int i = 0; i < lobbyView.Length; ++i)
        {
            playerAlive[i] = true;
        }
        byte[] playerPositions = new byte[lobbyView.Length];
        int winnerIndex = -1;

        while(alivePlayers > 0)
        {
            // read in packets
            foreach((int i, ClientView c) in lobbyView.Index())
            {
                byte[]? data = null;
                while(c.Udpclient.Available > 0)
                {
                    data = (await c.Udpclient.ReceiveAsync()).Buffer;
                }
                if(data != null)
                {
                    playerPositions[i] = (byte)GamePacket.GetPositionsFromByteArray(data)[0];
                    if(GamePacket.GetAliveFromByteArray(data) == 1)
                    {
                        playerAlive[i] = true;
                    } else
                    {
                        playerAlive[i] = false;
                    }
                }
            }

            alivePlayers = 0;
            for(int i = 0; i < lobbyView.Length; ++i)
            {
                if(playerAlive[i])
                {
                    ++alivePlayers;
                }
            }

            if(winnerIndex == -1 && alivePlayers == 1)
            {
                for(int i = 0; i < lobbyView.Length; ++i)
                {
                    if(playerAlive[i])
                    {
                        winnerIndex = i;
                    }
                }
            }

            GamePacket infoPacket = new GamePacket();
            infoPacket.Alive = alivePlayers;
            infoPacket.Positions = playerPositions;
            foreach((int i, ClientView c) in lobbyView.Index())
            {
                byte old = infoPacket.Positions[i];
                infoPacket.Positions[i] = 255;
                byte[] info = infoPacket.SerializeToByteArray();
                infoPacket.Positions[i] = old;
                await c.Udpclient.SendAsync(info, info.Length);
            }

            await Task.Delay(33); // wait a frame
        }
        endGameToken.Cancel();
        EndGame(lobbyView, winnerIndex);
    }

    public async void HandleGame(ClientView[] lobbyView, CancellationToken token)
    {
        const double msPerFrame = 33.3333; // matching precision of client

        int fallPerTick = 4;
        int fallMultiplier = 1;
        int numBlocks = 0;
        int fallsToBlockAdd = 0;
        bool[] blocks = new bool[20];

        SessionPacket fptPacket = new SessionPacket();
        SessionPacket fmPacket = new SessionPacket();
        SessionPacket blockPacket = new SessionPacket();

        fptPacket.TypeOfSender = SessionPacket.SenderType.Server;
        fmPacket.TypeOfSender = SessionPacket.SenderType.Server;
        blockPacket.TypeOfSender = SessionPacket.SenderType.Server;

        fptPacket.TypeOfPacket = SessionPacket.PacketType.SendGameState;
        fmPacket.TypeOfPacket = SessionPacket.PacketType.SendGameState;
        blockPacket.TypeOfPacket = SessionPacket.PacketType.SendGameState;

        fptPacket.CharString[0] = 't';
        fmPacket.CharString[0] = 'm';
        blockPacket.CharString[0] = 'b';

        while(!token.IsCancellationRequested)
        {
            if(fallsToBlockAdd == 0)
            {
                if(fallPerTick > 1)
                {
                    --fallPerTick;
                } else if (fallMultiplier < 3)
                {
                    ++fallMultiplier;
                }

                if(numBlocks < 19)
                {
                    ++numBlocks;
                }
                fallsToBlockAdd = 2;
            }
            else
            {
                --fallsToBlockAdd;
            }

            blocks = new bool[20];
            for(int i = 20; i > 20-numBlocks; --i)
            {
                int position = Random.Shared.Next(i);
                int index = 0;
                do
                {
                    if(!blocks[index])
                    {
                        --position;
                    }
                    ++index;
                }
                while(position > 0);
                blocks[index] = true;
            }

            fptPacket.Value = fallPerTick;
            fmPacket.Value = fallMultiplier;
            for(int i = 1; i < 21; ++i)
            {
                if(blocks[i-1])
                {
                    blockPacket.CharString[i] = 't';
                } else
                {
                    blockPacket.CharString[i] = 'f';
                }
            }
            foreach(ClientView c in lobbyView)
            {
                SendSessionPacket(c.ID, fptPacket);
                SendSessionPacket(c.ID, fmPacket);
                SendSessionPacket(c.ID, blockPacket);
            }

            int framesToWait = (101/fallMultiplier)*fallPerTick;
            int msToDelay = (int)(framesToWait*msPerFrame);
            try
            {
                await Task.Delay(msToDelay, token);
            } catch (TaskCanceledException) {}
            try
            {
                await Task.Delay(500, token); // extra buffer to prevent laggy clients from having blocks spawn in before theirs hit the ground
            } catch (TaskCanceledException) {}
        }
    }

    public async void EndGame(ClientView[] lobbyView, int winnerIndex)
    {
        await Task.Delay(1000);
        SessionPacket endPacket = new SessionPacket();
        endPacket.TypeOfSender = SessionPacket.SenderType.Server;
        endPacket.TypeOfPacket = SessionPacket.PacketType.EndGame;

        if(winnerIndex != -1)
        {
            foreach((int i, char c) in lobbyView[winnerIndex].Name.Index())
            {
                endPacket.CharString[i] = c;
            }
        }
        else
        {
            foreach((int i, char c) in "None".Index())
            {
                endPacket.CharString[i] = c;
            }
        }

        foreach(ClientView c in lobbyView)
        {
            SendSessionPacket(c.ID, endPacket);
            c.InGame = false;
            Lobbies[c.Lobby].Members = 0;
            c.Lobby = -1;
        }
    }

    public async void ListenForSessionPackets(int clientID)
    {
        NetworkStream netStream = ClientList[clientID].Client.GetStream();
        byte[] data = new byte[SessionPacket.PacketSizeBytes];
        while(!CloseTokenSource.IsCancellationRequested)
        {
            await netStream.ReadExactlyAsync(data, 0, SessionPacket.PacketSizeBytes, CloseTokenSource.Token);
            SessionPacket packet = SessionPacket.DeserializeFromByteArray(data);
            switch(packet.TypeOfPacket)
            {
                case SessionPacket.PacketType.RequestName:
                    SetClientName(clientID, packet);
                    break;
                case SessionPacket.PacketType.RequestLobby:
                    SetClientLobby(clientID, packet);
                    break;
            }
        }
    }

    public async void StartReceivingClients()
    {
        Listener.Start();
        for(int i = 0; i < 64; ++i)
        {   
            TcpClient client = await Listener.AcceptTcpClientAsync(CloseTokenSource.Token);
            ClientList[i] = new ClientView();
            ClientList[i].ID = i;
            ClientList[i].Client = client;
            ClientList[i].Udpclient = new UdpClient(13003+i); // server listens for udp on 13003 and sends to 13002 on client machines
            IPEndPoint? endPoint = (IPEndPoint?)client.Client.RemoteEndPoint;
            if(endPoint != null) {
                ClientList[i].Udpclient.Connect(endPoint.Address, 13002);
                GamePacket portPacket = new GamePacket();
                portPacket.Alive = 13003+i;
                Console.WriteLine("hi");
                await ClientList[i].Udpclient.SendAsync(portPacket.SerializeToByteArray(), portPacket.SerializeToByteArray().Length);
            }
            RequestName(i);
            ListenForSessionPackets(i);
        }
    }

    public async void RequestName(int clientID)
    {
        SessionPacket packet = new SessionPacket();
        packet.TypeOfPacket = SessionPacket.PacketType.RequestName;
        packet.TypeOfSender = SessionPacket.SenderType.Server;
        SendSessionPacket(clientID, packet);
    }

    public async void BroadcastLobbyInfo()
    {
        while(!CloseTokenSource.IsCancellationRequested)
        {
            SessionPacket packet = new SessionPacket();
            packet.TypeOfPacket = SessionPacket.PacketType.SendLobbyInfo;
            packet.TypeOfSender = SessionPacket.SenderType.Server;
            string lobbyString = string.Empty;
            foreach(Lobby lobby in Lobbies)
            {
                lobbyString += Convert.ToString(lobby.Members);
                lobbyString += "/";
                lobbyString += Convert.ToString(lobby.MaxSize);
                lobbyString += ",";
            }
            for(int i = 0; i < Math.Min(40, lobbyString.Length); ++i)
            {
                packet.CharString[i] = lobbyString[i];
            }
            for(int i = 0; i < 64; ++i)
            {
                if(ClientList[i] != null && ClientList[i].Status == ClientView.ConnectionStatus.FullyConnected && !ClientList[i].InGame)
                {
                    SendSessionPacket(i, packet);
                }
            }
        await Task.Delay(10000, CloseTokenSource.Token);
        }
    }

    public async void PrintServerInfo()
    {
        while(!CloseTokenSource.IsCancellationRequested)
        {
            Console.WriteLine("\n\n\n\n\n\nClients");
            for(int i = 0; i < 64; ++i)
            {
                if(ClientList[i] != null)
                {
                    Console.WriteLine(ClientList[i]);
                }
            }
            Console.WriteLine("\nLobbies");
            foreach ((int i, Lobby lobby) in Lobbies.Index())
            {
                Console.WriteLine($"Lobby {i+1}: Players {lobby.Members}/{lobby.MaxSize}");
            }
            await Task.Delay(5000, CloseTokenSource.Token);
        }
    }

    public async void PrintClientList()
    {
        for(int i = 0; i < 64; ++i)
        {
            if(ClientList[i] != null)
            {
                Console.WriteLine($"Client {i} : {ClientList[i]}");
            }
            else
            {
                Console.WriteLine($"Client {i} : null");
            }
        }
    }

    public async void Terminate()
    {
        CloseTokenSource.Cancel();
    }

    public void Dispose()
    {   
        SessionPacket packet = new SessionPacket();
        packet.TypeOfSender = SessionPacket.SenderType.Server;
        packet.TypeOfPacket = SessionPacket.PacketType.CloseConnection;
        Terminate();
        foreach( (int i, ClientView client) in ClientList.Index())
        {   
            
            if(client != null)
            {   
                SendSessionPacket(i, packet); // this is probably fucked and the client is disposed before the packet is sent
                Thread.Sleep(5); // oh lord forgive me for my sins
                client.Dispose();
            }
        }
        Listener.Dispose();
    }
}