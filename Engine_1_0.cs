using System.Diagnostics;
using System.Numerics;
using static ChessEngine.Game;

namespace ChessEngine;

internal class Engine_1_0
{

    readonly record struct ScoredMove(Move move, int score);
    public readonly record struct DetailedMove(Move move, int checkedPosition, long timeTaken, float eval, int transpositions, int depthReached, int selectiveDepth);
    const int PAWNVALUE = 100;
    const int KNIGHTVALUE = 300;
    const int BISHOPVALUE = 300;
    const int ROOKVALUE = 500;
    const int QUEENVALUE = 900;
    const int KINGVALUE = 20000;
    private const int MATE_SCORE = 100000;
    private const int MATE_THRESHOLD = MATE_SCORE - 1000;
    private const int INFINITY = 1000000;
    public static int checkBoard = 0;
    public static int transpositionCount = 0;
    public static int depthReached = 0;
    public static int selectiveDepth = 0;
    private static readonly TranspositionTable_1_0 table = new();
    private static readonly Stopwatch clock = new();
    private static long timeLimit;

    private static readonly int[] PawnSquareTable = { 0,  0,  0,  0,  0,  0,  0,  0,
                                                     50, 50, 50, 50, 50, 50, 50, 50,
                                                     10, 10, 20, 30, 30, 20, 10, 10,
                                                      5,  5, 10, 25, 25, 10,  5,  5,
                                                      0,  0,  0, 20, 20,  0,  0,  0,
                                                      5, -5,-10,  0,  0,-10, -5,  5,
                                                      5, 10, 10,-20,-20, 10, 10,  5,
                                                      0,  0,  0,  0,  0,  0,  0,  0};
    private static readonly int[] KnightSquareTable = { -50,-40,-30,-30,-30,-30,-40,-50,
                                                        -40,-20,  0,  0,  0,  0,-20,-40,
                                                        -30,  0, 10, 15, 15, 10,  0,-30,
                                                        -30,  5, 15, 20, 20, 15,  5,-30,
                                                        -30,  0, 15, 20, 20, 15,  0,-30,
                                                        -30,  5, 10, 15, 15, 10,  5,-30,
                                                        -40,-20,  0,  5,  5,  0,-20,-40,
                                                        -50,-40,-30,-30,-30,-30,-40,-50};
    private static readonly int[] BishopSquareTable = { -20,-10,-10,-10,-10,-10,-10,-20,
                                                        -10,  0,  0,  0,  0,  0,  0,-10,
                                                        -10,  0,  5, 10, 10,  5,  0,-10,
                                                        -10,  5,  5, 10, 10,  5,  5,-10,
                                                        -10,  0, 10, 10, 10, 10,  0,-10,
                                                        -10, 10, 10, 10, 10, 10, 10,-10,
                                                        -10,  5,  0,  0,  0,  0,  5,-10,
                                                        -20,-10,-10,-10,-10,-10,-10,-20};
    private static readonly int[] RookSquareTable = {     0,  0,  0,  0,  0,  0,  0,  0,
                                                          5, 10, 10, 10, 10, 10, 10,  5,
                                                         -5,  0,  0,  0,  0,  0,  0, -5,
                                                         -5,  0,  0,  0,  0,  0,  0, -5,
                                                         -5,  0,  0,  0,  0,  0,  0, -5,
                                                         -5,  0,  0,  0,  0,  0,  0, -5,
                                                         -5,  0,  0,  0,  0,  0,  0, -5,
                                                          0,  0,  0,  5,  5,  0,  0,  0};
    private static readonly int[] QueenSquareTable = {  -20,-10,-10, -5, -5,-10,-10,-20,
                                                        -10,  0,  0,  0,  0,  0,  0,-10,
                                                        -10,  0,  5,  5,  5,  5,  0,-10,
                                                         -5,  0,  5,  5,  5,  5,  0, -5,
                                                          0,  0,  5,  5,  5,  5,  0, -5,
                                                        -10,  5,  5,  5,  5,  5,  0,-10,
                                                        -10,  0,  5,  0,  0,  0,  0,-10,
                                                        -20,-10,-10, -5, -5,-10,-10,-20};
    private static readonly int[] KingSquareTableEG = { -30,-40,-40,-50,-50,-40,-40,-30,
                                                        -30,-40,-40,-50,-50,-40,-40,-30,
                                                        -30,-40,-40,-50,-50,-40,-40,-30,
                                                        -30,-40,-40,-50,-50,-40,-40,-30,
                                                        -20,-30,-30,-40,-40,-30,-30,-20,
                                                        -10,-20,-20,-20,-20,-20,-20,-10,
                                                         20, 20,  0,  0,  0,  0, 20, 20,
                                                         20, 30, 10,  0,  0, 10, 30, 20};
    private static readonly int[] KingSquareTableLG = { -50,-40,-30,-20,-20,-30,-40,-50,
                                                        -30,-20,-10,  0,  0,-10,-20,-30,
                                                        -30,-10, 20, 30, 30, 20,-10,-30,
                                                        -30,-10, 30, 40, 40, 30,-10,-30,
                                                        -30,-10, 30, 40, 40, 30,-10,-30,
                                                        -30,-10, 20, 30, 30, 20,-10,-30,
                                                        -30,-30,  0,  0,  0,  0,-30,-30,
                                                        -50,-30,-30,-30,-30,-30,-30,-50};

