using System;

namespace MazeCollector
{
    /// <summary>Corridor line of sight on the grid: two cells see each other if they share a row or column with no wall between.</summary>
    public static class MazeSight
    {
        public static bool CanSee(MazeGrid grid, int from, int to, int maxCells)
        {
            if (from == to) return true;
            int fx = grid.X(from), fy = grid.Y(from), tx = grid.X(to), ty = grid.Y(to);
            if (fx != tx && fy != ty) return false;
            if (Math.Abs(fx - tx) + Math.Abs(fy - ty) > maxCells) return false;

            Wall dir = fx == tx ? (ty > fy ? Wall.North : Wall.South) : (tx > fx ? Wall.East : Wall.West);
            MazeGrid.Delta(dir, out int dx, out int dy);
            int x = fx, y = fy;
            while (x != tx || y != ty)
            {
                if (grid.HasWall(x, y, dir)) return false;
                x += dx;
                y += dy;
            }
            return true;
        }
    }

    /// <summary>Shortest-path steering on the grid.</summary>
    public static class MazeNavigator
    {
        /// <summary>The neighbouring cell one step closer to the goal, given walking distances to that goal.</summary>
        public static int NextCell(MazeGrid grid, int from, int[] distanceToGoal)
        {
            int x = grid.X(from), y = grid.Y(from);
            int best = from;
            int bestDist = distanceToGoal[from];
            foreach (var dir in MazeGrid.Directions)
            {
                if (grid.HasWall(x, y, dir)) continue;
                MazeGrid.Delta(dir, out int dx, out int dy);
                int n = grid.Index(x + dx, y + dy);
                if (distanceToGoal[n] >= 0 && distanceToGoal[n] < bestDist)
                {
                    bestDist = distanceToGoal[n];
                    best = n;
                }
            }
            return best;
        }

        public static int NextCell(MazeGrid grid, int from, int goal)
        {
            if (from == goal) return from;
            return NextCell(grid, from, MazeGenerator.Distances(grid, goal));
        }
    }
}
