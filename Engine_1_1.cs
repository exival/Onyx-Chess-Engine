using System.Diagnostics;
using System.Numerics;
using static ChessEngine.Game;

namespace ChessEngine;

internal class Engine_1_1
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
    public static readonly TranspositionTable_1_1 table = new();
    private static readonly Stopwatch clock = new();
    private static long timeLimit;

    private static readonly int[][] MgPst =
    {
        // PAWN
        new int[]
        {
             0, 0, 0, 0, 0, 0, 0, 0,
            98, 134, 61, 95, 68, 126, 34, -11,
            -6, 7, 26, 31, 65, 56, 25, -20,
            -14, 13, 6, 21, 23, 12, 17, -23,
            -27, -2, -5, 12, 17, 6, 10, -25,
            -26, -4, -4, -10, 3, 3, 33, -12,
            -35, -1, -20, -23, -15, 24, 38, -22,
             0, 0, 0, 0, 0, 0, 0, 0
        },

        // KNIGHT
        new int[]
        {
            -167, -89, -34, -49, 61, -97, -15, -107,
            -73, -41, 72, 36, 23, 62, 7, -17,
            -47, 60, 37, 65, 84, 129, 73, 44,
            -9, 17, 19, 53, 37, 69, 18, 22,
            -13, 4, 16, 13, 28, 19, 21, -8,
            -23, -9, 12, 10, 19, 17, 25, -16,
            -29, -53, -12, -3, -1, 18, -14, -19,
            -105, -21, -58, -33, -17, -28, -19, -23
        },

        // BISHOP
        new int[]
        {
            -29, 4, -82, -37, -25, -42, 7, -8,
            -26, 16, -18, -13, 30, 59, 18, -47,
            -16, 37, 43, 40, 35, 50, 37, -2,
            -4, 5, 19, 50, 37, 37, 7, -2,
            -6, 13, 13, 26, 34, 12, 10, 4,
            0, 15, 15, 15, 14, 27, 18, 10,
            4, 15, 16, 0, 7, 21, 33, 1,
            -33, -3, -14, -21, -13, -12, -39, -21
        },

        // ROOK
        new int[]
        {
            32, 42, 32, 51, 63, 9, 31, 43,
            27, 32, 58, 62, 80, 67, 26, 44,
            -5, 19, 26, 36, 17, 45, 61, 16,
            -24, -11, 7, 26, 24, 35, -8, -20,
            -36, -26, -12, -1, 9, -7, 6, -23,
            -45, -25, -16, -17, 3, 0, -5, -33,
            -44, -16, -20, -9, -1, 11, -6, -71,
            -19, -13, 1, 17, 16, 7, -37, -26
        },

        // QUEEN
        new int[]
        {
            -28, 0, 29, 12, 59, 44, 43, 45,
            -24, -39, -5, 1, -16, 57, 28, 54,
            -13, -17, 7, 8, 29, 56, 47, 57,
            -27, -27, -16, -16, -1, 17, -2, 1,
            -9, -26, -9, -10, -2, -4, 3, -3,
            -14, 2, -11, -2, -5, 2, 14, 5,
            -35, -8, 11, 2, 8, 15, -3, 1,
            -1, -18, -9, 10, -15, -25, -31, -50
        },

        // KING
        new int[]
        {
            -65, 23, 16, -15, -56, -34, 2, 13,
            29, -1, -20, -7, -8, -4, -38, -29,
            -9, 24, 2, -16, -20, 6, 22, -22,
            -17, -20, -12, -27, -30, -25, -14, -36,
            -49, -1, -27, -39, -46, -44, -33, -51,
            -14, -14, -22, -46, -44, -30, -15, -27,
            1, 7, -8, -64, -43, -16, 9, 8,
            -15, 36, 12, -54, 8, -28, 24, 14
        }
    };

    private static readonly int[][] EgPst =
    {
        // PAWN
        new int[]
        {
             0, 0, 0, 0, 0, 0, 0, 0,
            178, 173, 158, 134, 147, 132, 165, 187,
            94, 100, 85, 67, 56, 53, 82, 84,
            32, 24, 13, 5, -2, 4, 17, 17,
            13, 9, -3, -7, -7, -8, 3, -1,
            4, 7, -6, 1, 0, -5, -1, -8,
            13, 8, 8, 10, 13, 0, 2, -7,
             0, 0, 0, 0, 0, 0, 0, 0
        },

        // KNIGHT
        new int[]
        {
            -58, -38, -13, -28, -31, -27, -63, -99,
            -25, -8, -25, -2, -9, -25, -24, -52,
            -24, -20, 10, 9, -1, -9, -19, -41,
            -17, 3, 22, 22, 22, 11, 8, -18,
            -18, -6, 16, 25, 16, 17, 4, -18,
            -23, -3, -1, 15, 10, -3, -20, -22,
            -42, -20, -10, -5, -2, -20, -23, -44,
            -29, -51, -23, -15, -22, -18, -50, -64
        },

        // BISHOP
        new int[]
        {
            -14, -21, -11, -8, -7, -9, -17, -24,
            -8, -4, 7, -12, -3, -13, -4, -14,
            2, -8, 0, -1, -2, 6, 0, 4,
            -3, 9, 12, 9, 14, 10, 3, 2,
            -6, 3, 13, 19, 7, 10, -3, -9,
            -12, -3, 8, 10, 13, 3, -7, -15,
            -14, -18, -7, -1, 4, -9, -15, -27,
            -23, -9, -23, -5, -9, -16, -5, -17
        },

        // ROOK
        new int[]
        {
            13, 10, 18, 15, 12, 12, 8, 5,
            11, 13, 13, 11, -3, 3, 8, 3,
            7, 7, 7, 5, 4, -3, -5, -3,
            4, 3, 13, 1, 2, 1, -1, 2,
            3, 5, 8, 4, -5, -6, -8, -11,
            -4, 0, -5, -1, -7, -12, -8, -16,
            -6, -6, 0, 2, -9, -9, -11, -3,
            -9, 2, 3, -1, -5, -13, 4, -20
        },

        // QUEEN
        new int[]
        {
            -9, 22, 22, 27, 27, 19, 10, 20,
            -17, 20, 32, 41, 58, 25, 30, 0,
            -20, 6, 9, 49, 47, 35, 19, 9,
            3, 22, 24, 45, 57, 40, 57, 36,
            -18, 28, 19, 47, 31, 34, 39, 23,
            -16, -27, 15, 6, 9, 17, 10, 5,
            -22, -23, -30, -16, -16, -23, -36, -32,
            -33, -28, -22, -43, -5, -32, -20, -41
        },

        // KING
        new int[]
        {
            -74, -35, -18, -18, -11, 15, 4, -17,
            -12, 17, 14, 17, 17, 38, 23, 11,
            10, 17, 23, 15, 20, 45, 44, 13,
            -8, 22, 24, 27, 26, 33, 26, 3,
            -18, -4, 21, 24, 27, 23, 9, -11,
            -19, -3, 11, 21, 23, 16, 7, -9,
            -27, -11, 4, 13, 14, 4, -5, -17,
            -53, -34, -21, -11, -28, -14, -24, -43
        }
    };

    private static readonly int[] MgPieceValues =
    {
        82, 337, 365, 477, 1025, 0
    };

    private static readonly int[] EgPieceValues =
    {
        94, 281, 297, 512, 936, 0
    };

    private static readonly int[] passPawnBonuses =
    {
        0, 90, 60, 40, 25, 15, 15
    };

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
        ulong current = Zobrist_1_1.Key(board);
        int count = 0;

        foreach(ulong key in board.hashHistory)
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

        float passPawnScale = 0.5f + 0.5f * endgameWeight;
        float whiteEval = CountMaterial(1, board, endgameWeight) + EvaluatePassPawns(board, true) * passPawnScale;
        float blackEval = CountMaterial(0, board, endgameWeight) + EvaluatePassPawns(board, false) * passPawnScale;

        float evaluation = whiteEval - blackEval;

        int whiteKingSquare = BitOperations.TrailingZeroCount(board.WK);
        int blackKingSquare = BitOperations.TrailingZeroCount(board.BK);

        if (evaluation >= 200) //End game treashold
        {
            evaluation += ForceKingToCornerEndgameEval(whiteKingSquare, blackKingSquare, endgameWeight);
        }
        else if (evaluation <= -200) //End game treashold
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

        // Priorize the previous search best move
        ulong key = Zobrist_1_1.Key(board);
        Move tableMove = default;
        if (table.TryGet(key, out TTEntry_1_1 entry))
        {
            transpositionCount++;
            tableMove = entry.BestMove;

            if (entry.Depth >= depth)
            {
                float score = ScoreFromTable(entry.Score, ply);

                if (entry.Bound == Bound_1_1.Exact) return score;
                if (entry.Bound == Bound_1_1.Lower && score >= beta) return beta;
                if (entry.Bound == Bound_1_1.Upper && score <= alpha) return alpha;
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

        Bound_1_1 bound = Bound_1_1.Upper;

        float bestScore = -INFINITY;
        Move bestMove = default;

        foreach (Move move in orderedMoves)
        {
            UndoMoveInfo oldBoard =
                new UndoMoveInfo(board);

            board.MakeMove(move);
            board.hashHistory.Add(Zobrist_1_1.Key(board));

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
                table.Store(key, depth, ScoreToTable(beta, ply), Bound_1_1.Lower, move);
                return beta;
            }

            if (evaluation > bestScore)
            {
                bestScore = evaluation;
                bestMove = move;
            }

            if (evaluation > alpha)
            {
                alpha = evaluation;
                bound = Bound_1_1.Exact;
            }
        }

        table.Store(key, depth, ScoreToTable(alpha, ply), bound, bestMove);
        return alpha;
    }

    public static float SearchAllCapturesAndCheck(float alpha, float beta, Board board, int ply, int checksRemaining = 1)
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
        float standPat = 0;
        if (!inCheck)
        {
            standPat = Evaluate(board);

            if (standPat >= beta)
            {
                return beta;
            }

            alpha = Math.Max(alpha, standPat);
        }

        float endgameWeight = CalculateEndgameWeight(board);

        foreach (Move move in OrderMoves(moves, board))
        {
            int capturedPiece = board.GetPiece(move.To);
            bool isCapture = capturedPiece != 0 || move.Flag == MoveFlag.EnPassant;
            bool isPromotion = (int)move.Flag >= 4;

            int gain = move.Flag == MoveFlag.EnPassant ? 100 : GetPieceValue(capturedPiece);

            // 1. Quiet moves are only allowed while we still have checks to spend
            if (!inCheck && !isCapture && !isPromotion && checksRemaining <= 0)
                continue;

            // 2. Delta pruning: skip captures too small to matter
            if (!inCheck && isCapture && !isPromotion
                && endgameWeight < 0.9f
                && standPat + gain + 200 < alpha)
                continue;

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

                board.hashHistory.Add(Zobrist_1_1.Key(board));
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
                material += GetPieceEvaluation(1, square, endgameWeight);  // Pawn
            }
            while (WNCopy != 0)
            {
                int square = BitOperations.TrailingZeroCount(WNCopy);
                WNCopy &= WNCopy - 1;
                material += GetPieceEvaluation(2, square, endgameWeight);  // Knight
            }
            while (WBCopy != 0)
            {
                int square = BitOperations.TrailingZeroCount(WBCopy);
                WBCopy &= WBCopy - 1;
                material += GetPieceEvaluation(3, square, endgameWeight);  // Bishop
            }
            while (WRCopy != 0)
            {
                int square = BitOperations.TrailingZeroCount(WRCopy);
                WRCopy &= WRCopy - 1;
                material += GetPieceEvaluation(4, square, endgameWeight);  // Rook
            }
            while (WQCopy != 0)
            {
                int square = BitOperations.TrailingZeroCount(WQCopy);
                WQCopy &= WQCopy - 1;
                material += GetPieceEvaluation(5, square, endgameWeight);  // Queen
            }

            int kingSquare = BitOperations.TrailingZeroCount(WKCopy);
            material += GetPieceEvaluation(6, kingSquare, endgameWeight);
        }
        else //0 is black
        {
            while (BPCopy != 0)
            {
                int square = BitOperations.TrailingZeroCount(BPCopy);
                BPCopy &= BPCopy - 1;
                material += GetPieceEvaluation(-1, square, endgameWeight);
            }
            while (BNCopy != 0)
            {
                int square = BitOperations.TrailingZeroCount(BNCopy);
                BNCopy &= BNCopy - 1;
                material += GetPieceEvaluation(-2, square, endgameWeight);
            }
            while (BBCopy != 0)
            {
                int square = BitOperations.TrailingZeroCount(BBCopy);
                BBCopy &= BBCopy - 1;
                material += GetPieceEvaluation(-3, square, endgameWeight);
            }
            while (BRCopy != 0)
            {
                int square = BitOperations.TrailingZeroCount(BRCopy);
                BRCopy &= BRCopy - 1;
                material += GetPieceEvaluation(-4, square, endgameWeight);
            }
            while (BQCopy != 0)
            {
                int square = BitOperations.TrailingZeroCount(BQCopy);
                BQCopy &= BQCopy - 1;
                material += GetPieceEvaluation(-5, square, endgameWeight);
            }

            int kingSquare = BitOperations.TrailingZeroCount(BKCopy);
            material += GetPieceEvaluation(-6, kingSquare, endgameWeight);
        }
        return material;
    }

    private static float GetPieceEvaluation(int piece, int square, float endgameWeight)
    {
        int type = Math.Abs(piece) - 1;

        int tableSquare = piece > 0 ? square ^ 56 : square;

        float mgValue = MgPieceValues[type] + MgPst[type][tableSquare];
        float egValue = EgPieceValues[type] + EgPst[type][tableSquare];

        return mgValue * (1f - endgameWeight) + egValue * endgameWeight;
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

            if(move.From == tableMove.From && move.To == tableMove.To && move.Flag == tableMove.Flag)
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
        int friendlyFile = friendlyKingSquare & 7;
        int friendlyRank = friendlyKingSquare >> 3;

        int opponentFile = opponentKingSquare & 7;
        int opponentRank = opponentKingSquare >> 3;

        // Distance between kings, measured in king moves.
        int kingDistance = Math.Max(
            Math.Abs(friendlyFile - opponentFile),
            Math.Abs(friendlyRank - opponentRank)
        );

        // Reward bringing our king closer.
        int kingProximityBonus = 7 - kingDistance;

        // Reward pushing the opponent's king towards the edge.
        int opponentDistanceFromCentre =
            Math.Max(3 - opponentFile, opponentFile - 4) +
            Math.Max(3 - opponentRank, opponentRank - 4);

        int evaluation =
            kingProximityBonus * 10 +
            opponentDistanceFromCentre * 10;

        return (int)(evaluation * endgameWeight);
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

        table.NewSearch();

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
                    board.hashHistory.Add(Zobrist_1_1.Key(board));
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

    public static ulong PassPawnMask(int squareIndex, bool pawnColor)
    {
        ulong fileA = 0x_0101_0101_0101_0101;
        int fileIndex = squareIndex % 8;
        ulong fileMask = fileA << fileIndex;
        ulong fileMaskLeft = fileA << Math.Max(fileIndex - 1, 0);
        ulong fileMaskRight = fileA << Math.Min(fileIndex + 1, 7);
        ulong tripleFileMask = fileMask | fileMaskLeft | fileMaskRight;

        int rankIndex = squareIndex / 8;

        ulong forwardMask = 0UL;
        if (pawnColor)
        {
            forwardMask = ulong.MaxValue << 8 * (rankIndex + 1);
        } 
        else
        {
            forwardMask = ulong.MaxValue >> 8 * (8 - rankIndex);
        }

        return tripleFileMask & forwardMask;
    }

    public static int EvaluatePassPawns(Board board, bool isWhite)
    {
        ulong myPawnsBitBoard = isWhite ? board.WP : board.BP;
        ulong enemyPawnsBitBoard = !isWhite ? board.WP : board.BP;
        int bonus = 0;

        while (myPawnsBitBoard != 0)
        {
            int pawnSquare = BitOperations.TrailingZeroCount(myPawnsBitBoard); //Store the lowest bit position
            myPawnsBitBoard &= myPawnsBitBoard - 1; //Remove the now stored bit

            ulong passedPawnMask = PassPawnMask(pawnSquare, isWhite);
            bool isPassedPawn = (enemyPawnsBitBoard & passedPawnMask) == 0;

            if (isPassedPawn)
            {
                int rank = pawnSquare / 8;
                int numSquareFromPromotion = isWhite ? 7 - rank : rank;
                bonus += passPawnBonuses[numSquareFromPromotion];
            }

        
        }

        return bonus;
    }
}

