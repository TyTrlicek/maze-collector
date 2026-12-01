using System.Collections.Generic;

namespace MazeCollector
{
    public static class MazeSpotPicker
    {
        /// <summary>
        /// Greedy farthest-point sampling by walking distance. Each pick maximises its distance to everything
        /// already chosen (the seeds plus earlier picks), so the result spreads through the whole maze.
        /// Dead ends get a flat score bonus. Ties go to the lowest cell index, which keeps the result deterministic.
        /// </summary>
        public static List<int> FarthestSample(MazeGrid grid, IList<int> seeds, IList<int> candidates, int count, float deadEndBonus)
        {
            const int Unset = int.MaxValue / 2;
            var minDist = new int[grid.CellCount];
            for (int i = 0; i < minDist.Length; i++) minDist[i] = Unset;

            foreach (int seed in seeds) Relax(grid, seed, minDist);

            var chosen = new List<int>();
            var used = new HashSet<int>();

            for (int n = 0; n < count && n < candidates.Count; n++)
            {
                int best = -1;
                float bestScore = float.NegativeInfinity;
                foreach (int cell in candidates)
                {
                    if (used.Contains(cell)) continue;
                    float score = minDist[cell];
                    if (grid.IsDeadEnd(grid.X(cell), grid.Y(cell))) score += deadEndBonus;
                    if (score > bestScore || (score == bestScore && cell < best))
                    {
                        bestScore = score;
                        best = cell;
                    }
                }
                if (best < 0) break;

                chosen.Add(best);
                used.Add(best);
                Relax(grid, best, minDist);
            }
            return chosen;
        }

        static void Relax(MazeGrid grid, int source, int[] minDist)
        {
            var dist = MazeGenerator.Distances(grid, source);
            for (int i = 0; i < dist.Length; i++)
                if (dist[i] >= 0 && dist[i] < minDist[i]) minDist[i] = dist[i];
        }
    }
}
