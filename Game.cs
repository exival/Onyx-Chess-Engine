using Raylib_cs;
using System.Diagnostics;
using System.Numerics;

namespace ChessEngine;

internal class Game
{
    private static Task<Move>? engineTask;
    private static bool engineThinking = false;
    
    public static int WIDTH = 1920;
    public static int HEIGHT = 1080;
    public static int CELLSIZE = HEIGHT / 8;

    [System.STAThread]
    public static void Main()
    {
        Raylib.InitWindow(WIDTH, HEIGHT, "Chess Engine");
        Raylib.SetTargetFPS(60);

        Board board = new Board();
        FpsCounter fpsCounter = new FpsCounter();

        string bookPath = Path.Combine(AppContext.BaseDirectory, "book.bin");
        Book.LoadBook(bookPath);

        Info info = new Info();

        
        //board.LoadPositionFromFen("8/3K4/4P3/8/8/8/6k1/7q w - - 0 1");

        List<List<Move>> moves = board.GenerateLegalMoves(board);

        List<Move> captures = moves[0];
        List<Move> quietMoves = moves[1];

        while (!Raylib.WindowShouldClose())
        {
            fpsCounter.Update();

            Raylib.BeginDrawing();
            Raylib.ClearBackground(Color.Black);

            if (board.win == -2)
            {
                //End of game state
                if (captures.Count() == 0 & quietMoves.Count() == 0)
                {
                    int KingSquare = board.whiteTurn ? BitOperations.TrailingZeroCount(board.WK)
                                                        : BitOperations.TrailingZeroCount(board.BK);

                    board.whiteTurn = !board.whiteTurn;
                    if (board.GeneratePseudoLegalMoves()[0].Any(response => response.To == KingSquare))
                    {
                        board.win = board.whiteTurn ? 1 : -1;
                    }
                    else
                    {
                        board.win = 0;
                    }
                    board.whiteTurn = !board.whiteTurn;
                }

                //Generate Black Computer Move
                if (board.whiteTurn == false)
                {
                    Engine_1_1.DetailedMove detailedMove = Engine_1_1.ChooseComputerMove(board, 0_100); //Time in millisecond
                    Move computerMove = detailedMove.move;
                    int checkedPosition = detailedMove.checkedPosition;
                    long timeTaken = detailedMove.timeTaken;
                    float eval = detailedMove.eval / 100f;
                    int transpositionCount = detailedMove.transpositions;
                    int depthReached = detailedMove.depthReached;
                    int selectiveDepth = detailedMove.selectiveDepth;

                    board.eval = -eval;
                    board.depthReached = depthReached;

                    if (!computerMove.Equals(default(Move)))
                    {
                        info.WriteToInfo($"CP {checkedPosition} | TC {transpositionCount} | {timeTaken}ms | {depthReached}/{selectiveDepth} :");
                        info.WriteToInfo($"{board.fullmoveNumber}. {board.GenAlgebraicFromMove(computerMove)}");
                        info.WriteToInfo("");

                        board.PlayComputerMove(computerMove);
                    }
                }
                //Generate White computer move
                else if (board.whiteBot)
                {
                    Engine_1_0.DetailedMove detailedMove = Engine_1_0.ChooseComputerMove(board, 0_100); //Time in millisecond
                    Move computerMove = detailedMove.move;
                    int checkedPosition = detailedMove.checkedPosition;
                    long timeTaken = detailedMove.timeTaken;
                    float eval = detailedMove.eval / 100f;
                    int transpositionCount = detailedMove.transpositions;
                    int depthReached = detailedMove.depthReached;
                    int selectiveDepth = detailedMove.selectiveDepth;

                    //board.eval = eval;
                    board.depthReached = depthReached;

                    if (!computerMove.Equals(default(Move)))
                    {
                        info.WriteToInfo($"CP {checkedPosition} | TC {transpositionCount} | {timeTaken}ms | {depthReached}/{selectiveDepth} :");
                        info.WriteToInfo($"{board.fullmoveNumber}. {board.GenAlgebraicFromMove(computerMove)}");
                        info.WriteToInfo("");

                        board.PlayComputerMove(computerMove);
                    }
                }

                if (board.needUpdate)
                {
                    board.needUpdate = false;
                    board.whiteTurn = !board.whiteTurn;
                    board.enPassantTarget = -1;

                    int from = board.madeMoves.Last().From;
                    int to = board.madeMoves.Last().To;

                    //En passant 🥐
                    int piece = board.GetPiece(board.madeMoves.Last().To);
                    int offset = board.madeMoves.Last().To - board.madeMoves.Last().From;

                    if (piece == 1 && offset == 16)
                    {
                        board.enPassantTarget = to - 8;
                    }
                    else if (piece == -1 && offset == -16)
                    {
                        board.enPassantTarget = to + 8;
                    }

                    //50 move rules
                    int movesLen = board.madeMoves.Count();
                    for (int i = movesLen; i > 0; i--)
                    {
                        if (i > 0)
                        {
                            int pieceSquare = board.GetPiece(board.madeMoves[i - 1].To);
                            if (pieceSquare == 1 | pieceSquare == -1 | board.madeMoves[i - 1].Flag == MoveFlag.Capture)
                            {
                                break;
                            }

                            if (i <= movesLen - 100)
                            {
                                board.win = 0;
                            }
                        }
                        else
                        {
                            break;
                        }
                    }

                    board.hashHistory.Add(Engine_1_0.GetPositionKey(board));

                    moves = board.GenerateLegalMoves(board);
                    captures = moves[0];
                    quietMoves = moves[1];

                    //3 repetition move rule
                    int maxRepetition = board.hashHistory
                                        .GroupBy(x => x)
                                        .Select(g => g.Count())
                                        .DefaultIfEmpty(0)
                                        .Max();
                    if (maxRepetition >= 3) board.win = 0;

                    board.fullmoveNumber++;
                }
            } 

            else if(board.countGame) //If game ended, and if we count them
            {
                if (board.win == 1) //White win
                {
                    board.numberOfWhiteWin++;
                } 
                else if (board.win == -1) //Black win
                {
                    board.numberOfBlackWin++;
                }
                else if (board.win == 0)//Draw
                {
                    board.numberOfDraw++;
                }

                Console.WriteLine($"WIN | White : {board.numberOfWhiteWin} | Draw : {board.numberOfDraw} | Black : {board.numberOfBlackWin}");

                if (board.numberOfWhiteWin + board.numberOfBlackWin + board.numberOfDraw < board.needToPlay) //If the total number of game < n
                {
                    board.LoadPositionFromFen("rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 1");
                    board.hashHistory.Clear();
                    board.hashHistory.Add(Engine_1_0.GetPositionKey(board));
                    board.madeMoves.Clear();
                    board.enPassantTarget = -1;
                    board.fullmoveNumber = 1;
                    board.needUpdate = false;

                    Engine_1_1.table.Clear();

                    moves = board.GenerateLegalMoves(board);
                    captures = moves[0];
                    quietMoves = moves[1];
                    board.win = -2;
                }
                else
                {
                    board.countGame = false; //Stop counting
                }
            }

            Logic(CELLSIZE, board, captures, quietMoves, info);
            Draw(CELLSIZE, board, fpsCounter, captures, quietMoves, info);

            Raylib.EndDrawing();
        }
        
        Raylib.UnloadTexture(board.TextureWP); Raylib.UnloadTexture(board.TextureWN); Raylib.UnloadTexture(board.TextureWB);Raylib.UnloadTexture(board.TextureWR);Raylib.UnloadTexture(board.TextureWQ);Raylib.UnloadTexture(board.TextureWK);
        Raylib.UnloadTexture(board.TextureBP);Raylib.UnloadTexture(board.TextureBN);Raylib.UnloadTexture(board.TextureBB);Raylib.UnloadTexture(board.TextureBR);Raylib.UnloadTexture(board.TextureBQ);Raylib.UnloadTexture(board.TextureBK);

        Raylib.CloseWindow();
    }
    public class FpsCounter
    {
        private readonly Stopwatch _stopwatch = Stopwatch.StartNew();
        private int _frameCount = 0;
        public double CurrentFps { get; private set; }

        // Call this method once per rendered frame
        public void Update()
        {
            _frameCount++;

            // Update the FPS value every 1 second (1000 ms)
            if (_stopwatch.ElapsedMilliseconds >= 1000)
            {
                CurrentFps = _frameCount / _stopwatch.Elapsed.TotalSeconds;
                
                // Reset counters
                _frameCount = 0;
                _stopwatch.Restart();
            }
        }
    }
    public class Board
    {
        //COLORS
        public static readonly Color COLOR_GREEN_SQUARE = new(115, 149, 82, 255);
        public static readonly Color COLOR_WHITE_SQUARE = new(235, 236, 208, 255);
        public static readonly Color COLOR_GREEN_HIGHLIGHTED_SQUARE = new(185, 202, 66, 255);
        public static readonly Color COLOR_WHITE_HIGHLIGHTED_SQUARE = new(245, 246, 129, 255);
        public static readonly Color COLOR_GREEN_PROJECTION = new(99, 128, 70, 255);
        public static readonly Color COLOR_WHITE_PROJECTION = new(202, 203, 179, 255);

