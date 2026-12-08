// literally just listing player positions on the 20 point grid

public class GamePacket
{
    public int Alive { get; set; } = -1;
    public byte[] Positions { get; set; } = [];
    
    public byte[] SerializeToByteArray()
    {
        byte[] aliveSegment = BitConverter.GetBytes(Alive);
        return [..aliveSegment, ..Positions];
    }
    
    public static int[] GetPositionsFromByteArray(byte[] packet)
    {
        int[] positions = new int[packet.Length-4];
        for(int i = 0; i < packet.Length-4; ++i)
        {
            positions[i] = packet[i+4];
        }
        return positions;
    }

    public static int GetAliveFromByteArray(byte[] packet)
    {
        return BitConverter.ToInt32(packet[0..4]);
    }
}