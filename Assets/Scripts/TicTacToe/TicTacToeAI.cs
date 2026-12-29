using System.Collections.Generic;
using UnityEngine;

namespace TicTacToe
{
    /// <summary>
    /// Smart Tic-Tac-Toe AI supporting Classic (exact Minimax) and Infinite 3-Mark (FIFO-aware Minimax)
    /// across Easy, Medium, and Unbeatable difficulties.
    /// </summary>
    public static class TicTacToeAI
    {
        public static int ChooseMove(TicTacToeBoard board, TttMark aiMark, TttDifficulty difficulty)
        {
            var open = board.GetOpenCells();
            if (open.Count == 0) return -1;
            if (open.Count == 1) return open[0];

            // Immediate win / block helper
            int winMove = FindImmediateWin(board, aiMark);
            int blockMove = FindImmediateWin(board, TicTacToeBoard.OpponentOf(aiMark));

            if (difficulty == TttDifficulty.Easy)
            {
                if (winMove >= 0 && Random.value < 0.45f) return winMove;
                if (blockMove >= 0 && Random.value < 0.35f) return blockMove;
                return open[Random.Range(0, open.Count)];
            }

            if (difficulty == TttDifficulty.Medium)
            {
                if (winMove >= 0) return winMove;
                if (blockMove >= 0) return blockMove;
                if (Random.value < 0.35f) return open[Random.Range(0, open.Count)];
            }

            if (winMove >= 0) return winMove;

            int maxDepth = board.RuleMode == TttRuleMode.Classic ? 9 : 6;
            int bestScore = int.MinValue;
            var bestMoves = new List<int>(open.Count);

            foreach (int cell in open)
            {
                var next = board.Clone();
                var res = next.ApplyMove(cell, aiMark);
                int score = res.Winner == aiMark
                    ? 1000
                    : Minimax(next, TicTacToeBoard.OpponentOf(aiMark), aiMark, 1, maxDepth, int.MinValue, int.MaxValue);

                if (score > bestScore)
                {
                    bestScore = score;
                    bestMoves.Clear();
                    bestMoves.Add(cell);
                }
                else if (score == bestScore)
                {
                    bestMoves.Add(cell);
                }
            }

            return bestMoves.Count > 0 ? bestMoves[Random.Range(0, bestMoves.Count)] : open[0];
        }

        private static int FindImmediateWin(TicTacToeBoard board, TttMark mark)
        {
            var open = board.GetOpenCells();
            foreach (int cell in open)
            {
                var copy = board.Clone();
                var res = copy.ApplyMove(cell, mark);
                if (res.Winner == mark) return cell;
            }
            return -1;
        }

        private static int Minimax(
            TicTacToeBoard board,
            TttMark currentTurn,
            TttMark aiMark,
            int depth,
            int maxDepth,
            int alpha,
            int beta)
        {
            board.FindWinLine(out TttMark winner);
            if (winner == aiMark) return 100 - depth;
            if (winner != TttMark.None) return depth - 100;
            if (board.RuleMode == TttRuleMode.Classic && board.IsFull()) return 0;
            if (depth >= maxDepth) return EvaluateHeuristic(board, aiMark);

            bool maximizing = currentTurn == aiMark;
            var open = board.GetOpenCells();
            if (open.Count == 0) return 0;

            if (maximizing)
            {
                int best = int.MinValue;
                foreach (int cell in open)
                {
                    var next = board.Clone();
                    next.ApplyMove(cell, currentTurn);
                    int val = Minimax(next, TicTacToeBoard.OpponentOf(currentTurn), aiMark, depth + 1, maxDepth, alpha, beta);
                    if (val > best) best = val;
                    if (best > alpha) alpha = best;
                    if (beta <= alpha) break;
                }
                return best;
            }
            else
            {
                int best = int.MaxValue;
                foreach (int cell in open)
                {
                    var next = board.Clone();
                    next.ApplyMove(cell, currentTurn);
                    int val = Minimax(next, TicTacToeBoard.OpponentOf(currentTurn), aiMark, depth + 1, maxDepth, alpha, beta);
                    if (val < best) best = val;
                    if (best < beta) beta = best;
                    if (beta <= alpha) break;
                }
                return best;
            }
        }

        private static int EvaluateHeuristic(TicTacToeBoard board, TttMark aiMark)
        {
            TttMark opp = TicTacToeBoard.OpponentOf(aiMark);
            int score = 0;

            // Favor center control
            if (board.Cells[4] == aiMark) score += 3;
            else if (board.Cells[4] == opp) score -= 3;

            int aiExpiring = board.PeekExpiringCell(aiMark);
            int oppExpiring = board.PeekExpiringCell(opp);

            for (int i = 0; i < 8; i++)
            {
                int aiCount = 0;
                int oppCount = 0;
                for (int j = 0; j < 3; j++)
                {
                    int idx = TicTacToeBoard.WinLines[i, j];
                    if (board.Cells[idx] == aiMark && idx != aiExpiring) aiCount++;
                    else if (board.Cells[idx] == opp && idx != oppExpiring) oppCount++;
                }

                if (aiCount > 0 && oppCount == 0) score += aiCount == 2 ? 12 : 2;
                else if (oppCount > 0 && aiCount == 0) score -= oppCount == 2 ? 12 : 2;
            }

            return score;
        }
    }
}