        //Global var
        public List<ulong> hashHistory = new();
        public ulong pieceHash = 0;
        public int win = -2; //If 1 white won, if -1 black won, if 0 draw
        public bool drawSquareInfo = true;
        public bool whiteTurn = true;
        public bool needUpdate = false;
        public List<Move> madeMoves = new();
        public int enPassantTarget = -1;
        public bool[] canCastle = {true, true, true, true}; //0 : white queen side | 1 : white king side | 2 : black queen side | 3 : black king side
        public int halfmoveClock = 0;
        public int fullmoveNumber = 1;
        public bool countGame = false;
        public int needToPlay = 100;
        public int numberOfWhiteWin = 0;
        public int numberOfBlackWin = 0;
        public int numberOfDraw = 0;
        public float eval = 0;
        public int depthReached = 0;
        public bool whiteBot = false;
        //Precomputed moves
        public static readonly ulong[] KNIGHT_MOVES = {
            0x0000000000020400UL,
            0x0000000000050800UL,
            0x00000000000A1100UL,
            0x0000000000142200UL,
            0x0000000000284400UL,
            0x0000000000508800UL,
            0x0000000000A01000UL,
            0x0000000000402000UL,
            0x0000000002040004UL,
            0x0000000005080008UL,
            0x000000000A110011UL,
            0x0000000014220022UL,
            0x0000000028440044UL,
            0x0000000050880088UL,
            0x00000000A0100010UL,
            0x0000000040200020UL,
            0x0000000204000402UL,
            0x0000000508000805UL,
            0x0000000A1100110AUL,
            0x0000001422002214UL,
            0x0000002844004428UL,
            0x0000005088008850UL,
            0x000000A0100010A0UL,
            0x0000004020002040UL,
            0x0000020400040200UL,
            0x0000050800080500UL,
            0x00000A1100110A00UL,
            0x0000142200221400UL,
            0x0000284400442800UL,
            0x0000508800885000UL,
            0x0000A0100010A000UL,
            0x0000402000204000UL,
            0x0002040004020000UL,
            0x0005080008050000UL,
            0x000A1100110A0000UL,
            0x0014220022140000UL,
            0x0028440044280000UL,
            0x0050880088500000UL,
            0x00A0100010A00000UL,
            0x0040200020400000UL,
            0x0204000402000000UL,
            0x0508000805000000UL,
            0x0A1100110A000000UL,
            0x1422002214000000UL,
            0x2844004428000000UL,
            0x5088008850000000UL,
            0xA0100010A0000000UL,
            0x4020002040000000UL,
            0x0400040200000000UL,
            0x0800080500000000UL,
            0x1100110A00000000UL,
            0x2200221400000000UL,
            0x4400442800000000UL,
            0x8800885000000000UL,
            0x100010A000000000UL,
            0x2000204000000000UL,
            0x0004020000000000UL,
            0x0008050000000000UL,
            0x00110A0000000000UL,
            0x0022140000000000UL,
            0x0044280000000000UL,
            0x0088500000000000UL,
            0x0010A00000000000UL,
            0x0020400000000000UL,
        };
        public static readonly ulong[] KING_MOVES = {
            0x0000000000000302UL,
            0x0000000000000705UL,
            0x0000000000000E0AUL,
            0x0000000000001C14UL,
            0x0000000000003828UL,
            0x0000000000007050UL,
            0x000000000000E0A0UL,
            0x000000000000C040UL,
            0x0000000000030203UL,
            0x0000000000070507UL,
            0x00000000000E0A0EUL,
            0x00000000001C141CUL,
            0x0000000000382838UL,
            0x0000000000705070UL,
            0x0000000000E0A0E0UL,
            0x0000000000C040C0UL,
            0x0000000003020300UL,
            0x0000000007050700UL,
            0x000000000E0A0E00UL,
            0x000000001C141C00UL,
            0x0000000038283800UL,
            0x0000000070507000UL,
            0x00000000E0A0E000UL,
            0x00000000C040C000UL,
            0x0000000302030000UL,
            0x0000000705070000UL,
            0x0000000E0A0E0000UL,
            0x0000001C141C0000UL,
            0x0000003828380000UL,
            0x0000007050700000UL,
            0x000000E0A0E00000UL,
            0x000000C040C00000UL,
            0x0000030203000000UL,
            0x0000070507000000UL,
            0x00000E0A0E000000UL,
            0x00001C141C000000UL,
            0x0000382838000000UL,
            0x0000705070000000UL,
            0x0000E0A0E0000000UL,
            0x0000C040C0000000UL,
            0x0003020300000000UL,
            0x0007050700000000UL,
            0x000E0A0E00000000UL,
            0x001C141C00000000UL,
            0x0038283800000000UL,
            0x0070507000000000UL,
            0x00E0A0E000000000UL,
            0x00C040C000000000UL,
            0x0302030000000000UL,
            0x0705070000000000UL,
            0x0E0A0E0000000000UL,
            0x1C141C0000000000UL,
            0x3828380000000000UL,
            0x7050700000000000UL,
            0xE0A0E00000000000UL,
            0xC040C00000000000UL,
            0x0203000000000000UL,
            0x0507000000000000UL,
            0x0A0E000000000000UL,
            0x141C000000000000UL,
            0x2838000000000000UL,
            0x5070000000000000UL,
            0xA0E0000000000000UL,
            0x40C0000000000000UL,
        };
        public static readonly ulong[] BLACKPAWN_CAPTURES = {
            0x0000000000000000UL,
            0x0000000000000000UL,
            0x0000000000000000UL,
            0x0000000000000000UL,
            0x0000000000000000UL,
            0x0000000000000000UL,
            0x0000000000000000UL,
            0x0000000000000000UL,
            0x0000000000000002UL,
            0x0000000000000005UL,
            0x000000000000000AUL,
            0x0000000000000014UL,
            0x0000000000000028UL,
            0x0000000000000050UL,
            0x00000000000000A0UL,
            0x0000000000000040UL,
            0x0000000000000200UL,
            0x0000000000000500UL,
            0x0000000000000A00UL,
            0x0000000000001400UL,
            0x0000000000002800UL,
            0x0000000000005000UL,
            0x000000000000A000UL,
            0x0000000000004000UL,
            0x0000000000020000UL,
            0x0000000000050000UL,
            0x00000000000A0000UL,
            0x0000000000140000UL,
            0x0000000000280000UL,
            0x0000000000500000UL,
            0x0000000000A00000UL,
            0x0000000000400000UL,
            0x0000000002000000UL,
            0x0000000005000000UL,
            0x000000000A000000UL,
            0x0000000014000000UL,
            0x0000000028000000UL,
            0x0000000050000000UL,
            0x00000000A0000000UL,
            0x0000000040000000UL,
            0x0000000200000000UL,
            0x0000000500000000UL,
            0x0000000A00000000UL,
            0x0000001400000000UL,
            0x0000002800000000UL,
            0x0000005000000000UL,
            0x000000A000000000UL,
            0x0000004000000000UL,
            0x0000020000000000UL,
            0x0000050000000000UL,
            0x00000A0000000000UL,
            0x0000140000000000UL,
            0x0000280000000000UL,
            0x0000500000000000UL,
            0x0000A00000000000UL,
            0x0000400000000000UL,
            0x0002000000000000UL,
            0x0005000000000000UL,
            0x000A000000000000UL,
            0x0014000000000000UL,
            0x0028000000000000UL,
            0x0050000000000000UL,
            0x00A0000000000000UL,
            0x0040000000000000UL,
        };
        public static readonly ulong[] WHITEPAWN_CAPTURES = {
            0x0000000000000200UL,
            0x0000000000000500UL,
            0x0000000000000A00UL,
            0x0000000000001400UL,
            0x0000000000002800UL,
            0x0000000000005000UL,
            0x000000000000A000UL,
            0x0000000000004000UL,
            0x0000000000020000UL,
            0x0000000000050000UL,
            0x00000000000A0000UL,
            0x0000000000140000UL,
            0x0000000000280000UL,
            0x0000000000500000UL,
            0x0000000000A00000UL,
            0x0000000000400000UL,
            0x0000000002000000UL,
            0x0000000005000000UL,
            0x000000000A000000UL,
            0x0000000014000000UL,
            0x0000000028000000UL,
            0x0000000050000000UL,
            0x00000000A0000000UL,
            0x0000000040000000UL,
            0x0000000200000000UL,
            0x0000000500000000UL,
            0x0000000A00000000UL,
            0x0000001400000000UL,
            0x0000002800000000UL,
            0x0000005000000000UL,
            0x000000A000000000UL,
            0x0000004000000000UL,
            0x0000020000000000UL,
            0x0000050000000000UL,
            0x00000A0000000000UL,
            0x0000140000000000UL,
            0x0000280000000000UL,
            0x0000500000000000UL,
            0x0000A00000000000UL,
            0x0000400000000000UL,
            0x0002000000000000UL,
            0x0005000000000000UL,
            0x000A000000000000UL,
            0x0014000000000000UL,
            0x0028000000000000UL,
            0x0050000000000000UL,
            0x00A0000000000000UL,
            0x0040000000000000UL,
            0x0200000000000000UL,
            0x0500000000000000UL,
            0x0A00000000000000UL,
            0x1400000000000000UL,
            0x2800000000000000UL,
            0x5000000000000000UL,
            0xA000000000000000UL,
            0x4000000000000000UL,
            0x0000000000000000UL,
            0x0000000000000000UL,
            0x0000000000000000UL,
            0x0000000000000000UL,
            0x0000000000000000UL,
            0x0000000000000000UL,
            0x0000000000000000UL,
            0x0000000000000000UL,
        };
        public static readonly ulong[] BLACKPAWN_MOVES = {
            0x0000000000000000UL,
            0x0000000000000000UL,
            0x0000000000000000UL,
            0x0000000000000000UL,
            0x0000000000000000UL,
            0x0000000000000000UL,
            0x0000000000000000UL,
            0x0000000000000000UL,
            0x0000000000000001UL,
            0x0000000000000002UL,
            0x0000000000000004UL,
            0x0000000000000008UL,
            0x0000000000000010UL,
            0x0000000000000020UL,
            0x0000000000000040UL,
            0x0000000000000080UL,
            0x0000000000000100UL,
            0x0000000000000200UL,
            0x0000000000000400UL,
            0x0000000000000800UL,
            0x0000000000001000UL,
            0x0000000000002000UL,
            0x0000000000004000UL,
            0x0000000000008000UL,
            0x0000000000010000UL,
            0x0000000000020000UL,
            0x0000000000040000UL,
            0x0000000000080000UL,
            0x0000000000100000UL,
            0x0000000000200000UL,
            0x0000000000400000UL,
            0x0000000000800000UL,
            0x0000000001000000UL,
            0x0000000002000000UL,
            0x0000000004000000UL,
            0x0000000008000000UL,
            0x0000000010000000UL,
            0x0000000020000000UL,
            0x0000000040000000UL,
            0x0000000080000000UL,
            0x0000000100000000UL,
            0x0000000200000000UL,
            0x0000000400000000UL,
            0x0000000800000000UL,
            0x0000001000000000UL,
            0x0000002000000000UL,
            0x0000004000000000UL,
            0x0000008000000000UL,
            0x0000010000000000UL,
            0x0000020000000000UL,
            0x0000040000000000UL,
            0x0000080000000000UL,
            0x0000100000000000UL,
            0x0000200000000000UL,
            0x0000400000000000UL,
            0x0000800000000000UL,
            0x0001000000000000UL,
            0x0002000000000000UL,
            0x0004000000000000UL,
            0x0008000000000000UL,
            0x0010000000000000UL,
            0x0020000000000000UL,
            0x0040000000000000UL,
            0x0080000000000000UL,
        };
        public static readonly ulong[] WHITEPAWN_MOVES = {
            0x0000000000000100UL,
            0x0000000000000200UL,
            0x0000000000000400UL,
            0x0000000000000800UL,
            0x0000000000001000UL,
            0x0000000000002000UL,
            0x0000000000004000UL,
            0x0000000000008000UL,
            0x0000000000010000UL,
            0x0000000000020000UL,
            0x0000000000040000UL,
            0x0000000000080000UL,
            0x0000000000100000UL,
            0x0000000000200000UL,
            0x0000000000400000UL,
            0x0000000000800000UL,
            0x0000000001000000UL,
            0x0000000002000000UL,
            0x0000000004000000UL,
            0x0000000008000000UL,
            0x0000000010000000UL,
            0x0000000020000000UL,
            0x0000000040000000UL,
            0x0000000080000000UL,
            0x0000000100000000UL,
            0x0000000200000000UL,
            0x0000000400000000UL,
            0x0000000800000000UL,
            0x0000001000000000UL,
            0x0000002000000000UL,
            0x0000004000000000UL,
            0x0000008000000000UL,
            0x0000010000000000UL,
            0x0000020000000000UL,
            0x0000040000000000UL,
            0x0000080000000000UL,
            0x0000100000000000UL,
            0x0000200000000000UL,
            0x0000400000000000UL,
            0x0000800000000000UL,
            0x0001000000000000UL,
            0x0002000000000000UL,
            0x0004000000000000UL,
            0x0008000000000000UL,
            0x0010000000000000UL,
            0x0020000000000000UL,
            0x0040000000000000UL,
            0x0080000000000000UL,
            0x0100000000000000UL,
            0x0200000000000000UL,
            0x0400000000000000UL,
            0x0800000000000000UL,
            0x1000000000000000UL,
            0x2000000000000000UL,
            0x4000000000000000UL,
            0x8000000000000000UL,
            0x0000000000000000UL,
            0x0000000000000000UL,
            0x0000000000000000UL,
            0x0000000000000000UL,
            0x0000000000000000UL,
            0x0000000000000000UL,
            0x0000000000000000UL,
            0x0000000000000000UL,
        };
        public static readonly ulong[] BLACKPAWN_2MOVES = {
            0x0000000000000000UL,
            0x0000000000000000UL,
            0x0000000000000000UL,
            0x0000000000000000UL,
            0x0000000000000000UL,
            0x0000000000000000UL,
            0x0000000000000000UL,
            0x0000000000000000UL,
            0x0000000000000001UL,
            0x0000000000000002UL,
            0x0000000000000004UL,
            0x0000000000000008UL,
            0x0000000000000010UL,
            0x0000000000000020UL,
            0x0000000000000040UL,
            0x0000000000000080UL,
            0x0000000000000101UL,
            0x0000000000000202UL,
            0x0000000000000404UL,
            0x0000000000000808UL,
            0x0000000000001010UL,
            0x0000000000002020UL,
            0x0000000000004040UL,
            0x0000000000008080UL,
            0x0000000000010100UL,
            0x0000000000020200UL,
            0x0000000000040400UL,
            0x0000000000080800UL,
            0x0000000000101000UL,
            0x0000000000202000UL,
            0x0000000000404000UL,
            0x0000000000808000UL,
            0x0000000001010000UL,
            0x0000000002020000UL,
            0x0000000004040000UL,
            0x0000000008080000UL,
            0x0000000010100000UL,
            0x0000000020200000UL,
            0x0000000040400000UL,
            0x0000000080800000UL,
            0x0000000101000000UL,
            0x0000000202000000UL,
            0x0000000404000000UL,
            0x0000000808000000UL,
            0x0000001010000000UL,
            0x0000002020000000UL,
            0x0000004040000000UL,
            0x0000008080000000UL,
            0x0000010100000000UL,
            0x0000020200000000UL,
            0x0000040400000000UL,
            0x0000080800000000UL,
            0x0000101000000000UL,
            0x0000202000000000UL,
            0x0000404000000000UL,
            0x0000808000000000UL,
            0x0001010000000000UL,
            0x0002020000000000UL,
            0x0004040000000000UL,
            0x0008080000000000UL,
            0x0010100000000000UL,
            0x0020200000000000UL,
            0x0040400000000000UL,
            0x0080800000000000UL,
        };
        public static readonly ulong[] WHITEPAWN_2MOVES = {
            0x0000000000010100UL,
            0x0000000000020200UL,
            0x0000000000040400UL,
            0x0000000000080800UL,
            0x0000000000101000UL,
            0x0000000000202000UL,
            0x0000000000404000UL,
            0x0000000000808000UL,
            0x0000000001010000UL,
            0x0000000002020000UL,
            0x0000000004040000UL,
            0x0000000008080000UL,
            0x0000000010100000UL,
            0x0000000020200000UL,
            0x0000000040400000UL,
            0x0000000080800000UL,
            0x0000000101000000UL,
            0x0000000202000000UL,
            0x0000000404000000UL,
            0x0000000808000000UL,
            0x0000001010000000UL,
            0x0000002020000000UL,
            0x0000004040000000UL,
            0x0000008080000000UL,
            0x0000010100000000UL,
            0x0000020200000000UL,
            0x0000040400000000UL,
            0x0000080800000000UL,
            0x0000101000000000UL,
            0x0000202000000000UL,
            0x0000404000000000UL,
            0x0000808000000000UL,
            0x0001010000000000UL,
            0x0002020000000000UL,
            0x0004040000000000UL,
            0x0008080000000000UL,
            0x0010100000000000UL,
            0x0020200000000000UL,
            0x0040400000000000UL,
            0x0080800000000000UL,
            0x0101000000000000UL,
            0x0202000000000000UL,
            0x0404000000000000UL,
            0x0808000000000000UL,
            0x1010000000000000UL,
            0x2020000000000000UL,
            0x4040000000000000UL,
            0x8080000000000000UL,
            0x0100000000000000UL,
            0x0200000000000000UL,
            0x0400000000000000UL,
            0x0800000000000000UL,
            0x1000000000000000UL,
            0x2000000000000000UL,
            0x4000000000000000UL,
            0x8000000000000000UL,
            0x0000000000000000UL,
            0x0000000000000000UL,
            0x0000000000000000UL,
            0x0000000000000000UL,
            0x0000000000000000UL,
            0x0000000000000000UL,
            0x0000000000000000UL,
            0x0000000000000000UL,
        };
        public static readonly int[] BISHOP_DIRECTION = { -9, -7, 7, 9 };
        public static readonly int[] ROOK_DIRECTION = { -8, -1, 1, 8 };
        public static readonly ulong CASTLING_WHITE_QUEEN_SIDE_MASK = 0x000000000000000E;
        public static readonly ulong CASTLING_WHITE_KING_SIDE_MASK =  0x0000000000000060;
        public static readonly ulong CASTLING_BLACK_QUEEN_SIDE_MASK = 0x0e00000000000000;
        public static readonly ulong CASTLING_BLACK_KING_SIDE_MASK =  0x6000000000000000;