internal static class Zobrist_1_1
{
    // Indexed by [piece + 6, square]. Pieces go from -6 to 6.
    private static readonly ulong[,] PieceKeys = new ulong[13, 64];
    private static readonly ulong[] CastleKeys = new ulong[4];
    private static readonly ulong[] EnPassantKeys = new ulong[8];
    private static readonly ulong BlackToMoveKey;

    static Zobrist_1_1()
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

internal enum Bound_1_1 : byte
{
    Exact, // the score is the true value
    Lower, // beta cutoff: the true value is at least this
    Upper  // no move raised alpha: the true value is at most this
}

internal struct TTEntry_1_1
{
    public ulong Key;
    public int Depth;
    public float Score;
    public Bound_1_1 Bound;
    public Move BestMove;
    public uint Generation;
}

internal class TranspositionTable_1_1
{
    private const int SIZE = 1 << 20;
    private readonly TTEntry_1_1[] entries = new TTEntry_1_1[SIZE];
    private uint generation;
    public void NewSearch()
    {
        unchecked
        {
            generation++;

            //Avoid using zero which identifies an empty square
            if (generation == 0)
            {
                Array.Clear(entries);
                generation = 1;
            }

        }
    }

    public void Clear()
    {
        Array.Clear(entries);
        generation = 0;
    }

    public bool TryGet(ulong key, out TTEntry_1_1 entry)
    {
        int index = (int)(key & (SIZE - 1));
        entry = entries[index];
        return entry.Generation != 0 && entry.Key == key;
    }

    public void Store(ulong key, int depth, float score,  Bound_1_1 bound, Move bestMove)
    {
        int index = (int)(key & (SIZE - 1));

        ref TTEntry_1_1 old = ref entries[index];

        bool occupied = old.Generation != 0;
        bool sameKey = occupied && old.Key == key;

        bool replace;

        if (!occupied)
        {
            replace = true;
        }
        else if (sameKey)
        {
            replace = old.Generation != generation || depth >= old.Depth || bound == Bound_1_1.Exact;
        }
        else
        {
            replace = old.Generation != generation || depth >= old.Depth;
        }

        if (!replace)
        {
            return;
        }

        entries[index] = new TTEntry_1_1
        {
            Key = key,
            Depth = depth,
            Score = score,
            Bound = bound,
            BestMove = bestMove,
            Generation = generation
        };
    }
}