    public static float InterpolateTableSquare(int squareA, int squareB, float endgameWeight)
    {
        return (squareA * (1f - endgameWeight)) + (squareB * endgameWeight);
    }

    static void CheckTime()
    {
        if (clock.ElapsedMilliseconds >= timeLimit)
            throw new TimeoutException();
    }

    static bool IsRepetition(Board board)
    {
        ulong current = Zobrist_1_0.Key(board);
        int count = 0;

        foreach (ulong key in board.hashHistory)
        {
            if (key == current) count++;
        }
        return count >= 2;
    }

    // Mate scores are stored relative to the position, not to the root
    static float ScoreToTable(float score, int ply)
    {
        if (score > MATE_THRESHOLD) return score + ply;
        if (score < -MATE_THRESHOLD) return score - ply;
        return score;
    }

    static float ScoreFromTable(float score, int ply)
    {
        if (score > MATE_THRESHOLD) return score - ply;
        if (score < -MATE_THRESHOLD) return score + ply;
        return score;
    }

    public static float Evaluate(Board board)
    {
        //Calculate how close the position is to an endgame
        float endgameWeight = CalculateEndgameWeight(board);

        float whiteEval = CountMaterial(1, board, endgameWeight);
        float blackEval = CountMaterial(0, board, endgameWeight);

        float evaluation = whiteEval - blackEval;

        int whiteKingSquare = BitOperations.TrailingZeroCount(board.WK);
        int blackKingSquare = BitOperations.TrailingZeroCount(board.BK);

        if (evaluation >= 200)
        {
            evaluation += ForceKingToCornerEndgameEval(whiteKingSquare, blackKingSquare, endgameWeight);
        }
        else if (evaluation <= -200)
        {
            evaluation -= ForceKingToCornerEndgameEval(blackKingSquare, whiteKingSquare, endgameWeight);
        }

        int perspective = board.whiteTurn ? 1 : -1;

        checkBoard++;
        return evaluation * perspective;
    }