        //Mouse related
        public int selectedFile = -1;
        public int selectedRank = -1;

        //Piece assets
        public float pieceScale = 0.9f;
        public Texture2D TextureWP = Raylib.LoadTexture("assets/wp.png");
        public Texture2D TextureWN = Raylib.LoadTexture("assets/wn.png");
        public Texture2D TextureWB = Raylib.LoadTexture("assets/wb.png");
        public Texture2D TextureWR = Raylib.LoadTexture("assets/wr.png");
        public Texture2D TextureWQ = Raylib.LoadTexture("assets/wq.png");
        public Texture2D TextureWK = Raylib.LoadTexture("assets/wk.png");

        public Texture2D TextureBP = Raylib.LoadTexture("assets/bp.png");
        public Texture2D TextureBN = Raylib.LoadTexture("assets/bn.png");
        public Texture2D TextureBB = Raylib.LoadTexture("assets/bb.png");
        public Texture2D TextureBR = Raylib.LoadTexture("assets/br.png");
        public Texture2D TextureBQ = Raylib.LoadTexture("assets/bq.png");
        public Texture2D TextureBK = Raylib.LoadTexture("assets/bk.png");

        // White pieces
        public ulong WP = 0x000000000000FF00; //1
        public ulong WN = 0x0000000000000042; //2
        public ulong WB = 0x0000000000000024; //3
        public ulong WR = 0x0000000000000081; //4
        public ulong WQ = 0x0000000000000008; //5
        public ulong WK = 0x0000000000000010; //6

        // Black pieces
        public ulong BP = 0x00FF000000000000; //-1
        public ulong BN = 0x4200000000000000; //-2
        public ulong BB = 0x2400000000000000; //-3
        public ulong BR = 0x8100000000000000; //-4
        public ulong BQ = 0x0800000000000000; //-5
        public ulong BK = 0x1000000000000000; //-6

