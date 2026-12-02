public class Lobby
{
    public int MaxSize { get; set; } = -1;
    public int Members { get; set; } = 0;
    public bool InGame { get; set; } = false;

    public Lobby(int maxSize)
    {
        MaxSize = maxSize;
        Members = 0;
        InGame = false;
    }

    public static Lobby[] GetDefaultLobbies()
    {
        Lobby[] lobbies = new Lobby[4];
        lobbies[0] = new Lobby(4);
        lobbies[1] = new Lobby(4);
        lobbies[2] = new Lobby(8);
        lobbies[3] = new Lobby(16);
        return lobbies;
    }
}