    static float Search(int depth, float alpha, float beta, Board board, int ply = 0)
    {
        CheckTime();
        // Must come before the table lookup: the key knows nothing about history
        if (IsRepetition(board))
        {
            return 0;
        }

        // Leaf evaluation
        if (depth <= 0)
        {
            return SearchAllCapturesAndCheck(alpha, beta, board, ply);
        }

        ulong key = Zobrist_1_0.Key(board);
        Move tableMove = default;

        if (table.TryGet(key, out TTEntry_1_0 entry))
        {
            transpositionCount++;
            tableMove = entry.BestMove;

            if (entry.Depth >= depth)
            {
                float score = ScoreFromTable(entry.Score, ply);

                if (entry.Bound == Bound_1_0.Exact) return score;
                if (entry.Bound == Bound_1_0.Lower && score >= beta) return beta;
                if (entry.Bound == Bound_1_0.Upper && score <= alpha) return alpha;
            }
        }

        List<List<Move>> splitMoves =
            board.GenerateLegalMoves(board);

        List<Move> moves = new();
        moves.AddRange(splitMoves[0]);
        moves.AddRange(splitMoves[1]);

        // Checkmate or stalemate
        if (moves.Count == 0)
        {
            int kingSquare = board.whiteTurn
                ? BitOperations.TrailingZeroCount(board.WK)
                : BitOperations.TrailingZeroCount(board.BK);

            bool inCheck = board.IsSquareAttacked(
                kingSquare,
                !board.whiteTurn
            );

            return inCheck ? -MATE_SCORE + ply : 0;
        }

        List<Move> orderedMoves = OrderMoves(moves, board, tableMove);

        Bound_1_0 bound = Bound_1_0.Upper;
        Move bestMove = default;

        foreach (Move move in orderedMoves)
        {
            UndoMoveInfo oldBoard =
                new UndoMoveInfo(board);

            board.MakeMove(move);
            board.hashHistory.Add(Zobrist_1_0.Key(board));

            float evaluation;

            try
            {
                evaluation = -Search(depth - 1, -beta, -alpha, board, ply + 1);
            }
            finally
            {
                board.UnmakeMove(oldBoard);
            }

            if (evaluation >= beta)
            {
                table.Store(key, depth, ScoreToTable(beta, ply), Bound_1_0.Lower, move);
                return beta;
            }

            if (evaluation > alpha)
            {
                alpha = evaluation;
                bound = Bound_1_0.Exact;
                bestMove = move;
            }
        }

        table.Store(key, depth, ScoreToTable(alpha, ply), bound, bestMove);
        return alpha;
    }

    public static float SearchAllCapturesAndCheck(float alpha, float beta, Board board, int ply, int checksRemaining = 2)
    {
        CheckTime();
        selectiveDepth = Math.Max(selectiveDepth, ply);
        //Generate legal move
        List<List<Move>> splitedMoves = board.GenerateLegalMoves(board);

        List<Move> moves = new();
        moves.AddRange(splitedMoves[0]);
        moves.AddRange(splitedMoves[1]);

        //Is the current player in check
        int kingSquare = board.whiteTurn
                ? BitOperations.TrailingZeroCount(board.WK)
                : BitOperations.TrailingZeroCount(board.BK);

        bool inCheck = board.IsSquareAttacked(kingSquare, !board.whiteTurn);

        //Checkmate or stalemate
        if (moves.Count == 0)
        {
            return inCheck ? -MATE_SCORE + ply : 0;
        }

        //Check for repetition draw
        if (IsRepetition(board))
        {
            return 0;
        }

        // Stand-pat evaluation is illegal when in check
        if (!inCheck)
        {
            float standPat = Evaluate(board);

            if (standPat >= beta)
            {
                return beta;
            }

            alpha = Math.Max(alpha, standPat);
        }

        foreach (Move move in OrderMoves(moves, board))
        {
            int capturedPiece = board.GetPiece(move.To);
            bool isCapture = capturedPiece != 0 || move.Flag == MoveFlag.EnPassant;
            bool isPromotion = (int)move.Flag >= 4;

            // Don't consider quiet moves unless we're looking
            // for checking moves
            if (!inCheck && !isCapture && !isPromotion && checksRemaining <= 0)
            {
                continue;
            }

            UndoMoveInfo oldBoard = new UndoMoveInfo(board);
            float evaluation;

            try
            {
                board.MakeMove(move);

                // Check whether the move gives check.
                int enemyKingSquare = board.whiteTurn
                    ? BitOperations.TrailingZeroCount(board.WK)
                    : BitOperations.TrailingZeroCount(board.BK);

                bool givesCheck = board.IsSquareAttacked(enemyKingSquare, !board.whiteTurn);

                bool shouldSearch = inCheck || isCapture || isPromotion || givesCheck;

                if (!shouldSearch)
                    continue;

                int nextChecksRemaining = checksRemaining;

                // Limit additional quiet checking moves.
                if (givesCheck && !isCapture && !isPromotion && nextChecksRemaining > 0)
                {
                    nextChecksRemaining--;
                }

                board.hashHistory.Add(Zobrist_1_0.Key(board));
                evaluation = -SearchAllCapturesAndCheck(-beta, -alpha, board, ply + 1, nextChecksRemaining);
            }
            finally
            {
                board.UnmakeMove(oldBoard);
            }

            if (evaluation >= beta)
                return beta;

            alpha = Math.Max(alpha, evaluation);
        }

        return alpha;
    }