        //Board representation
        public ulong WHITE_OCCUPANCIES => WP | WN | WB | WR | WQ | WK;
        public ulong BLACK_OCCUPANCIES => BP | BN | BB | BR | BQ | BK;
        public ulong OWN_OCCUPANCIES => whiteTurn ? WHITE_OCCUPANCIES : BLACK_OCCUPANCIES;
        public ulong ENEMY_OCCUPANCIES => whiteTurn ? BLACK_OCCUPANCIES : WHITE_OCCUPANCIES;
        public ulong COMBINED_OCCUPANCIES => WHITE_OCCUPANCIES | BLACK_OCCUPANCIES;
        public ulong EMPTY_OCCUPANCIES => ~COMBINED_OCCUPANCIES;
        public void PlayComputerMove(Move move)
        {
            bool irreversible = GetPiece(move.To) != 0 || move.Flag == MoveFlag.EnPassant || (int)move.Flag >= 4; //Promotion and en passant
            MakeMove(move);
            whiteTurn = !whiteTurn;

            madeMoves.Add(new Move(move.From, move.To, irreversible ? MoveFlag.Capture : MoveFlag.Normal));
            needUpdate = true;
        }
        public static int SquareToBit(string square)
        {
            char file = square[0];
            char rank = square[1];
            int fileIndex = file - 'a';
            int rankIndex = rank - '1';
            return rankIndex * 8 + fileIndex;
        }
        public int GetPiece(int square)
        {
            ulong mask = 1UL << square;

            if ((WP & mask) != 0) return 1;
            if ((WN & mask) != 0) return 2;
            if ((WB & mask) != 0) return 3;
            if ((WR & mask) != 0) return 4;
            if ((WQ & mask) != 0) return 5;
            if ((WK & mask) != 0) return 6;

            if ((BP & mask) != 0) return -1;
            if ((BN & mask) != 0) return -2;
            if ((BB & mask) != 0) return -3;
            if ((BR & mask) != 0) return -4;
            if ((BQ & mask) != 0) return -5;
            if ((BK & mask) != 0) return -6;

            return 0;
        }
        public void SetPiece (int square, int piece) 
        {
            ulong bitboardPos = 1UL << square;

            int oldPiece = GetPiece(square);
            if (oldPiece != 0) pieceHash ^= Engine_1_0.GetPieceHashKey(oldPiece, square);
            if (piece != 0) pieceHash ^= Engine_1_0.GetPieceHashKey(piece, square);

            WP &= ~bitboardPos;
            WN &= ~bitboardPos;
            WB &= ~bitboardPos;
            WR &= ~bitboardPos;
            WQ &= ~bitboardPos;
            WK &= ~bitboardPos;

            BP &= ~bitboardPos;
            BN &= ~bitboardPos;
            BB &= ~bitboardPos;
            BR &= ~bitboardPos;
            BQ &= ~bitboardPos;
            BK &= ~bitboardPos;

            switch (piece)
            {
                case 0: break;
                case 1: WP |= bitboardPos; break;
                case 2: WN |= bitboardPos; break;
                case 3: WB |= bitboardPos; break;
                case 4: WR |= bitboardPos; break;
                case 5: WQ |= bitboardPos; break;
                case 6: WK |= bitboardPos; break;
                case -1: BP |= bitboardPos; break;
                case -2: BN |= bitboardPos; break;
                case -3: BB |= bitboardPos; break;
                case -4: BR |= bitboardPos; break;
                case -5: BQ |= bitboardPos; break;
                case -6: BK |= bitboardPos; break;

            }
        }
        public void MovePiece(int from, int to, MoveFlag flag = MoveFlag.Normal)
        {
            if (from >= 0 && to >= 0 && from != to)
            {
                madeMoves.Add(new Move(from, to, flag));
                needUpdate = true;
                int pieceA = GetPiece(from);
                SetPiece(to, pieceA);
                SetPiece(from, 0);
            }

            foreach (Move move in madeMoves)
            {
                //Console.WriteLine($"From {move.From} To {move.To}");
            }
            //Console.WriteLine("================");
        }
        public void MakeMove(Move move)
        {
            whiteTurn = !whiteTurn;
            int piece = GetPiece(move.From);
            enPassantTarget = -1;

            if (Math.Abs(piece) == 1 && Math.Abs(move.To - move.From) == 16)
            {
                enPassantTarget = (move.From + move.To) / 2;
            }

            int capturedPiece = GetPiece(move.To);

            if (capturedPiece == 4)
            {
                if (move.To == 0) canCastle[0] = false;
                if (move.To == 7) canCastle[1] = false;
            }
            else if (capturedPiece == -4)
            {
                if (move.To == 56) canCastle[2] = false;
                if (move.To == 63) canCastle[3] = false;
            }

            switch (piece)
            {
                case 4:
                    if (move.From == 0)
                    {
                        canCastle[0] = false;
                    }
                    else if (move.From == 7)
                    {
                        canCastle[1] = false;
                    }
                    break;
                case -4:
                    if (move.From == 56)
                    {
                        canCastle[2] = false;
                    }
                    else if (move.From == 63)
                    {
                        canCastle[3] = false;
                    }
                    break;
                case 6:
                    canCastle[0] = false;
                    canCastle[1] = false;
                    break;
                case -6:
                    canCastle[2] = false;
                    canCastle[3] = false;
                    break;
            }

            switch (move.Flag) {

                case MoveFlag.Normal:
                case MoveFlag.Capture:
                    SetPiece(move.From, 0);
                    SetPiece(move.To, piece);
                    break;

                case MoveFlag.EnPassant: //En Passant
                    SetPiece(move.From, 0);
                    SetPiece(move.To, piece);
                    SetPiece(move.To + (piece == 1 ? -8 : 8), 0);
                    break;

                case MoveFlag.Castle: //Castle
                    SetPiece(move.From, 0);
                    SetPiece(move.To, piece);

                    switch (move.To)
                    {
                        case 2:    //White queen side
                            SetPiece(0, 0);
                            SetPiece(3, 4);
                            break;

                        case 6:    //White king side
                            SetPiece(7, 0);
                            SetPiece(5, 4);
                            break;

                        case 58:   //Black queen side
                            SetPiece(56, 0);
                            SetPiece(59, -4);
                            break;

                        case 62:   //Black king side
                            SetPiece(63, 0);
                            SetPiece(61, -4);
                            break;
                    }
                    break;

                case MoveFlag.PromotionCaptureKnight:
                case MoveFlag.PromotionKnight :
                    SetPiece(move.From, 0);
                    SetPiece(move.To, piece > 0 ? 2 : -2);
                    break;

                case MoveFlag.PromotionCaptureBishop:
                case MoveFlag.PromotionBishop :
                    SetPiece(move.From, 0);
                    SetPiece(move.To, piece > 0 ? 3 : -3);
                    break;

                case MoveFlag.PromotionCaptureRook:
                case MoveFlag.PromotionRook:
                    SetPiece(move.From, 0);
                    SetPiece(move.To, piece > 0 ? 4 : -4);
                    break;

                case MoveFlag.PromotionCaptureQueen:
                case MoveFlag.PromotionQueen:
                    SetPiece(move.From, 0);
                    SetPiece(move.To, piece > 0 ? 5 : -5);
                    break;
            }
        }
        public void UnmakeMove(UndoMoveInfo oldBoard)
        {
            WP = oldBoard.WP;
            WN = oldBoard.WN;
            WB = oldBoard.WB;
            WR = oldBoard.WR;
            WQ = oldBoard.WQ;
            WK = oldBoard.WK;

            BP = oldBoard.BP;
            BN = oldBoard.BN;
            BB = oldBoard.BB;
            BR = oldBoard.BR;
            BQ = oldBoard.BQ;
            BK = oldBoard.BK;

            canCastle = oldBoard.canCastle;
            enPassantTarget = oldBoard.enPassantSquare;
            whiteTurn = oldBoard.whiteTurn;

            pieceHash = oldBoard.pieceHash;

            while (hashHistory.Count > oldBoard.historyCount)
            {
                hashHistory.RemoveAt(hashHistory.Count - 1);
            }
        }
        public ulong GetSlidingAttacks(int square, int[] directions, ulong occupied)
        {
            ulong moves = 0;

            foreach (int direction in directions)
            {
                int pos = square;

                int row = square / 8;
                int col = square % 8;

                int nextRow = row;
                int nextCol = col;

                // Determine the direction of movement
                if (direction == -9 || direction == -8 || direction == -7)
                    nextRow--;
                else if (direction == 7 || direction == 8 || direction == 9)
                    nextRow++;

                if (direction == -9 || direction == -1 || direction == 7)
                    nextCol--;
                else if (direction == -7 || direction == 1 || direction == 9)
                    nextCol++;

                int rowStep = nextRow - row;
                int colStep = nextCol - col;

                while (true)
                {
                    row += rowStep;
                    col += colStep;

                    if (row < 0 || row >= 8 || col < 0 || col >= 8)
                        break;

                    pos = row * 8 + col;

                    ulong targetBit = 1UL << pos;

                    moves |= targetBit;

                    if ((occupied & targetBit) != 0)
                        break;
                }
            }

            return moves;
        }
        public List<List<Move>> GenerateLegalMoves(Board board)
        {
            List<List<Move>> allMoves = GeneratePseudoLegalMoves();

            List<Move> captures = allMoves[0];
            List<Move> quietMoves = allMoves[1];

            List<Move> legalCaptures = new List<Move>();
            List<Move> legalQuiet = new List<Move>();

            foreach (Move moveToVerify in captures)
            {
                UndoMoveInfo oldBoard = new UndoMoveInfo(board);
                MakeMove(moveToVerify);

                int myKingSquare = whiteTurn ? BitOperations.TrailingZeroCount(BK)
                                             : BitOperations.TrailingZeroCount(WK);

                bool kingInCheck = IsSquareAttacked(myKingSquare, whiteTurn);

                if (!kingInCheck)
                {
                    legalCaptures.Add(moveToVerify);
                }

                UnmakeMove(oldBoard);
            }

            foreach (Move moveToVerify in quietMoves)
            {
                UndoMoveInfo oldBoard = new UndoMoveInfo(board);
                MakeMove(moveToVerify);

                int myKingSquare = whiteTurn ? BitOperations.TrailingZeroCount(BK)
                                             : BitOperations.TrailingZeroCount(WK);

                bool kingInCheck = IsSquareAttacked(myKingSquare, whiteTurn);

                if (!kingInCheck)
                {
                    legalQuiet.Add(moveToVerify);
                }

                UnmakeMove(oldBoard);
            }

            return [legalCaptures, legalQuiet];
        }
        public List<List<Move>> GeneratePseudoLegalMoves()
        {
            List<Move> captures = new();
            List<Move> quietMoves = new();
            bool whiteMove = whiteTurn;
            
            GeneratePawnMoves(captures, quietMoves, whiteMove);
            GenerateKnightMoves(captures, quietMoves, whiteMove);
            GenerateBishopMoves(captures, quietMoves, whiteMove);
            GenerateRookMoves(captures, quietMoves, whiteMove);
            GenerateQueenMoves(captures, quietMoves, whiteMove);
            GenerateKingMoves(captures, quietMoves, whiteMove);

            return [captures, quietMoves];
        }
        public void GeneratePawnMoves(List<Move> captures, List<Move> quietMoves, bool whiteMove)
        {
            ulong pawns = whiteMove ? WP : BP; //Store the current player king bitboard
            while (pawns != 0) //Loop trough every kings of the current player
            {
                int pawnSquare = BitOperations.TrailingZeroCount(pawns);
                pawns &= pawns - 1;

                ulong regularMoves = whiteMove ? pawnSquare/8 == 1 & GetPiece(pawnSquare + 8) == 0 ? WHITEPAWN_2MOVES[pawnSquare] & EMPTY_OCCUPANCIES : WHITEPAWN_MOVES[pawnSquare] & EMPTY_OCCUPANCIES
                                               : pawnSquare/8 == 6 & GetPiece(pawnSquare - 8) == 0 ? BLACKPAWN_2MOVES[pawnSquare] & EMPTY_OCCUPANCIES : BLACKPAWN_MOVES[pawnSquare] & EMPTY_OCCUPANCIES;
                while (regularMoves != 0)
                {
                    int target = BitOperations.TrailingZeroCount(regularMoves);
                    regularMoves &= regularMoves - 1;

                    if (target / 8 == 7 | target / 8 == 0) //White promotion
                    {
                        quietMoves.Add(new Move(pawnSquare, target, MoveFlag.PromotionKnight));
                        quietMoves.Add(new Move(pawnSquare, target, MoveFlag.PromotionBishop));
                        quietMoves.Add(new Move(pawnSquare, target, MoveFlag.PromotionRook));
                        quietMoves.Add(new Move(pawnSquare, target, MoveFlag.PromotionQueen));
                    }
                    else
                    {
                        quietMoves.Add(new Move(pawnSquare, target)); //Add the move to the moves List
                    }
                }

                ulong enPassantMove = 0UL;
                if (enPassantTarget != -1 && GetPiece(enPassantTarget) == 0)
                {
                    int capturedPawnSquare = enPassantTarget + (whiteMove ? -8 : 8);
                    int expectedPawn = whiteMove ? -1 : 1;

                    if (GetPiece(capturedPawnSquare) == expectedPawn)
                    {
                        enPassantMove = 1UL << enPassantTarget;
                    }
                }

                ulong captureMoves = whiteMove ? WHITEPAWN_CAPTURES[pawnSquare] & (ENEMY_OCCUPANCIES | enPassantMove)
                                               : BLACKPAWN_CAPTURES[pawnSquare] & (ENEMY_OCCUPANCIES | enPassantMove);

                while (captureMoves != 0) //Loop until there is nothing left inside targets bitboard
                {
                    int target = BitOperations.TrailingZeroCount(captureMoves); //Store the lowest bit position
                    captureMoves &= captureMoves - 1; //Remove the now stored bit

                    if (target / 8 == 7 | target / 8 == 0) //White promotion
                    {
                        captures.Add(new Move(pawnSquare, target, MoveFlag.PromotionCaptureKnight));
                        captures.Add(new Move(pawnSquare, target, MoveFlag.PromotionCaptureBishop));
                        captures.Add(new Move(pawnSquare, target, MoveFlag.PromotionCaptureRook));
                        captures.Add(new Move(pawnSquare, target, MoveFlag.PromotionCaptureQueen));
                    }
                    else
                    {
                        MoveFlag flag = target == enPassantTarget ? MoveFlag.EnPassant : MoveFlag.Normal;

                        captures.Add(new Move(pawnSquare, target, flag)); //Add the move to the moves List
                    }
                }
            }
        }
        private bool CanCastleThrough(int from, int transit, int to, bool whiteKing)
        {
            int kingPiece = whiteKing ? 6 : -6;
            bool enemyIsWhite = !whiteKing;

            // Cannot castle out of check
            if (IsSquareAttacked(from, enemyIsWhite))
                return false;

            // Temporarily move the king to the transit square.
            // The rook stays in its original position.
            SetPiece(from, 0);
            SetPiece(transit, kingPiece);

            bool transitAttacked =
                IsSquareAttacked(transit, enemyIsWhite);

            // Temporarily move the king to the destination.
            SetPiece(transit, 0);
            SetPiece(to, kingPiece);

            bool destinationAttacked =
                IsSquareAttacked(to, enemyIsWhite);

            // Restore the original position.
            SetPiece(to, 0);
            SetPiece(from, kingPiece);

            return !transitAttacked && !destinationAttacked;
        }
        public bool IsSquareAttacked(int square, bool byWhite)
        {
            ulong target = 1UL << square;

            // Pawn attacks
            ulong pawns = byWhite ? WP : BP;

            while (pawns != 0)
            {
                int from = BitOperations.TrailingZeroCount(pawns);
                pawns &= pawns - 1;

                ulong attacks = byWhite
                    ? WHITEPAWN_CAPTURES[from]
                    : BLACKPAWN_CAPTURES[from];

                if ((attacks & target) != 0)
                    return true;
            }

            // Knight attacks
            ulong knights = byWhite ? WN : BN;

            while (knights != 0)
            {
                int from = BitOperations.TrailingZeroCount(knights);
                knights &= knights - 1;

                if ((KNIGHT_MOVES[from] & target) != 0)
                    return true;
            }

            // King attacks
            ulong kings = byWhite ? WK : BK;

            while (kings != 0)
            {
                int from = BitOperations.TrailingZeroCount(kings);
                kings &= kings - 1;

                if ((KING_MOVES[from] & target) != 0)
                    return true;
            }

            // Bishop and queen attacks
            ulong bishopsQueens = byWhite
                ? WB | WQ
                : BB | BQ;

            ulong bishopAttacks = GetSlidingAttacks(
                square, BISHOP_DIRECTION, COMBINED_OCCUPANCIES);

            if ((bishopAttacks & bishopsQueens) != 0)
                return true;

            // Rook and queen attacks
            ulong rooksQueens = byWhite
                ? WR | WQ
                : BR | BQ;

            ulong rookAttacks = GetSlidingAttacks(
                square, ROOK_DIRECTION, COMBINED_OCCUPANCIES);

            if ((rookAttacks & rooksQueens) != 0)
                return true;

            return false;
        }
        public void GenerateKnightMoves(List<Move> captures, List<Move> quietMoves, bool whiteMove)
        {
            ulong knights = whiteMove ? WN : BN; //Store the current player knight bitboard
            while (knights != 0) //Loop trough every knights of the current player
            {
                int knightSquare = BitOperations.TrailingZeroCount(knights);
                knights &= knights - 1;

                ulong regularMoves = KNIGHT_MOVES[knightSquare] & EMPTY_OCCUPANCIES;
                while (regularMoves != 0) //Loop until there is nothing left inside targets bitboard
                {
                    int target = BitOperations.TrailingZeroCount(regularMoves); //Store the lowest bit position
                    regularMoves &= regularMoves - 1; //Remove the now stored bit
                    quietMoves.Add(new Move(knightSquare, target)); //Add the move to the moves List
                }

                ulong captureMoves = KNIGHT_MOVES[knightSquare] & ENEMY_OCCUPANCIES;
                while (captureMoves != 0) //Loop until there is nothing left inside targets bitboard
                {
                    int target = BitOperations.TrailingZeroCount(captureMoves); //Store the lowest bit position
                    captureMoves &= captureMoves - 1; //Remove the now stored bit
                    captures.Add(new Move(knightSquare, target)); //Add the move to the moves List
                }
            }
        }
        public void GenerateBishopMoves(List<Move> captures, List<Move> quietMoves, bool whiteMove)
        {
            ulong bishops = whiteMove ? WB : BB; //Store the current player bishop bitboard
            while (bishops != 0) //Loop trough every bishop of the current player
            {
                int bishopSquare = BitOperations.TrailingZeroCount(bishops);
                bishops &= bishops - 1;

                ulong moves = GetSlidingAttacks(bishopSquare, BISHOP_DIRECTION, COMBINED_OCCUPANCIES); //Gen pseudo legal move

                ulong regularMoves = moves & EMPTY_OCCUPANCIES; //Generate regular moves using the GetSlidingAttacks functions
                while (regularMoves != 0) //Loop until there is nothing left inside targets bitboard
                {
                    int target = BitOperations.TrailingZeroCount(regularMoves); //Store the lowest bit position
                    regularMoves &= regularMoves - 1; //Remove the now stored bit
                    quietMoves.Add(new Move(bishopSquare, target)); //Add the move to the moves List
                }

                ulong captureMoves = moves & ENEMY_OCCUPANCIES; //Generate captures using the GetSlidingAttacks functions
                while (captureMoves != 0) //Loop until there is nothing left inside targets bitboard
                {
                    int target = BitOperations.TrailingZeroCount(captureMoves); //Store the lowest bit position
                    captureMoves &= captureMoves - 1; //Remove the now stored bit
                    captures.Add(new Move(bishopSquare, target)); //Add the move to the moves List
                }
            }
        }
        public void GenerateRookMoves(List<Move> captures, List<Move> quietMoves, bool whiteMove)
        {
            ulong rooks = whiteMove ? WR : BR; //Store the current player rook bitboard
            while (rooks != 0) //Loop trough every rook of the current player
            {
                int rookSquare = BitOperations.TrailingZeroCount(rooks);
                rooks &= rooks - 1;

                ulong moves = GetSlidingAttacks(rookSquare, ROOK_DIRECTION, COMBINED_OCCUPANCIES); //Gen pseudo legal move

                ulong regularMoves = moves & EMPTY_OCCUPANCIES; //Generate regular moves using the GetSlidingAttacks functions
                while (regularMoves != 0) //Loop until there is nothing left inside targets bitboard
                {
                    int target = BitOperations.TrailingZeroCount(regularMoves); //Store the lowest bit position
                    regularMoves &= regularMoves - 1; //Remove the now stored bit
                    quietMoves.Add(new Move(rookSquare, target)); //Add the move to the moves List
                }

                ulong captureMoves = moves & ENEMY_OCCUPANCIES; //Generate captures using the GetSlidingAttacks functions
                while (captureMoves != 0) //Loop until there is nothing left inside targets bitboard
                {
                    int target = BitOperations.TrailingZeroCount(captureMoves); //Store the lowest bit position
                    captureMoves &= captureMoves - 1; //Remove the now stored bit
                    captures.Add(new Move(rookSquare, target)); //Add the move to the moves List
                }
            }
        }
        public void GenerateQueenMoves(List<Move> captures, List<Move> quietMoves, bool whiteMove)
        {
            ulong queens = whiteMove ? WQ : BQ; //Store the current player queen bitboard
            while (queens != 0) //Loop trough every queen of the current player
            {
                int queenSquare = BitOperations.TrailingZeroCount(queens);
                queens &= queens - 1;

                ulong moves = GetSlidingAttacks(queenSquare, ROOK_DIRECTION, COMBINED_OCCUPANCIES) | 
                              GetSlidingAttacks(queenSquare, BISHOP_DIRECTION, COMBINED_OCCUPANCIES); //Gen pseudo legal move

                ulong regularMoves = moves & EMPTY_OCCUPANCIES; //Generate regular moves using the GetSlidingAttacks functions
                while (regularMoves != 0) //Loop until there is nothing left inside targets bitboard
                {
                    int target = BitOperations.TrailingZeroCount(regularMoves); //Store the lowest bit position
                    regularMoves &= regularMoves - 1; //Remove the now stored bit
                    quietMoves.Add(new Move(queenSquare, target)); //Add the move to the moves List
                }

                ulong captureMoves = moves & ENEMY_OCCUPANCIES; //Generate captures using the GetSlidingAttacks functions
                while (captureMoves != 0) //Loop until there is nothing left inside targets bitboard
                {
                    int target = BitOperations.TrailingZeroCount(captureMoves); //Store the lowest bit position
                    captureMoves &= captureMoves - 1; //Remove the now stored bit
                    captures.Add(new Move(queenSquare, target)); //Add the move to the moves List
                }
            }
        }
        public void GenerateKingMoves(List<Move> captures, List<Move> quietMoves, bool whiteMove)
        {
            ulong kings = whiteMove ? WK : BK; //Store the current player king bitboard
            while (kings != 0) //Loop trough every kings of the current player
            {
                int kingSquare = BitOperations.TrailingZeroCount(kings);
                kings &= kings - 1;

                MoveFlag flag = MoveFlag.Normal;
                ulong CASTLING_MOVES = 0UL;
                if (whiteMove)
                {
                    if (canCastle[0]
                        && (COMBINED_OCCUPANCIES & CASTLING_WHITE_QUEEN_SIDE_MASK) == 0
                        && kingSquare == 4
                        && GetPiece(0) == 4
                        && CanCastleThrough(4, 3, 2, true))
                    {
                        CASTLING_MOVES = CASTLING_MOVES | (ulong)0x4; //represent the square to the double left of white king
                        flag = MoveFlag.Castle;
                    }
                    if (canCastle[1]
                        && (COMBINED_OCCUPANCIES & CASTLING_WHITE_KING_SIDE_MASK) == 0
                        && kingSquare == 4
                        && GetPiece(7) == 4
                        && CanCastleThrough(4, 5, 6, true))
                    {
                        CASTLING_MOVES = CASTLING_MOVES | (ulong)0x40; //represent the square to the double right of white king
                        flag = MoveFlag.Castle;
                    }
                }
                else
                {
                    if (canCastle[2]
                        && (COMBINED_OCCUPANCIES & CASTLING_BLACK_QUEEN_SIDE_MASK) == 0
                        && kingSquare == 60
                        && GetPiece(56) == -4
                        && CanCastleThrough(60, 59, 58, false))
                    {
                        CASTLING_MOVES = CASTLING_MOVES | (ulong)0x400000000000000; //represent the square to the double left of black king
                        flag = MoveFlag.Castle;
                    }
                    if (canCastle[3]
                        && (COMBINED_OCCUPANCIES & CASTLING_BLACK_KING_SIDE_MASK) == 0
                        && kingSquare == 60
                        && GetPiece(63) == -4
                        && CanCastleThrough(60, 61, 62, false))
                    {
                        CASTLING_MOVES = CASTLING_MOVES | (ulong)0x4000000000000000; //represent the square to the double right of black king
                        flag = MoveFlag.Castle;
                    }
                }


                ulong regularMoves = KING_MOVES[kingSquare] & EMPTY_OCCUPANCIES;

                while (regularMoves != 0) //Loop until there is nothing left inside targets bitboard
                {
                    int target = BitOperations.TrailingZeroCount(regularMoves); //Store the lowest bit position
                    regularMoves &= regularMoves - 1; //Remove the now stored bit
                    quietMoves.Add(new Move(kingSquare, target)); //Add the move to the moves List
                }

                while (CASTLING_MOVES != 0)
                {
                    int target = BitOperations.TrailingZeroCount(CASTLING_MOVES);
                    CASTLING_MOVES &= CASTLING_MOVES - 1;
                    quietMoves.Add(new Move(kingSquare, target, MoveFlag.Castle));
                }

                ulong captureMoves = KING_MOVES[kingSquare] & ENEMY_OCCUPANCIES;
                while (captureMoves != 0) //Loop until there is nothing left inside targets bitboard
                {
                    int target = BitOperations.TrailingZeroCount(captureMoves); //Store the lowest bit position
                    captureMoves &= captureMoves - 1; //Remove the now stored bit
                    captures.Add(new Move(kingSquare, target)); //Add the move to the moves List
                }
            }
        }
        public int MoveGenerationTest (int depth, Board board)
        {
            if (depth == 0)
            {
                return 1;
            }

            List<List<Move>> moves = board.GenerateLegalMoves(board);
            List<Move> captures = moves[0];
            List<Move> quiet = moves[1];
            int numposition = 0;

            foreach (Move move in captures)
            {
                UndoMoveInfo oldBoard = new UndoMoveInfo(board);
                board.MakeMove(move);
                numposition += MoveGenerationTest(depth - 1, board);
                board.UnmakeMove(oldBoard);
            }
            foreach (Move move in quiet)
            {
                UndoMoveInfo oldBoard = new UndoMoveInfo(board);
                board.MakeMove(move);
                numposition += MoveGenerationTest(depth - 1, board);
                board.UnmakeMove(oldBoard);
            }

            return numposition;
        }
        public int GetPieceTypeFromSymbol(char symbol)
        {
            switch (symbol)
            {
                case 'P':
                    return 1;
                case 'N':
                    return 2;
                case 'B':
                    return 3;
                case 'R':
                    return 4;
                case 'Q':
                    return 5;
                case 'K':
                    return 6;

                case 'p':
                    return -1;
                case 'n':
                    return -2;
                case 'b':
                    return -3;
                case 'r':
                    return -4;
                case 'q':
                    return -5;
                case 'k':
                    return -6;

                default:
                    return 0;
            }
        }
        public char GetPieceSymbolFromType(int piece)
        {
            switch (piece)
            {
                case 1:
                    return 'P';
                case 2:
                    return 'N';
                case 3:
                    return 'B';
                case 4:
                    return 'R';
                case 5:
                    return 'Q';
                case 6:
                    return 'K';

                case -1:
                    return 'p';
                case -2:
                    return 'n';
                case -3:
                    return 'b';
                case -4:
                    return 'r';
                case -5:
                    return 'q';
                case -6:
                    return 'k';

                default:
                    return '@';
            }
        }
        public void LoadPositionFromFen(string fen)
        {
            WP = 0UL;
            WN = 0UL;
            WB = 0UL;
            WR = 0UL;
            WQ = 0UL;
            WK = 0UL;
            BP = 0UL;
            BN = 0UL;
            BB = 0UL;
            BR = 0UL;
            BQ = 0UL;
            BK = 0UL;

            pieceHash = 0UL;

            string fenBoard = fen.Split(' ')[0];
            int file = 0, rank = 7;

            string[] splitedFen = fen.Split(' ');

            foreach (char symbol in splitedFen[0])
            {
                if (symbol == '/')
                {
                    file = 0;
                    rank--;
                } else
                {
                    if (char.IsDigit (symbol))
                    {
                        file += (int)char.GetNumericValue(symbol);
                    } else
                    {
                        int piece = GetPieceTypeFromSymbol(symbol);
                        SetPiece(rank * 8 + file, piece);
                        file++;
                    }
                }
            }

            whiteTurn = splitedFen[1] == "w";

            canCastle[0] = splitedFen[2].Contains('Q');
            canCastle[1] = splitedFen[2].Contains('K');
            canCastle[2] = splitedFen[2].Contains('q');
            canCastle[3] = splitedFen[2].Contains('k');

            if (!(splitedFen[3] == "-"))
            {
                enPassantTarget = GetSquareFromAlgebraic(splitedFen[3]);
            }
            else
            {
                enPassantTarget = -1;
            }

            halfmoveClock = Convert.ToInt32(splitedFen[4]);
            fullmoveNumber = Convert.ToInt32(splitedFen[5]);

        }
        public string GenFenFromPosition(Board board)
        {
            string fen = "";

            //Adding piece and empty square
            int currentEmpty = 0;
            for (int rank = 7; rank >= 0; rank--)
            {
                for (int file = 0; file <= 7; file++)
                {
                    int piece = GetPiece(rank * 8 + file);
                    if (piece == 0)
                    {
                        currentEmpty++;
                    }
                    else
                    {
                        if (currentEmpty != 0) fen += currentEmpty;
                        fen += GetPieceSymbolFromType(piece);
                        currentEmpty = 0;
                    }
                }
                if (currentEmpty != 0) fen += currentEmpty;
                currentEmpty = 0;
                if(rank != 0) fen += '/';
            }

            //Adding whose playing
            fen += " " + (board.whiteTurn ? 'w' : 'b') + " ";

            //Adding castling right
            string rights = "";
            if (canCastle[1]) rights += "K";
            if (canCastle[0]) rights += "Q";
            if (canCastle[3]) rights += "k";
            if (canCastle[2]) rights += "q";
            fen += (rights.Length == 0 ? "-" : rights) + " ";

            fen += (board.enPassantTarget != -1 ? $"{GenAlgebraicFromSquare(board.enPassantTarget)} " : "- ");

            fen += $"{board.halfmoveClock} ";

            fen += board.fullmoveNumber;

            return fen;
        }
        public string GenAlgebraicFromSquare(int square)
        {
            if (square < 0 || square >= 64)
                throw new ArgumentOutOfRangeException(nameof(square));

            char file = (char)('a' + square % 8);
            char rank = (char)('1' + square / 8);

            return $"{file}{rank}";
        }
        public int GetSquareFromAlgebraic(string squareAlgebraic)
        {
            int file = (int)(squareAlgebraic[0] - 'a');
            int rank = (int)(squareAlgebraic[1]);
            return rank * 8 + file;
        }
        private char GetPromotionLetter(MoveFlag flag)
        {
            switch (flag)
            {
                case MoveFlag.PromotionCaptureQueen:
                case MoveFlag.PromotionQueen:
                    return 'Q';

                case MoveFlag.PromotionCaptureRook:
                case MoveFlag.PromotionRook:
                    return 'R';

                case MoveFlag.PromotionCaptureBishop:
                case MoveFlag.PromotionBishop:
                    return 'B';

                case MoveFlag.PromotionCaptureKnight:
                case MoveFlag.PromotionKnight:
                    return 'N';

                default:
                    return '\0';

            }
        }
        private string GetMoveDisambiguation(Move move, int movingPiece)
        {
            List<List<Move>> legalMoves = GenerateLegalMoves(this);

            List<Move> alternatives = legalMoves
                .SelectMany(list => list)
                .Where(other =>
                    other.From != move.From &&
                    other.To == move.To &&
                    Math.Abs(GetPiece(other.From)) == Math.Abs(movingPiece))
                .ToList();

            if (alternatives.Count == 0)
                return "";

            bool sameFile = alternatives.Any(
                other => other.From % 8 == move.From % 8
            );

            bool sameRank = alternatives.Any(
                other => other.From / 8 == move.From / 8
            );

            if (!sameFile)
                return ((char)('a' + move.From % 8)).ToString();

            if (!sameRank)
                return ((char)('1' + move.From / 8)).ToString();

            return GenAlgebraicFromSquare(move.From);
        }
        private string GetCheckSuffix(Move move)
        {
            UndoMoveInfo oldBoard = new UndoMoveInfo(this);

            try
            {
                MakeMove(move);

                int enemyKingSquare = whiteTurn
                    ? BitOperations.TrailingZeroCount(WK)
                    : BitOperations.TrailingZeroCount(BK);

                bool isCheck = IsSquareAttacked(
                    enemyKingSquare,
                    !whiteTurn
                );

                if (!isCheck)
                    return "";

                List<List<Move>> replies = GenerateLegalMoves(this);

                bool hasLegalMoves =
                    replies[0].Count > 0 || replies[1].Count > 0;

                return hasLegalMoves ? "+" : "#";
            }
            finally
            {
                UnmakeMove(oldBoard);
            }
        }
        public string GenAlgebraicFromMove(Move move)
        {
            int movingPiece = GetPiece(move.From);
            int capturedPiece = GetPiece(move.To);

            if (movingPiece == 0)
                throw new ArgumentException("No piece on the source square.");

            bool isCapture =
                capturedPiece != 0 ||
                move.Flag == MoveFlag.Capture ||
                move.Flag == MoveFlag.EnPassant ||
                (int)move.Flag >= 8;

            string targetSquare = GenAlgebraicFromSquare(move.To);
            string notation = "";

            // Castling
            if (move.Flag == MoveFlag.Castle)
            {
                notation = move.To == 2 || move.To == 58
                    ? "O-O-O"
                    : "O-O";
            }
            else if (Math.Abs(movingPiece) == 1) // Pawn
            {
                if (isCapture)
                {
                    char pawnFile = (char)('a' + move.From % 8);
                    notation += $"{pawnFile}x";
                }

                notation += targetSquare;

                // Promotion
                char promotion = GetPromotionLetter(move.Flag);

                if (promotion != '\0')
                    notation += $"={promotion}";
            }
            else
            {
                // Piece letter
                char pieceLetter = Math.Abs(movingPiece) switch
                {
                    2 => 'N',
                    3 => 'B',
                    4 => 'R',
                    5 => 'Q',
                    6 => 'K',
                    _ => throw new ArgumentException("Unknown piece.")
                };

                notation += pieceLetter;

                // Disambiguation
                notation += GetMoveDisambiguation(move, movingPiece);

                if (isCapture)
                    notation += "x";

                notation += targetSquare;
            }

            // Check or checkmate
            notation += GetCheckSuffix(move);

            return notation;
        }
    }
    public class Info
    {
        public readonly int evalThickness = 80;
        public int XOFFSET => CELLSIZE * 8 + evalThickness;
        public readonly int YOFFSET = CELLSIZE * 8;
        public string info = "";

