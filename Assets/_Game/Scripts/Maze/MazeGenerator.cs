using System;
using System.Collections.Generic;

namespace MazeCollector
{
    /// <summary>
    /// Seeded maze generation. Uses System.Random (not UnityEngine.Random) so a seed always produces the same
    /// maze and the code can be tested outside Unity.
    /// </summary>
    public static class MazeGenerator
    {
        /// <summary>
        /// Carves a perfect maze with an iterative recursive backtracker, then optionally opens some dead ends
        /// into loops so the maze flows instead of forcing long retraces.
        /// </summary>
        public static MazeGrid Generate(int width, int height, int seed, float loopFactor = 0f)
        {
            var rng = new Random(seed);
            var grid = new MazeGrid(width, height);
            var visited = new bool[grid.CellCount];
            var stack = new Stack<int>();
            var options = new List<Wall>(4);

            visited[0] = true;
            stack.Push(0);

            while (stack.Count > 0)
            {
                int current = stack.Peek();
                int x = grid.X(current), y = grid.Y(current);

                options.Clear();
                foreach (var dir in MazeGrid.Directions)
                {
                    MazeGrid.Delta(dir, out int dx, out int dy);
                    int nx = x + dx, ny = y + dy;
                    if (grid.InBounds(nx, ny) && !visited[grid.Index(nx, ny)]) options.Add(dir);
                }

                if (options.Count == 0)
                {
                    stack.Pop();
                    continue;
                }

                var chosen = options[rng.Next(options.Count)];
                MazeGrid.Delta(chosen, out int cdx, out int cdy);
                grid.Carve(x, y, chosen);
                int next = grid.Index(x + cdx, y + cdy);
                visited[next] = true;
                stack.Push(next);
            }

            if (loopFactor > 0f) OpenLoops(grid, rng, loopFactor);
            return grid;
        }

        static void OpenLoops(MazeGrid grid, Random rng, float factor)
        {
            var closed = new List<Wall>(4);
            for (int i = 0; i < grid.CellCount; i++)
            {
                int x = grid.X(i), y = grid.Y(i);
                if (!grid.IsDeadEnd(x, y)) continue;
                if (rng.NextDouble() >= factor) continue;

                closed.Clear();
                foreach (var dir in MazeGrid.Directions)
                {
                    if (!grid.HasWall(x, y, dir)) continue;
                    MazeGrid.Delta(dir, out int dx, out int dy);
                    if (grid.InBounds(x + dx, y + dy)) closed.Add(dir);
                }
                if (closed.Count > 0) grid.Carve(x, y, closed[rng.Next(closed.Count)]);
            }
        }

        /// <summary>Breadth-first walking distance from a start cell to every cell. Unreachable cells are -1.</summary>
        public static int[] Distances(MazeGrid grid, int startIndex)
        {
            var dist = new int[grid.CellCount];
            for (int i = 0; i < dist.Length; i++) dist[i] = -1;

            var queue = new Queue<int>();
            dist[startIndex] = 0;
            queue.Enqueue(startIndex);

            while (queue.Count > 0)
            {
                int current = queue.Dequeue();
                int x = grid.X(current), y = grid.Y(current);
                foreach (var dir in MazeGrid.Directions)
                {
                    if (grid.HasWall(x, y, dir)) continue;
                    MazeGrid.Delta(dir, out int dx, out int dy);
                    int n = grid.Index(x + dx, y + dy);
                    if (dist[n] >= 0) continue;
                    dist[n] = dist[current] + 1;
                    queue.Enqueue(n);
                }
            }
            return dist;
        }
    }
}