    public static float CountMaterial(int colorIndex, Board board, float endgameWeight)
    {
        float material = 0;

        ulong WPCopy = board.WP;
        ulong WNCopy = board.WN;
        ulong WBCopy = board.WB;
        ulong WRCopy = board.WR;
        ulong WQCopy = board.WQ;
        ulong WKCopy = board.WK;

        ulong BPCopy = board.BP;
        ulong BNCopy = board.BN;
        ulong BBCopy = board.BB;
        ulong BRCopy = board.BR;
        ulong BQCopy = board.BQ;
        ulong BKCopy = board.BK;

        if (colorIndex == 1) //1 Is White
        {

            while (WPCopy != 0)
            {
                int square = BitOperations.TrailingZeroCount(WPCopy);
                WPCopy &= WPCopy - 1;
                material += PAWNVALUE + PawnSquareTable[square ^ 56];
            }
            while (WNCopy != 0)
            {
                int square = BitOperations.TrailingZeroCount(WNCopy);
                WNCopy &= WNCopy - 1;
                material += KNIGHTVALUE + KnightSquareTable[square ^ 56];
            }
            while (WBCopy != 0)
            {
                int square = BitOperations.TrailingZeroCount(WBCopy);
                WBCopy &= WBCopy - 1;
                material += BISHOPVALUE + BishopSquareTable[square ^ 56];
            }
            while (WRCopy != 0)
            {
                int square = BitOperations.TrailingZeroCount(WRCopy);
                WRCopy &= WRCopy - 1;
                material += ROOKVALUE + RookSquareTable[square ^ 56];
            }
            while (WQCopy != 0)
            {
                int square = BitOperations.TrailingZeroCount(WQCopy);
                WQCopy &= WQCopy - 1;
                material += QUEENVALUE + QueenSquareTable[square ^ 56];
            }

            int kingSquare = BitOperations.TrailingZeroCount(WKCopy);
            material += KINGVALUE + InterpolateTableSquare(KingSquareTableEG[kingSquare ^ 56], KingSquareTableLG[kingSquare ^ 56], endgameWeight);
        }
        else //0 is black
        {
            while (BPCopy != 0)
            {
                int square = BitOperations.TrailingZeroCount(BPCopy);
                BPCopy &= BPCopy - 1;
                material += PAWNVALUE + PawnSquareTable[square];
            }
            while (BNCopy != 0)
            {
                int square = BitOperations.TrailingZeroCount(BNCopy);
                BNCopy &= BNCopy - 1;
                material += KNIGHTVALUE + KnightSquareTable[square];
            }
            while (BBCopy != 0)
            {
                int square = BitOperations.TrailingZeroCount(BBCopy);
                BBCopy &= BBCopy - 1;
                material += BISHOPVALUE + BishopSquareTable[square];
            }
            while (BRCopy != 0)
            {
                int square = BitOperations.TrailingZeroCount(BRCopy);
                BRCopy &= BRCopy - 1;
                material += ROOKVALUE + RookSquareTable[square];
            }
            while (BQCopy != 0)
            {
                int square = BitOperations.TrailingZeroCount(BQCopy);
                BQCopy &= BQCopy - 1;
                material += QUEENVALUE + QueenSquareTable[square];
            }

            int kingSquare = BitOperations.TrailingZeroCount(BKCopy);
            material += KINGVALUE + InterpolateTableSquare(KingSquareTableEG[kingSquare], KingSquareTableLG[kingSquare], endgameWeight);
        }

        return material;
    }

    public static List<Move> OrderMoves(List<Move> moves, Board board, Move tableMove = default)
    {
        List<ScoredMove> scoredMove = new();

        foreach (Move move in moves)
        {
            int moveScoreGuess = 0;
            int movedPieceType = board.GetPiece(move.From);
            int capturedPieceType = board.GetPiece(move.To);

            if (capturedPieceType != 0)
            {
                moveScoreGuess = 10 * GetPieceValue(capturedPieceType) - GetPieceValue(movedPieceType);
            }

            int flagValue = (int)move.Flag;
            if (flagValue >= 4 && flagValue <= 11)
            {
                moveScoreGuess += GetPieceValue(movedPieceType, move.Flag);
            }

            if (board.IsSquareAttacked(move.To, !board.whiteTurn))
            {
                moveScoreGuess -= GetPieceValue(movedPieceType);
            }

            if (move.From == tableMove.From && move.To == tableMove.To && move.Flag == tableMove.Flag)
            {
                moveScoreGuess = INFINITY;
            }

            scoredMove.Add(new ScoredMove(move, moveScoreGuess));
        }

        scoredMove.Sort((a, b) => b.score.CompareTo(a.score));

        return scoredMove.Select(x => x.move).ToList();
    }

