using System.Collections.Generic;

namespace TicTacToe
{
    public enum TttMark
    {
        None = 0,
        X = 1,
        O = 2
    }

    public enum TttRuleMode
    {
        Classic = 0,
        Infinite = 1 // Max 3 marks per player; oldest expires on 4th placement (zero draws!)
    }

    public enum TttDifficulty
    {
        Easy = 0,
        Medium = 1,
        Unbeatable = 2
    }

    public enum TttGameState
    {
        Playing = 0,
        Paused = 1,
        Ended = 2
    }

    public enum TttSeriesFormat
    {
        FreePlay = 0,
        BestOf3 = 3, // First to 2 wins
        BestOf5 = 5  // First to 3 wins
    }

    public struct TttMoveResult
    {
        public bool Valid;
        public int PlacedCell;
        public TttMark Mark;
        public int ExpiredCell; // -1 if none removed
        public TttMark Winner;
        public int WinLineIndex; // -1 if no win
        public bool IsDraw;
    }

    /// <summary>
    /// Pure C# Tic-Tac-Toe rule engine supporting both Classic 3x3 and Infinite (3-Mark FIFO) modes.
    /// Zero Unity or other-game dependencies so AI Minimax and networking can run deterministically.
    /// </summary>
    public class TicTacToeBoard
    {
        public static readonly int[,] WinLines =
        {
            { 0, 1, 2 }, { 3, 4, 5 }, { 6, 7, 8 }, // rows
            { 0, 3, 6 }, { 1, 4, 7 }, { 2, 5, 8 }, // cols
            { 0, 4, 8 }, { 2, 4, 6 }               // diagonals
        };

        public const int MaxMarksInInfinite = 3;

        public readonly TttMark[] Cells = new TttMark[9];
        public readonly List<int> XQueue = new List<int>(4);
        public readonly List<int> OQueue = new List<int>(4);
        public TttRuleMode RuleMode;

        public TicTacToeBoard(TttRuleMode mode = TttRuleMode.Classic)
        {
            RuleMode = mode;
        }

        public void Reset(TttRuleMode mode)
        {
            RuleMode = mode;
            for (int i = 0; i < 9; i++) Cells[i] = TttMark.None;
            XQueue.Clear();
            OQueue.Clear();
        }

        public TicTacToeBoard Clone()
        {
            var copy = new TicTacToeBoard(RuleMode);
            for (int i = 0; i < 9; i++) copy.Cells[i] = Cells[i];
            copy.XQueue.AddRange(XQueue);
            copy.OQueue.AddRange(OQueue);
            return copy;
        }

        public List<int> GetQueue(TttMark mark) => mark == TttMark.X ? XQueue : OQueue;

        public static TttMark OpponentOf(TttMark mark) => mark == TttMark.X ? TttMark.O : TttMark.X;

        public bool IsCellEmpty(int index) => index >= 0 && index < 9 && Cells[index] == TttMark.None;

        /// <summary>
        /// In Infinite mode, returns the cell index that will expire on the player's next move (or -1).
        /// </summary>
        public int PeekExpiringCell(TttMark mark)
        {
            if (RuleMode != TttRuleMode.Infinite || mark == TttMark.None) return -1;
            var q = GetQueue(mark);
            return q.Count >= MaxMarksInInfinite ? q[0] : -1;
        }

        public List<int> GetOpenCells()
        {
            var open = new List<int>(9);
            for (int i = 0; i < 9; i++)
            {
                if (Cells[i] == TttMark.None) open.Add(i);
            }
            return open;
        }

        public TttMoveResult ApplyMove(int cellIndex, TttMark mark)
        {
            var res = new TttMoveResult
            {
                Valid = false,
                PlacedCell = cellIndex,
                Mark = mark,
                ExpiredCell = -1,
                Winner = TttMark.None,
                WinLineIndex = -1,
                IsDraw = false
            };

            if (mark == TttMark.None || !IsCellEmpty(cellIndex)) return res;

            res.Valid = true;
            var q = GetQueue(mark);

            // In Infinite mode, oldest mark disappears before placing the 4th mark
            if (RuleMode == TttRuleMode.Infinite && q.Count >= MaxMarksInInfinite)
            {
                int oldCell = q[0];
                q.RemoveAt(0);
                Cells[oldCell] = TttMark.None;
                res.ExpiredCell = oldCell;
            }

            Cells[cellIndex] = mark;
            q.Add(cellIndex);

            res.WinLineIndex = FindWinLine(out TttMark winner);
            res.Winner = winner;
            res.IsDraw = winner == TttMark.None && RuleMode == TttRuleMode.Classic && IsFull();
            return res;
        }

        public bool IsFull()
        {
            for (int i = 0; i < 9; i++)
            {
                if (Cells[i] == TttMark.None) return false;
            }
            return true;
        }

        public int FindWinLine(out TttMark winner)
        {
            for (int i = 0; i < 8; i++)
            {
                int a = WinLines[i, 0];
                int b = WinLines[i, 1];
                int c = WinLines[i, 2];
                TttMark m = Cells[a];
                if (m != TttMark.None && Cells[b] == m && Cells[c] == m)
                {
                    winner = m;
                    return i;
                }
            }
            winner = TttMark.None;
            return -1;
        }

        public string PackState()
        {
            // Format: 9 cell digits + '|' + xQueue digits + '|' + oQueue digits
            var chars = new char[9];
            for (int i = 0; i < 9; i++) chars[i] = (char)('0' + (int)Cells[i]);
            string xq = string.Empty;
            for (int i = 0; i < XQueue.Count; i++) xq += (char)('0' + XQueue[i]);
            string oq = string.Empty;
            for (int i = 0; i < OQueue.Count; i++) oq += (char)('0' + OQueue[i]);
            return $"{new string(chars)}|{xq}|{oq}";
        }

        public void UnpackState(string packed)
        {
            for (int i = 0; i < 9; i++) Cells[i] = TttMark.None;
            XQueue.Clear();
            OQueue.Clear();
            if (string.IsNullOrEmpty(packed)) return;

            var parts = packed.Split('|');
            if (parts.Length >= 1 && parts[0].Length >= 9)
            {
                for (int i = 0; i < 9; i++)
                {
                    int v = parts[0][i] - '0';
                    Cells[i] = (v == 1) ? TttMark.X : (v == 2 ? TttMark.O : TttMark.None);
                }
            }
            if (parts.Length >= 2)
            {
                foreach (char ch in parts[1])
                {
                    int idx = ch - '0';
                    if (idx >= 0 && idx < 9) XQueue.Add(idx);
                }
            }
            if (parts.Length >= 3)
            {
                foreach (char ch in parts[2])
                {
                    int idx = ch - '0';
                    if (idx >= 0 && idx < 9) OQueue.Add(idx);
                }
            }
        }
    }
}
