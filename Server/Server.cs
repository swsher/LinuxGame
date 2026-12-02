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
            ClientList[clientID].Lobby = (int)packet.Value;
            SendValidLobby(clientID);
        }
        else
        {
            SendInvalidLobby(clientID);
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
            ClientList[i].Client = client;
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