        //Scroll panel
        private float scrollOffset = 0f;

        private const int fontSize = 25;
        private const float lineHeight = 35f;
        private const float padding = 20f;
        private Rectangle viewBox = new(1250, 50, 620, 980);


        public void WriteToInfo(string text)
        {
            info = info + $"{text}\n";

            //Automaticaly scroll to the lastest text
            string[] lines = info.Split('\n');
            float contentHeight = lines.Length * lineHeight;

            float maxScroll = Math.Max(0, contentHeight - viewBox.Height + padding * 2);
            scrollOffset = maxScroll;
        }
        public void DrawTextInfo()
        {
            //Mouse wheel
            Vector2 mouse = Raylib.GetMousePosition();

            if (Raylib.CheckCollisionPointRec(mouse, viewBox))
            {
                float wheel = Raylib.GetMouseWheelMove();
                scrollOffset -= wheel * 40f;
            }

            //Calculate total content height
            string[] lines = info.Split('\n');

            float contentHeight = lines.Length * lineHeight;
            float maxScroll = Math.Max(0, contentHeight - viewBox.Height + padding * 2);

            //Clamp scrolling
            scrollOffset = Math.Clamp(scrollOffset, 0, maxScroll);

            //Panel background
            Raylib.DrawRectangleRec(viewBox, new Color(25, 25, 25, 255));
            Raylib.DrawRectangleLinesEx(viewBox, 2, Color.Gray);

            //Clip everything outside the panel
            Raylib.BeginScissorMode((int)viewBox.X, (int)viewBox.Y, (int)viewBox.Width, (int)viewBox.Height);

            float textY = viewBox.Y + padding - scrollOffset;

            foreach (string line in lines)
            {
                Raylib.DrawText(line, (int)(viewBox.X + padding), (int)textY, (int)fontSize, Color.White);

                textY += lineHeight;
            }

            Raylib.EndScissorMode();
        }
        public void DrawEvalBar(Board board)
        {
            Raylib.DrawRectangle(10, 10, evalThickness - 20, HEIGHT - 20, Color.White);
            Raylib.DrawRectangle(10, 10, evalThickness - 20, Convert.ToInt32((HEIGHT - 20) / 2 - (board.eval * (HEIGHT - 20)/20)), Color.DarkGray);

            string text = "";
            if (Math.Abs(board.eval) >= 900)
            {
                text = $"M{board.depthReached}";
            }
            else
            {
                text = $"{board.eval:F1}";
            }

            Raylib.DrawText(text, (20 + evalThickness / 2) - Raylib.MeasureText(text, 30), (HEIGHT/2) - (30 / 2), 30, Color.Black);
        }
        public void DrawPieceCount(Board board)
        {


            int whiteCount = BitOperations.PopCount(board.WP) * 1 +
                             BitOperations.PopCount(board.WN) * 3 +
                             BitOperations.PopCount(board.WB) * 3 +
                             BitOperations.PopCount(board.WR) * 5 +
                             BitOperations.PopCount(board.WQ) * 1;

            int blackCount = BitOperations.PopCount(board.BP) * 1 +
                             BitOperations.PopCount(board.BN) * 3 +
                             BitOperations.PopCount(board.BB) * 3 +
                             BitOperations.PopCount(board.BR) * 5 +
                             BitOperations.PopCount(board.BQ) * 1;

            if (whiteCount - blackCount > 0)
            {
                Raylib.DrawText($"+{whiteCount - blackCount}", XOFFSET + 10, YOFFSET - 40, 30, Color.White);
            }
            else if (blackCount - whiteCount > 0) 
            {
                Raylib.DrawText($"+{blackCount - whiteCount}", XOFFSET + 10, 10, 30, Color.White);
            }
        }
    }