    public static int GetPieceValue(int piece, MoveFlag flag = MoveFlag.Normal)
    {
        switch (piece)
        {
            case -1:
            case 1:
                switch (flag)
                {
                    case MoveFlag.Normal:
                        return 100;

                    case MoveFlag.PromotionCaptureKnight:
                    case MoveFlag.PromotionKnight:
                    case MoveFlag.PromotionCaptureBishop:
                    case MoveFlag.PromotionBishop:
                        return 300;

                    case MoveFlag.PromotionCaptureRook:
                    case MoveFlag.PromotionRook:
                        return 500;

                    case MoveFlag.PromotionCaptureQueen:
                    case MoveFlag.PromotionQueen:
                        return 900;

                    default:
                        return 0;
                }

            case -2:
            case 2:
            case -3:
            case 3:
                return 300;

            case -4:
            case 4:
                return 500;

            case -5:
            case 5:
                return 900;

            default:
                return 0;
        }
    }

    public static float CalculateEndgameWeight(Board board)
    {
        int remainingMaterial = BitOperations.PopCount(board.WN | board.BN) * KNIGHTVALUE +
                                BitOperations.PopCount(board.WB | board.BB) * BISHOPVALUE +
                                BitOperations.PopCount(board.WR | board.BR) * ROOKVALUE +
                                BitOperations.PopCount(board.WQ | board.BQ) * QUEENVALUE;

        const int openingMaterial = 6200;
        const int endgameMaterial = 1300;

        float weight = 1f - ((float)remainingMaterial - endgameMaterial) / ((float)openingMaterial - endgameMaterial);

        return Math.Clamp(weight, 0f, 1f);
    }

    public static int ForceKingToCornerEndgameEval(int friendlyKingSquare, int opponentKingSquare, float endgameWeight)
    {
        int evaluation = 0;

        int opponentKingRank = opponentKingSquare % 8;
        int opponentKingFile = opponentKingSquare / 8;

        int opponentKingDstToCentreFile = Math.Max(3 - opponentKingFile, opponentKingFile - 4);
        int opponentKingDstToCentreRank = Math.Max(3 - opponentKingRank, opponentKingRank - 4);
        int oppenentKingDstToCentre = opponentKingDstToCentreFile + opponentKingDstToCentreRank;
        evaluation += oppenentKingDstToCentre;

        int friendlyKingRank = friendlyKingSquare % 8;
        int friendlyKingFile = friendlyKingSquare / 8;

        int dstBetweenKingFile = Math.Abs(friendlyKingFile - opponentKingFile);
        int dstBetweenKingRank = Math.Abs(friendlyKingRank - opponentKingRank);
        int dstBetweenKings = dstBetweenKingFile + dstBetweenKingRank;
        evaluation += 14 - dstBetweenKings;

        return (int)(evaluation * 10 * endgameWeight);
    }

