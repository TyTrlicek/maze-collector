using System.Linq;
using NUnit.Framework;

namespace MazeCollector.Tests
{
    public class MazeGeneratorTests
    {
        [TestCase(12, 12, 1)]
        [TestCase(12, 12, 20261207)]
        [TestCase(5, 9, 77)]
        [TestCase(20, 6, 123456)]
        public void EveryCellIsReachable(int w, int h, int seed)
        {
            var grid = MazeGenerator.Generate(w, h, seed);
            var dist = MazeGenerator.Distances(grid, 0);
            Assert.That(dist.All(d => d >= 0), "Some cell cannot be reached from the start.");
        }

        [TestCase(12, 12, 1)]
        [TestCase(7, 7, 99)]
        public void PerfectMazeHasExactlyCellsMinusOnePassages(int w, int h, int seed)
        {
            var grid = MazeGenerator.Generate(w, h, seed, 0f);
            Assert.AreEqual(w * h - 1, grid.PassageCount());
        }

        [Test]
        public void LoopsAddPassagesButKeepEverythingConnected()
        {
            var perfect = MazeGenerator.Generate(12, 12, 5, 0f);
            var looped = MazeGenerator.Generate(12, 12, 5, 1f);
            Assert.Greater(looped.PassageCount(), perfect.PassageCount());
            Assert.That(MazeGenerator.Distances(looped, 0).All(d => d >= 0));
        }

        [Test]
        public void OuterBoundaryStaysClosed()
        {
            var grid = MazeGenerator.Generate(12, 12, 42, 1f);
            for (int x = 0; x < grid.Width; x++)
            {
                Assert.That(grid.HasWall(x, 0, Wall.South));
                Assert.That(grid.HasWall(x, grid.Height - 1, Wall.North));
            }
            for (int y = 0; y < grid.Height; y++)
            {
                Assert.That(grid.HasWall(0, y, Wall.West));
                Assert.That(grid.HasWall(grid.Width - 1, y, Wall.East));
            }
        }

        [Test]
        public void WallsAreConsistentBetweenNeighbours()
        {
            var grid = MazeGenerator.Generate(10, 10, 3, 0.5f);
            for (int y = 0; y < grid.Height; y++)
            for (int x = 0; x < grid.Width; x++)
            {
                if (x + 1 < grid.Width)
                    Assert.AreEqual(grid.HasWall(x, y, Wall.East), grid.HasWall(x + 1, y, Wall.West));
                if (y + 1 < grid.Height)
                    Assert.AreEqual(grid.HasWall(x, y, Wall.North), grid.HasWall(x, y + 1, Wall.South));
            }
        }

        [Test]
        public void SameSeedGivesSameMaze()
        {
            var a = MazeGenerator.Generate(12, 12, 9, 0.2f);
            var b = MazeGenerator.Generate(12, 12, 9, 0.2f);
            Assert.AreEqual(Signature(a), Signature(b));
        }

        [Test]
        public void DifferentSeedsGiveDifferentMazes()
        {
            var a = MazeGenerator.Generate(12, 12, 9);
            var b = MazeGenerator.Generate(12, 12, 10);
            Assert.AreNotEqual(Signature(a), Signature(b));
        }

        [Test]
        public void CarvingTheBoundaryIsRefused()
        {
            var grid = new MazeGrid(4, 4);
            Assert.Throws<System.ArgumentException>(() => grid.Carve(0, 0, Wall.West));
        }

        static string Signature(MazeGrid g)
        {
            var sb = new System.Text.StringBuilder();
            for (int y = 0; y < g.Height; y++)
            for (int x = 0; x < g.Width; x++)
                foreach (var d in MazeGrid.Directions) sb.Append(g.HasWall(x, y, d) ? '1' : '0');
            return sb.ToString();
        }
    }

    public class MazeLayoutTests
    {
        const int Seed = 20261207;