    public struct Move
    {
        public byte From;
        public byte To;
        public MoveFlag Flag;
        public Move(int from, int to, MoveFlag flag = MoveFlag.Normal)
        {
            From = (byte)from;
            To = (byte)to;
            Flag = flag;
        }

        public override string ToString()
        {
            return $"{From} -> {To}";
        }
    }
    public struct UndoMoveInfo
    {
        public ulong WP;
        public ulong WN;
        public ulong WB;
        public ulong WR;
        public ulong WQ;
        public ulong WK;

        public ulong BP;
        public ulong BN;
        public ulong BB;
        public ulong BR;
        public ulong BQ;
        public ulong BK;

        public bool[] canCastle;
        public int enPassantSquare;
        public bool whiteTurn;
        public int historyCount;
        public ulong pieceHash;
        public UndoMoveInfo(Board board)
        {
            WP = board.WP;
            WN = board.WN;
            WB = board.WB;
            WR = board.WR;
            WQ = board.WQ;
            WK = board.WK;

            BP = board.BP;
            BN = board.BN;
            BB = board.BB;
            BR = board.BR;
            BQ = board.BQ;
            BK = board.BK;

            canCastle = (bool[])board.canCastle.Clone();
            enPassantSquare = board.enPassantTarget;
            whiteTurn = board.whiteTurn;
            historyCount = board.hashHistory.Count;
            pieceHash = board.pieceHash;
        }
    }
    public enum MoveFlag
    {
        Normal = 0,
        EnPassant = 1,
        Castle = 2,
        Capture = 3,
        PromotionQueen = 4,
        PromotionRook = 5,
        PromotionBishop = 6,
        PromotionKnight = 7,
        PromotionCaptureQueen = 8,
        PromotionCaptureRook = 9,
        PromotionCaptureBishop = 10,
        PromotionCaptureKnight = 11
    }