    public static DetailedMove ChooseComputerMove(Board board, int milliseconds)
    {
        selectiveDepth = 0;
        depthReached = 0;
        transpositionCount = 0;
        checkBoard = 0;
        timeLimit = milliseconds;
        clock.Restart();

        List<List<Move>> splitMoves =
            board.GenerateLegalMoves(board);

        List<Move> moves = new();
        moves.AddRange(splitMoves[0]);
        moves.AddRange(splitMoves[1]);

        if (Book.TryGetLegalMove(board, moves, out Move bookMove))
        {
            clock.Stop();

            return new DetailedMove(bookMove, 0, clock.ElapsedMilliseconds, 0, 0, 0, 0);
        }

        if (moves.Count == 0)
            return default;

        table.Clear();

        Move bestMove = default;

        float bestScore = -INFINITY;

        try
        {
            // Iterative deepening
            for (int currentDepth = 1; currentDepth <= 64; currentDepth++)
            {
                float alpha = -INFINITY;

                foreach (Move move in OrderMoves(moves, board, bestMove))
                {
                    UndoMoveInfo oldBoard =
                        new UndoMoveInfo(board);

                    board.MakeMove(move);
                    board.hashHistory.Add(Zobrist_1_0.Key(board));
                    float score;

                    try
                    {
                        score = -Search(currentDepth - 1, -INFINITY, -alpha, board, 1);
                    }
                    finally
                    {
                        board.UnmakeMove(oldBoard);
                    }

                    if (score > alpha)
                    {
                        alpha = score;
                        bestMove = move;
                        bestScore = alpha;
                    }
                }

                depthReached = currentDepth;
                if (Math.Abs(bestScore) > MATE_THRESHOLD) break;
            }
        }
        catch (TimeoutException)
        {

        }

        if (bestMove.Equals(default(Move))) bestMove = moves[0];

        clock.Stop();
        return new DetailedMove(bestMove, checkBoard, clock.ElapsedMilliseconds, bestScore, transpositionCount, depthReached, selectiveDepth);
    }

    public static ulong GetPieceHashKey(int piece, int square) 
    { 
        return Zobrist_1_0.Piece(piece, square); 
    } 
    public static ulong GetPositionKey(Board board) 
    { 
        return Zobrist_1_0.Key(board); 
    }
}

internal static class Zobrist_1_0
{
    // Indexed by [piece + 6, square]. Pieces go from -6 to 6.
    private static readonly ulong[,] PieceKeys = new ulong[13, 64];
    private static readonly ulong[] CastleKeys = new ulong[4];
    private static readonly ulong[] EnPassantKeys = new ulong[8];
    private static readonly ulong BlackToMoveKey;

    static Zobrist_1_0()
    {
        var random = new Random(12345); // fixed seed: same keys on every run

        ulong Next()
        {
            byte[] bytes = new byte[8];
            random.NextBytes(bytes);
            return BitConverter.ToUInt64(bytes, 0);
        }

        for (int piece = 0; piece < 13; piece++)
            for (int square = 0; square < 64; square++)
                PieceKeys[piece, square] = Next();

        for (int i = 0; i < 4; i++) CastleKeys[i] = Next();
        for (int i = 0; i < 8; i++) EnPassantKeys[i] = Next();
        BlackToMoveKey = Next();
    }

    public static ulong Piece(int piece, int square) => PieceKeys[piece + 6, square];

    // Full key of a position. The piece part is kept up to date by SetPiece.
    public static ulong Key(Board board)
    {
        ulong key = board.pieceHash;

        if (!board.whiteTurn) key ^= BlackToMoveKey;

        for (int i = 0; i < 4; i++)
            if (board.canCastle[i]) key ^= CastleKeys[i];

        // En passant only counts if a pawn is actually able to capture
        int ep = board.enPassantTarget;
        if (ep != -1)
        {
            ulong capturers = board.whiteTurn
                ? Board.BLACKPAWN_CAPTURES[ep] & board.WP
                : Board.WHITEPAWN_CAPTURES[ep] & board.BP;

            if (capturers != 0) key ^= EnPassantKeys[ep % 8];
        }

        return key;
    }
}

internal enum Bound_1_0 : byte
{
    Exact, // the score is the true value
    Lower, // beta cutoff: the true value is at least this
    Upper  // no move raised alpha: the true value is at most this
}

internal struct TTEntry_1_0
{
    public ulong Key;
    public int Depth;
    public float Score;
    public Bound_1_0 Bound;
    public Move BestMove;
}

internal class TranspositionTable_1_0
{
    private const int SIZE = 1 << 20;
    private readonly TTEntry_1_0[] entries = new TTEntry_1_0[SIZE];

    public void Clear() => Array.Clear(entries);

    public bool TryGet(ulong key, out TTEntry_1_0 entry)
    {
        entry = entries[key & (SIZE - 1)];
        return entry.Key == key;
    }

    public void Store(ulong key, int depth, float score, Bound_1_0 bound, Move bestMove)
    {
        entries[key & (SIZE - 1)] = new TTEntry_1_0
        {
            Key = key,
            Depth = depth,
            Score = score,
            Bound = bound,
            BestMove = bestMove
        };
    }
}