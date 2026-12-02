using System.Net.Sockets;
using System.Text;

public class SessionPacket
{
    public const int PacketSizeBytes = 64;
    public enum PacketType
    {
        UnsetPacketType,
        RequestName,
        InvalidName,
        ValidName,
        SendLobbyInfo,
        RequestLobby,
        ValidLobby,
        InvalidLobby,
        BeginCountdown,
        StartGame,
        EndGame,
        SendGameState,
        CloseConnection

    }

    public enum SenderType
    {
        UnsetSenderType,
        Client,
        Server
    }

    public long SenderId { get; set; } = -1;
    public PacketType TypeOfPacket { get; set; } = PacketType.UnsetPacketType;
    public SenderType TypeOfSender { get; set; } = SenderType.UnsetSenderType;
    public long Value { get; set; } = -1;
    public char[] CharString = new char[40];

    public byte[] SerializeToByteArray()
    {
        byte[] idSegment = BitConverter.GetBytes(SenderId);
        byte[] pTypeSegment = BitConverter.GetBytes((Int32)TypeOfPacket);
        byte[] sTypeSegment = BitConverter.GetBytes((Int32)TypeOfSender);
        byte[] valueSegment = BitConverter.GetBytes(Value);
        byte[] stringSegment = Encoding.UTF8.GetBytes(CharString);

        byte[] serializedPacket = [..idSegment, ..pTypeSegment, ..sTypeSegment, ..valueSegment, ..stringSegment];

        return serializedPacket;
    }

    // add protection against malformed packets later
    public static SessionPacket DeserializeFromByteArray(byte[] serializedPacket)
    {
        byte[] idSegment = serializedPacket[0..8];
        byte[] pTypeSegment = serializedPacket[8..12];
        byte[] sTypeSegment = serializedPacket[12..16];
        byte[] valueSegment = serializedPacket[16..24];
        byte[] stringSegment = serializedPacket[24..64];
        

        SessionPacket packet = new SessionPacket();
        packet.SenderId = BitConverter.ToInt64(idSegment);
        packet.TypeOfPacket = (PacketType)BitConverter.ToInt32(pTypeSegment);
        packet.TypeOfSender = (SenderType)BitConverter.ToInt32(sTypeSegment);
        packet.Value = BitConverter.ToInt64(valueSegment);
        packet.CharString = Encoding.UTF8.GetChars(stringSegment);

        return packet;
    }

    public static void SendPacket(SessionPacket packet, string ipAddr, int port)
    {
        using TcpClient client = new TcpClient(ipAddr, port);
        NetworkStream stream = client.GetStream();
        byte[] serializedPacket = packet.SerializeToByteArray();
        stream.Write(serializedPacket, 0, serializedPacket.Length);
    }
}