    static void Draw(int CELLSIZE, Board board, FpsCounter fpsCounter, List<Move> captures, List<Move> quietMoves, Info info)
    {
        int evalThickness = info.evalThickness;

        //Draw BOARD, piece PROJECTION
        bool bit = true;
        for (int i = 0; i < 8; i++)
        {

            if (i % 2 == 0)
            {
                bit = true;
            }
            else
            {
                bit = false;
            }

            for (int y = 0; y < 8; y++)
            {
                bit = !bit;

                int Index = board.selectedRank * 8 + board.selectedFile;
                bool isPiece = ((1UL << Index) & (board.whiteTurn ? board.WHITE_OCCUPANCIES : board.BLACK_OCCUPANCIES)) != 0;

                int From = board.madeMoves.Count() != 0 ? board.madeMoves.Last().From : -1;
                int To = board.madeMoves.Count() != 0 ? board.madeMoves.Last().To : -1;

                if (bit == false)
                {
                    if ((board.selectedFile == y && board.selectedRank == i && isPiece) | (From == (i * 8 + y)) | (To == (i * 8 + y)))
                    {
                        Raylib.DrawRectangle(y * CELLSIZE + evalThickness, CELLSIZE * 7 - i * CELLSIZE, CELLSIZE, CELLSIZE, Board.COLOR_GREEN_HIGHLIGHTED_SQUARE);
                    } else
                    {
                        Raylib.DrawRectangle(y * CELLSIZE + evalThickness, CELLSIZE * 7 - i * CELLSIZE, CELLSIZE, CELLSIZE, Board.COLOR_GREEN_SQUARE);
                    }
                }
                else
                {
                    if ((board.selectedFile == y && board.selectedRank == i && isPiece) | (From == (i * 8 + y)) | (To == (i * 8 + y)))
                    {
                        Raylib.DrawRectangle(y * CELLSIZE + evalThickness, CELLSIZE * 7 - i * CELLSIZE, CELLSIZE, CELLSIZE, Board.COLOR_WHITE_HIGHLIGHTED_SQUARE);
                    } else
                    {
                        Raylib.DrawRectangle(y * CELLSIZE + evalThickness, CELLSIZE * 7 - i * CELLSIZE, CELLSIZE, CELLSIZE, Board.COLOR_WHITE_SQUARE);
                    }
                }

                //Draw capture / quiet moves info
                if (board.drawSquareInfo == true)
                {
                    int radius = 25;
                    foreach (Move move in quietMoves)
                    {
                        if (move.To == i * 8 + y && move.From == board.selectedRank*8+board.selectedFile)
                        {
                            
                            if (bit == false)
                            {
                                Raylib.DrawCircle((y * CELLSIZE) + CELLSIZE/2 + evalThickness, (CELLSIZE * 7 - i * CELLSIZE) + CELLSIZE/2, radius, Board.COLOR_GREEN_PROJECTION);
                            } 
                            else
                            {
                                Raylib.DrawCircle((y * CELLSIZE) + CELLSIZE/2 + evalThickness, (CELLSIZE * 7 - i * CELLSIZE) + CELLSIZE/2, radius, Board.COLOR_WHITE_PROJECTION);
                            }
                        }
                    }

                    int radius2 = 60;
                    foreach (Move move in captures)
                    {
                        if (move.To == i * 8 + y && move.From == board.selectedRank * 8 + board.selectedFile)
                        {
                            if (bit == false)
                            {
                                Raylib.DrawCircle((y * CELLSIZE) + CELLSIZE / 2 + evalThickness, (CELLSIZE * 7 - i * CELLSIZE) + CELLSIZE / 2, radius2, Board.COLOR_GREEN_PROJECTION);
                                Raylib.DrawCircle((y * CELLSIZE) + CELLSIZE / 2 + evalThickness, (CELLSIZE * 7 - i * CELLSIZE) + CELLSIZE / 2, radius2*0.8f, Board.COLOR_GREEN_SQUARE);
                            }
                            else
                            {
                                Raylib.DrawCircle((y * CELLSIZE) + CELLSIZE / 2 + evalThickness, (CELLSIZE * 7 - i * CELLSIZE) + CELLSIZE / 2, radius2, Board.COLOR_WHITE_PROJECTION);
                                Raylib.DrawCircle((y * CELLSIZE) + CELLSIZE / 2 + evalThickness, (CELLSIZE * 7 - i * CELLSIZE) + CELLSIZE / 2, radius2 * 0.8f, Board.COLOR_WHITE_SQUARE);
                            }
                        }
                    }
                }
            }
        }

        //Draw rank and file info
        bit = true;
        for (int file = 0; file < 8; file++)
        {
            bit = !bit;

            if (bit == false)
            {
                Raylib.DrawText($"{Convert.ToChar(file + 65)}", file * CELLSIZE + evalThickness + (CELLSIZE - 25), HEIGHT - 30, 25, Board.COLOR_WHITE_SQUARE);
            }
            else
            {
                Raylib.DrawText($"{Convert.ToChar(file + 65)}", file * CELLSIZE + evalThickness + (CELLSIZE - 25), HEIGHT - 30, 25, Board.COLOR_GREEN_SQUARE);
            }
        }
        for (int rank = 0; rank < 8; rank++)
        {
            bit = !bit;

            if (bit == false)
            {
                Raylib.DrawText($"{rank + 1}", evalThickness + 10, CELLSIZE * 7 - rank * CELLSIZE + 10, 25, Board.COLOR_WHITE_SQUARE);
            }
            else
            {
                Raylib.DrawText($"{rank + 1}", evalThickness + 10, CELLSIZE * 7 - rank * CELLSIZE + 10, 25, Board.COLOR_GREEN_SQUARE);
            }
        }

        //Draw PIECES
        for (int i = 0; i < 8; i++)
        {
            for (int y = 0; y < 8; y++)
            {
                int piece = board.GetPiece(i * 8 + y);

                switch (piece)
                {
                    case 1:
                        Raylib.DrawTextureEx(board.TextureWP, new Vector2(y * CELLSIZE + evalThickness, CELLSIZE * 7 - i * CELLSIZE), 0.0f, board.pieceScale, Color.White);
                        break;
                    case 2:
                        Raylib.DrawTextureEx(board.TextureWN, new Vector2(y * CELLSIZE + evalThickness, CELLSIZE * 7 - i * CELLSIZE), 0.0f, board.pieceScale, Color.White);
                        break;
                    case 3:
                        Raylib.DrawTextureEx(board.TextureWB, new Vector2(y * CELLSIZE + evalThickness, CELLSIZE * 7 - i * CELLSIZE), 0.0f, board.pieceScale, Color.White);
                        break;
                    case 4:
                        Raylib.DrawTextureEx(board.TextureWR, new Vector2(y * CELLSIZE + evalThickness, CELLSIZE * 7 - i * CELLSIZE), 0.0f, board.pieceScale, Color.White);
                        break;
                    case 5:
                        Raylib.DrawTextureEx(board.TextureWQ, new Vector2(y * CELLSIZE + evalThickness, CELLSIZE * 7 - i * CELLSIZE), 0.0f, board.pieceScale, Color.White);
                        break;
                    case 6:
                        Raylib.DrawTextureEx(board.TextureWK, new Vector2(y * CELLSIZE + evalThickness, CELLSIZE * 7 - i * CELLSIZE), 0.0f, board.pieceScale, Color.White);
                        break;

                    case -1:
                        Raylib.DrawTextureEx(board.TextureBP, new Vector2(y * CELLSIZE + evalThickness, CELLSIZE * 7 - i * CELLSIZE), 0.0f, board.pieceScale, Color.White);
                        break;
                    case -2:
                        Raylib.DrawTextureEx(board.TextureBN, new Vector2(y * CELLSIZE + evalThickness, CELLSIZE * 7 - i * CELLSIZE), 0.0f, board.pieceScale, Color.White);
                        break;
                    case -3:
                        Raylib.DrawTextureEx(board.TextureBB, new Vector2(y * CELLSIZE + evalThickness, CELLSIZE * 7 - i * CELLSIZE), 0.0f, board.pieceScale, Color.White);
                        break;
                    case -4:
                        Raylib.DrawTextureEx(board.TextureBR, new Vector2(y * CELLSIZE + evalThickness, CELLSIZE * 7 - i * CELLSIZE), 0.0f, board.pieceScale, Color.White);
                        break;
                    case -5:
                        Raylib.DrawTextureEx(board.TextureBQ, new Vector2(y * CELLSIZE + evalThickness, CELLSIZE * 7 - i * CELLSIZE), 0.0f, board.pieceScale, Color.White);
                        break;
                    case -6:
                        Raylib.DrawTextureEx(board.TextureBK, new Vector2(y * CELLSIZE + evalThickness, CELLSIZE * 7 - i * CELLSIZE), 0.0f, board.pieceScale, Color.White);
                        break;

                    default:
                        break;
                }
            }
        }

        //Draw eval bar
        info.DrawEvalBar(board);

        //Draw piece advantage
        info.DrawPieceCount(board);

        //Draw Info
        info.DrawTextInfo();

        //Win related condition
        if (board.win == 1)
        {
            Raylib.DrawText("White WON !", 290, 490, 100, Color.White);
        }
        else if (board.win == -1)
        {
            Raylib.DrawText("Black WON!", 290, 490, 100, Color.White);
        }
        else if (board.win == 0)
        {
            Raylib.DrawText("Draw !", 290, 490, 100, Color.White);
        }

        Raylib.DrawText($"FPS: {fpsCounter.CurrentFps:F1}", 1780, 10, 30, Color.White);
    }