        [Test]
        public void ExitIsTheFarthestCellFromSpawn()
        {
            var layout = MazeLayout.Create(12, 12, Seed, 0.12f, 8, 10);
            var dist = MazeGenerator.Distances(layout.Grid, layout.Spawn);
            Assert.AreEqual(dist.Max(), dist[layout.Exit]);
        }

        [Test]
        public void CollectiblesAreUniqueAndAvoidSpawnAndExit()
        {
            var layout = MazeLayout.Create(12, 12, Seed, 0.12f, 8, 10);
            Assert.AreEqual(8, layout.Collectibles.Count);
            Assert.AreEqual(layout.Collectibles.Count, layout.Collectibles.Distinct().Count());
            CollectionAssert.DoesNotContain(layout.Collectibles, layout.Spawn);
            CollectionAssert.DoesNotContain(layout.Collectibles, layout.Exit);
        }

        [Test]
        public void LampsDoNotShareCellsWithOtherSpots()
        {
            var layout = MazeLayout.Create(12, 12, Seed, 0.12f, 8, 10);
            Assert.AreEqual(10, layout.Lamps.Count);
            var others = layout.Collectibles.Concat(new[] { layout.Spawn, layout.Exit }).ToList();
            Assert.That(layout.Lamps.Intersect(others).Any(), Is.False);
            Assert.AreEqual(layout.Lamps.Count, layout.Lamps.Distinct().Count());
        }

        [Test]
        public void CollectiblesAreSpreadOut()
        {
            var layout = MazeLayout.Create(12, 12, Seed, 0.12f, 8, 10);
            // No two orbs should be neighbours.
            foreach (int a in layout.Collectibles)
            {
                var d = MazeGenerator.Distances(layout.Grid, a);
                foreach (int b in layout.Collectibles)
                    if (a != b) Assert.GreaterOrEqual(d[b], 3, "Two collectibles are too close together.");
            }
        }

        [Test]
        public void SameSeedGivesSameLayout()
        {
            var a = MazeLayout.Create(12, 12, 31, 0.12f, 8, 10);
            var b = MazeLayout.Create(12, 12, 31, 0.12f, 8, 10);
            Assert.AreEqual(a.Exit, b.Exit);
            CollectionAssert.AreEqual(a.Collectibles, b.Collectibles);
            CollectionAssert.AreEqual(a.Lamps, b.Lamps);
        }

        [Test]
        public void FirstOpenDirectionPointsThroughAnOpening()
        {
            var layout = MazeLayout.Create(12, 12, Seed, 0.12f, 8, 10);
            var dir = layout.FirstOpenDirection(layout.Exit);
            Assert.That(layout.Grid.HasWall(layout.Grid.X(layout.Exit), layout.Grid.Y(layout.Exit), dir), Is.False);
        }
    }

    public class GameProgressTests
    {
        [Test]
        public void CannotWinBeforeAnythingIsRegistered()
        {
            var p = new GameProgress();
            Assert.IsFalse(p.AllCollected);
            Assert.IsFalse(p.TryWin());
        }

        [Test]
        public void CannotWinWhileItemsRemain()
        {
            var p = new GameProgress();
            p.Register(); p.Register();
            p.Collect();
            Assert.IsFalse(p.TryWin());
            Assert.IsFalse(p.HasWon);
        }

        [Test]
        public void WinsOnceWhenEverythingIsCollected()
        {
            var p = new GameProgress();
            int wins = 0;
            p.Won += () => wins++;
            p.Register(); p.Register();
            p.Collect(); p.Collect();
            Assert.IsTrue(p.TryWin());
            Assert.IsFalse(p.TryWin());
            Assert.AreEqual(1, wins);
        }

        [Test]
        public void CountChangedReportsCollectedAndTotal()
        {
            var p = new GameProgress();
            (int, int) last = (-1, -1);
            p.CountChanged += (c, t) => last = (c, t);
            p.Register(); p.Register(); p.Register();
            p.Collect();
            Assert.AreEqual((1, 3), last);
        }

        [Test]
        public void CollectingMoreThanTheTotalIsIgnored()
        {
            var p = new GameProgress();
            p.Register();
            p.Collect(); p.Collect(); p.Collect();
            Assert.AreEqual(1, p.Collected);
        }
    }
}

