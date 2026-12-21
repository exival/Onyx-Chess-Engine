namespace ChessEngine;

internal class Engine
{
    public static Random rnd = new Random();

    public static Game.Move ChooseComputerMove(Game.Board board)
    {
        List<List<Game.Move>> splitedMoves = board.GenerateLegalMoves(board);

        List<Game.Move> moves = new();
        foreach(Game.Move move in splitedMoves[0])
        {
            moves.Add(move);
        }
        foreach (Game.Move move in splitedMoves[1])
        {
            moves.Add(move);
        }

        if (moves.Count() == 0)
        {
            return default;
        }
        
        return moves[rnd.Next(0, moves.Count())];
    }
}