    static void Logic(int CELLSIZE, Board board, List<Move> captures, List<Move> quietMoves, Info info)
    {
        if (Raylib.IsMouseButtonPressed(MouseButton.Left))
        {
            Vector2 mousePos = Raylib.GetMousePosition();
            
            int file = (((int)mousePos.X - info.evalThickness) / CELLSIZE);
            int rank = (7 - ((int)mousePos.Y / CELLSIZE));

            if (file < 8 && rank < 8 && (mousePos.X - info.evalThickness) >= 0)
            {
                int oldIndex = board.selectedRank * 8 + board.selectedFile;
                bool isPiece = ((1UL << oldIndex) & (board.whiteTurn ? board.WHITE_OCCUPANCIES : board.BLACK_OCCUPANCIES)) != 0;
                if (board.selectedFile != -1 && board.selectedRank != -1 && isPiece)
                {
                    foreach (Move move in quietMoves)
                    {
                        if (move.To == rank*8+file && move.From == board.selectedRank*8+board.selectedFile)
                        {
                            info.WriteToInfo($"{board.fullmoveNumber}. {board.GenAlgebraicFromMove(move)}");
                            info.WriteToInfo("");

                            board.MovePiece(oldIndex, rank * 8 + file);
                            int piece = board.GetPiece(rank * 8 + file);

                            //Move the rook if the king castle
                            if (piece == 6 | piece == -6)
                            {
                                int kingOffset = board.madeMoves.Last().To - board.madeMoves.Last().From;

                                if (kingOffset == -2) //Queen side castle
                                {
                                    if (board.madeMoves.Last().To < 8) // White castle
                                    {
                                        board.MovePiece(0, 3);
                                    }
                                    if (board.madeMoves.Last().To > 55) // Black castle
                                    {
                                        board.MovePiece(56, 59);
                                    }
                                }
                                else if (kingOffset == 2) //King side castle
                                {
                                    if (board.madeMoves.Last().To < 8) // White castle
                                    {
                                        board.MovePiece(7, 5);
                                    }
                                    if (board.madeMoves.Last().To > 55) // Black castle
                                    {
                                        board.MovePiece(63, 61);
                                    }
                                }
                            }

                            //Check if a pawn is on the last square
                            if (piece == 1 | piece == -1)
                            {
                                if (rank == 7)
                                {
                                    board.SetPiece(rank * 8 + file, 5);
                                }
                                else if (rank == 0)
                                {
                                    board.SetPiece(rank * 8 + file, -5);
                                }
                            }

                            file = -1;
                            rank = -1;
                        }
                    }

                    foreach (Move move in captures)
                    {
                        if (move.To == rank * 8 + file && move.From == board.selectedRank * 8 + board.selectedFile)
                        {
                            info.WriteToInfo($"{board.fullmoveNumber}. {board.GenAlgebraicFromMove(move)}");
                            info.WriteToInfo("");

                            bool isEnPassant =
                                board.GetPiece(rank * 8 + file) == 0 &&
                                Math.Abs(file - board.selectedFile) == 1 &&
                                Math.Abs(rank - board.selectedRank) == 1 &&
                                Math.Abs(board.GetPiece(oldIndex)) == 1 &&
                                board.enPassantTarget == rank * 8 + file;


                            board.MovePiece(oldIndex, rank * 8 + file, MoveFlag.Capture);

                            if (isEnPassant)
                            {
                                int capteredPawnSquare = board.whiteTurn
                                    ? rank * 8 + file - 8
                                    : rank * 8 + file + 8;

                                board.SetPiece(capteredPawnSquare, 0);
                            }

                            int piece = board.GetPiece(rank * 8 + file);

                            //check if the rook gets eaten then remove the castle right
                            if (!board.whiteTurn)
                            {
                                if (move.To == 0)
                                {
                                    board.canCastle[0] = false;
                                }
                                else if (move.To == 7)
                                {
                                    board.canCastle[1] = false;
                                }
                            }
                            else
                            {
                                if (move.To == 56)
                                {
                                    board.canCastle[2] = false;
                                }
                                else if (move.To == 63)
                                {
                                    board.canCastle[3] = false;
                                }
                            }

                            //Check if a pawn is on the last square
                            if (piece == 1 | piece == -1)
                            {
                                if (rank == 7)
                                {
                                    board.SetPiece(rank * 8 + file, 5);
                                }
                                else if (rank == 0)
                                {
                                    board.SetPiece(rank * 8 + file, -5);
                                }
                            }

                            file = -1;
                            rank = -1;
                        }
                    }
                }

                board.selectedFile = file;
                board.selectedRank = rank;
            } 
            else
            {
                board.selectedFile = -1;
                board.selectedRank = -1;
            }
        }

        if (Raylib.IsMouseButtonPressed(MouseButton.Right))
        {
            board.selectedFile = -1;
            board.selectedRank = -1;
        }
    }
}