namespace MazeCollector.Tests
{
    public class EnemyLogicTests
    {
        [Test]
        public void SightWorksAlongAnOpenStraightCorridor()
        {
            var grid = new MazeGrid(5, 1);
            for (int x = 0; x < 4; x++) grid.Carve(x, 0, Wall.East);
            Assert.IsTrue(MazeSight.CanSee(grid, grid.Index(0, 0), grid.Index(4, 0), 8));
            Assert.IsFalse(MazeSight.CanSee(grid, grid.Index(0, 0), grid.Index(4, 0), 3), "Out of range.");
        }

        [Test]
        public void WallsBlockSight()
        {
            var grid = new MazeGrid(5, 1);
            grid.Carve(0, 0, Wall.East);
            grid.Carve(1, 0, Wall.East);
            grid.Carve(3, 0, Wall.East); // wall left standing between x = 2 and x = 3
            Assert.IsFalse(MazeSight.CanSee(grid, grid.Index(0, 0), grid.Index(4, 0), 8));
        }

        [Test]
        public void NoSightAroundCorners()
        {
            var grid = new MazeGrid(3, 3);
            grid.Carve(0, 0, Wall.East);
            grid.Carve(1, 0, Wall.North);
            Assert.IsFalse(MazeSight.CanSee(grid, grid.Index(0, 0), grid.Index(1, 1), 8));
        }

        [Test]
        public void NavigatorWalksTheShortestPathToTheGoal()
        {
            var grid = MazeGenerator.Generate(12, 12, 2026, 0.12f);
            int goal = grid.Index(11, 11);
            var dist = MazeGenerator.Distances(grid, goal);
            int cell = 0;
            int steps = 0;
            while (cell != goal && steps < 1000)
            {
                int next = MazeNavigator.NextCell(grid, cell, dist);
                Assert.AreEqual(dist[cell] - 1, dist[next], "Each step must get one closer.");
                cell = next;
                steps++;
            }
            Assert.AreEqual(goal, cell);
            Assert.AreEqual(dist[0], steps);
        }

        [Test]
        public void EnemyStartsFarFromSpawnButNotAtSpawnOrExit()
        {
            var layout = MazeLayout.Create(12, 12, 20261207, 0.12f, 8, 10);
            Assert.AreNotEqual(layout.Spawn, layout.EnemyStart);
            Assert.AreNotEqual(layout.Exit, layout.EnemyStart);
            var dist = MazeGenerator.Distances(layout.Grid, layout.Spawn);
            int max = 0;
            foreach (int d in dist) if (d > max) max = d;
            Assert.GreaterOrEqual(dist[layout.EnemyStart], max / 2, "The enemy should not start next to the player.");
        }
    }
}

namespace MazeCollector.Tests
{
    public class ZoneTests
    {
        [TestCase(8, 8, 20261207, 4)]
        [TestCase(8, 8, 5, 4)]
        [TestCase(12, 12, 77, 4)]
        [TestCase(6, 6, 9, 3)]
        public void EveryZoneIsUsedAndHasACell(int w, int h, int seed, int zones)
        {
            var layout = MazeLayout.Create(w, h, seed, 0.12f, 4, 8, zones);
            Assert.AreEqual(zones, layout.ZoneCount);
            var counts = new int[zones];
            foreach (int z in layout.Zones) counts[z]++;
            for (int z = 0; z < zones; z++) Assert.Greater(counts[z], 0, "Zone " + z + " is empty.");
        }

        [Test]
        public void TheSpawnCellIsInZoneZero()
        {
            var layout = MazeLayout.Create(8, 8, 20261207, 0.12f, 4, 8, 4);
            Assert.AreEqual(0, layout.Zones[layout.Spawn]);
        }

