public class Game
{
    public enum Action
    {
        Nothing,
        MoveLeft,
        MoveRight
    }

    public int TotalPlayers { get; set; } = -1;
    public int AlivePlayers { get; set; } = -1;
    public int FallPerTick { get; set; } = -1;
    public int TicksSinceFall { get; set; } = -1;
    public int FallMultiplier { get; set; } = 1;
    public int PlayerPos { get; set; } = -1;
    public bool[] Blocks { get; set; } = new bool[20];
    public int BlocksHeight { get; set; } = -1;
    public bool Alive { get; set; } = false;
    public void InitGame(int totalPlayers, int fallPerTick)
    {
        TotalPlayers = totalPlayers;
        AlivePlayers = totalPlayers;
        FallPerTick = fallPerTick;
        FallMultiplier = 1;
        TicksSinceFall = 0;
        PlayerPos = 10;
        Blocks = new bool[20];
        BlocksHeight = 100; // player 5x1
        Alive = true;
    }

    public bool DoTick(Action action)
    {

        if(action == Action.MoveLeft && PlayerPos > 0)
        {
            --PlayerPos;
        } else if(action == Action.MoveRight && PlayerPos < 19)
        {
            ++PlayerPos;
        }

        ++TicksSinceFall;
        if(TicksSinceFall >= FallPerTick)
        {
            BlocksHeight -= FallMultiplier;
        }
        if(BlocksHeight < 0)
        {
            Blocks = new bool[20];
            BlocksHeight = 100;
        }
        else if(Alive && BlocksHeight < 4 && Blocks[PlayerPos])
        {
            Alive = false;
            return false;
        }
        return true;
    }
    
    public void NewBlocks(bool[] blocks)
    {
        Blocks = blocks;
        BlocksHeight = 100;
    }
    
    public void UpdateAliveInfo(int alivePlayers)
    {
        AlivePlayers = alivePlayers;
    }

    public void UpdateFPTInfo(int fallPerTick)
    {
        FallPerTick = fallPerTick;
    }

    public void UpdateFMInfo(int fallMultiplier)
    {
        FallMultiplier = fallMultiplier;
    }
    
    //
    public void PrintGame(int[] playerPositions)
    {
        List<char[]> lines = new List<char[]>();
        if(Alive)
        {
            lines.Add($"Currently alive, remaining players {AlivePlayers}/{TotalPlayers}.".ToCharArray());
        }
        else
        {
            lines.Add($"Currently dead, remaining players {AlivePlayers}/{TotalPlayers}.".ToCharArray());
        }
        for(int i = 0; i < 100; ++i)
        {
            lines.Add((new string(' ', 60)).ToCharArray());
        }
        for(int i = 0; i < 20; ++i)
        {
            if(Blocks[i])
            {
                lines[BlocksHeight+1][i*3] = 'x';
                lines[BlocksHeight+1][i*3+1] = 'x';
                lines[BlocksHeight+1][i*3+2] = 'x';
            }
        }
        foreach(int pos in playerPositions)
        {
            if(pos == 255)
            {
                continue;
            }
            for(int i = 0; i < 5; ++i)
            {
                lines[i][pos*3] = '-';
                lines[i][pos*3+1] = '-';
                lines[i][pos*3+2] = '-';
            }
        }
        if(Alive)
        {
            for(int i = 0; i < 5; ++i)
            {
                lines[i][PlayerPos*3] = 'o';
                lines[i][PlayerPos*3+1] = 'o';
                lines[i][PlayerPos*3+2] = 'o';
            }
        }
        foreach(char[] line in lines)
        {
            Console.WriteLine(line);
        }
    }
}