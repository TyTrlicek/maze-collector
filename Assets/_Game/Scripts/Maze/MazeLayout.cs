using System.Collections.Generic;
using UnityEngine;

namespace MazeCollector
{
    /// <summary>
    /// A generated maze plus the cells chosen for the player start, the exit, the collectibles and the lamps.
    /// Pure data, so the same seed can be rebuilt and tested without Unity objects.
    /// </summary>
    public sealed class MazeLayout
    {
        public MazeGrid Grid { get; private set; }
        public int Seed { get; private set; }
        public int Spawn { get; private set; }
        public int Exit { get; private set; }
        public List<int> Collectibles { get; private set; }
        public List<int> Lamps { get; private set; }
        /// <summary>Where the enemy waits: well away from the spawn, but not on top of the exit.</summary>
        public int EnemyStart { get; private set; }
        /// <summary>The visual zone (0 to ZoneCount - 1) of every cell. Zones are connected regions of the maze.</summary>
        public int[] Zones { get; private set; }
        public int ZoneCount { get; private set; }

        public static MazeLayout Create(int width, int height, int seed, float loopFactor, int collectibleCount, int lampCount, int zoneCount = 4)
        {
            var grid = MazeGenerator.Generate(width, height, seed, loopFactor);
            var layout = new MazeLayout { Grid = grid, Seed = seed, Spawn = 0 };

            var fromSpawn = MazeGenerator.Distances(grid, layout.Spawn);
            layout.Exit = PickExit(grid, layout.Spawn, fromSpawn);

            var taken = new HashSet<int> { layout.Spawn, layout.Exit };

            var orbCandidates = Candidates(grid, taken);
            layout.Collectibles = MazeSpotPicker.FarthestSample(
                grid, new List<int> { layout.Spawn, layout.Exit }, orbCandidates, collectibleCount, 2f);
            foreach (int c in layout.Collectibles) taken.Add(c);

            var lampCandidates = Candidates(grid, taken);
            var seeds = new List<int>(taken);
            layout.Lamps = MazeSpotPicker.FarthestSample(grid, seeds, lampCandidates, lampCount, 6f);
            layout.EnemyStart = PickEnemyStart(grid, layout, fromSpawn);
            layout.AssignZones(zoneCount);
            return layout;
        }

        /// <summary>The exit is the cell farthest from the spawn by walking distance; dead ends win ties.</summary>
        static int PickExit(MazeGrid grid, int spawn, int[] fromSpawn)
        {
            int best = -1;
            int bestScore = -1;
            for (int i = 0; i < grid.CellCount; i++)
            {
                if (i == spawn || fromSpawn[i] < 0) continue;
                int score = fromSpawn[i] * 2 + (grid.IsDeadEnd(grid.X(i), grid.Y(i)) ? 1 : 0);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = i;
                }
            }
            return best;
        }

        /// <summary>
        /// Splits the maze into connected regions. Seeds are spread out by walking distance (the first is the
        /// spawn cell), and every cell joins the seed it can reach in the fewest steps.
        /// </summary>
        void AssignZones(int zoneCount)
        {
            zoneCount = Mathf.Clamp(zoneCount, 1, Grid.CellCount);
            ZoneCount = zoneCount;
            var all = new List<int>();
            for (int i = 0; i < Grid.CellCount; i++) all.Add(i);
            var seeds = MazeSpotPicker.FarthestSample(Grid, new List<int>(), all, zoneCount, 0f);

            var dist = new int[seeds.Count][];
            for (int z = 0; z < seeds.Count; z++) dist[z] = MazeGenerator.Distances(Grid, seeds[z]);

            Zones = new int[Grid.CellCount];
            for (int c = 0; c < Grid.CellCount; c++)
            {
                int best = 0;
                for (int z = 1; z < seeds.Count; z++)
                    if (dist[z][c] < dist[best][c]) best = z;
                Zones[c] = best;
            }
        }

        static int PickEnemyStart(MazeGrid grid, MazeLayout layout, int[] fromSpawn)
        {
            int max = 0;
            foreach (int d in fromSpawn) if (d > max) max = d;
            float want = max * 0.65f;
            int best = -1;
            float bestGap = float.MaxValue;
            for (int i = 0; i < grid.CellCount; i++)
            {
                if (i == layout.Spawn || i == layout.Exit || fromSpawn[i] < 0) continue;
                float gap = Mathf.Abs(fromSpawn[i] - want);
                if (gap < bestGap)
                {
                    bestGap = gap;
                    best = i;
                }
            }
            return best;
        }

        static List<int> Candidates(MazeGrid grid, HashSet<int> excluded)
        {
            var list = new List<int>();
            for (int i = 0; i < grid.CellCount; i++) if (!excluded.Contains(i)) list.Add(i);
            return list;
        }

        /// <summary>The first open direction of a cell, used to face the player and the exit portal.</summary>
        public Wall FirstOpenDirection(int cell)
        {
            foreach (var dir in Grid.OpenDirections(Grid.X(cell), Grid.Y(cell))) return dir;
            return Wall.North;
        }
    }
}