        [TestCase(20261207)]
        [TestCase(11)]
        [TestCase(4242)]
        public void EveryZoneIsOneConnectedRegion(int seed)
        {
            var layout = MazeLayout.Create(8, 8, seed, 0.12f, 4, 8, 4);
            var g = layout.Grid;
            for (int z = 0; z < layout.ZoneCount; z++)
            {
                int start = System.Array.IndexOf(layout.Zones, z);
                var seen = new System.Collections.Generic.HashSet<int> { start };
                var queue = new System.Collections.Generic.Queue<int>();
                queue.Enqueue(start);
                while (queue.Count > 0)
                {
                    int c = queue.Dequeue();
                    foreach (var dir in g.OpenDirections(g.X(c), g.Y(c)))
                    {
                        MazeGrid.Delta(dir, out int dx, out int dy);
                        int n = g.Index(g.X(c) + dx, g.Y(c) + dy);
                        if (layout.Zones[n] == z && seen.Add(n)) queue.Enqueue(n);
                    }
                }
                int total = 0;
                foreach (int zz in layout.Zones) if (zz == z) total++;
                Assert.AreEqual(total, seen.Count, "Zone " + z + " is split into separate pieces.");
            }
        }

        [Test]
        public void ZonesAreDeterministic()
        {
            var a = MazeLayout.Create(8, 8, 99, 0.12f, 4, 8, 4);
            var b = MazeLayout.Create(8, 8, 99, 0.12f, 4, 8, 4);
            CollectionAssert.AreEqual(a.Zones, b.Zones);
        }
    }
}

namespace MazeCollector.Tests
{
    public class AbilityTimerTests
    {
        [Test]
        public void StartsReadyWithAFullCharge()
        {
            var a = new AbilityTimer(3f, 20f);
            Assert.IsTrue(a.IsReady);
            Assert.AreEqual(1f, a.Charge, 0.0001f);
        }

        [Test]
        public void ActivatingRunsForTheDurationThenRecharges()
        {
            var a = new AbilityTimer(3f, 20f);
            Assert.IsTrue(a.TryActivate());
            Assert.IsTrue(a.IsActive);
            a.Tick(2.9f);
            Assert.IsTrue(a.IsActive);
            a.Tick(0.2f);
            Assert.AreEqual(AbilityState.Recharging, a.State);
        }

        [Test]
        public void CannotBeUsedWhileActiveOrRecharging()
        {
            var a = new AbilityTimer(3f, 20f);
            a.TryActivate();
            Assert.IsFalse(a.TryActivate(), "Already active.");
            a.Tick(3.1f);
            Assert.IsFalse(a.TryActivate(), "Still recharging.");
            a.Tick(19.0f);
            Assert.IsFalse(a.TryActivate(), "One second of cooldown left.");
            a.Tick(1.5f);
            Assert.IsTrue(a.IsReady);
            Assert.IsTrue(a.TryActivate());
        }

        [Test]
        public void RechargeStartsWhenTheEffectEnds()
        {
            var a = new AbilityTimer(3f, 20f);
            a.TryActivate();
            a.Tick(3f);
            Assert.AreEqual(AbilityState.Recharging, a.State);
            Assert.AreEqual(20f, a.SecondsUntilReady, 0.01f);
        }

        [Test]
        public void ChargeDrainsWhileActiveAndRefillsWhileRecharging()
        {
            var a = new AbilityTimer(4f, 10f);
            a.TryActivate();
            a.Tick(1f);
            Assert.AreEqual(0.75f, a.Charge, 0.001f);
            a.Tick(3f);
            Assert.AreEqual(0f, a.Charge, 0.001f);
            a.Tick(5f);
            Assert.AreEqual(0.5f, a.Charge, 0.001f);
        }

        [Test]
        public void RaisesEventsInOrder()
        {
            var a = new AbilityTimer(1f, 2f);
            var log = new System.Collections.Generic.List<string>();
            a.Activated += () => log.Add("on");
            a.Ended += () => log.Add("off");
            a.BecameReady += () => log.Add("ready");
            a.TryActivate();
            a.Tick(1.1f);
            a.Tick(2.1f);
            CollectionAssert.AreEqual(new[] { "on", "off", "ready" }, log);
        }
    }
}
