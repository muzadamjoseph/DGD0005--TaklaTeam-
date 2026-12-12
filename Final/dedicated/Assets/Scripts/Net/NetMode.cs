// The only line that is different between the two versions of the game.
//   dedicated/ : Listen = false  -> a separate server program, players join it with IP + port
//   listen/    : Listen = true   -> one player presses Start Host and is the server AND a player
// Everything else (rules, scene, cats, fish) is the same file in both folders.
public static class NetMode
{
    public const bool Listen = false;

    public const ushort DefaultPort = 7770;
    public const int MaxCats = 3;   // one cat for each of us
}
