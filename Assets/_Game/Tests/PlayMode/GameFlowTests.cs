using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MazeCollector.Tests
{
    /// <summary>
    /// Plays the real Main scene: starts a run, walks the player onto every collectible through the actual trigger
    /// colliders, then onto the exit, and checks the game is won.
    /// </summary>
    public class GameFlowTests
    {
        IEnumerator LoadMain()
        {
            GameManager.PendingSeed = null;
            GameManager.AutoBegin = false;
            var op = SceneManager.LoadSceneAsync("Main");
            while (!op.isDone) yield return null;
            yield return null;
            yield return null;

            // Most tests are about collecting and winning, so keep the enemy still unless a test wakes it.
            foreach (var e in Object.FindObjectsByType<Enemy>(FindObjectsSortMode.None)) e.Frozen = true;
        }

        /// <summary>Finds two cells in the same straight, open corridor, a given number of cells apart.</summary>
        static bool FindCorridor(MazeLayout layout, int length, out int a, out int b)
        {
            var g = layout.Grid;
            for (int i = 0; i < g.CellCount; i++)
            foreach (var dir in MazeGrid.Directions)
            {
                MazeGrid.Delta(dir, out int dx, out int dy);
                int x = g.X(i) + dx * length, y = g.Y(i) + dy * length;
                if (!g.InBounds(x, y)) continue;
                int j = g.Index(x, y);
                if (MazeSight.CanSee(g, i, j, length))
                {
                    a = i;
                    b = j;
                    return true;
                }
            }
            a = b = -1;
            return false;
        }

        [UnityTest]
        public IEnumerator SceneBuildsAConsistentWorld()
        {
            yield return LoadMain();

            var gm = GameManager.Instance;
            var director = Object.FindFirstObjectByType<GameDirector>();
            Assert.IsNotNull(gm);
            Assert.IsNotNull(director);
            Assert.AreEqual(director.config.collectibleCount, gm.Total, "Every collectible should have registered.");
            Assert.AreEqual(0, gm.Collected);
            Assert.AreEqual(GameState.Title, gm.State);
            Assert.IsNotNull(GameObject.FindWithTag("Player"));
        }

        [UnityTest]
        public IEnumerator CollectingEverythingAndEnteringTheExitWins()
        {
            yield return LoadMain();

            var gm = GameManager.Instance;
            gm.diveDuration = 0.1f;
            var director = Object.FindFirstObjectByType<GameDirector>();
            var player = director.Player;

            gm.BeginRun();
            yield return new WaitForSeconds(0.4f);
            Assert.AreEqual(GameState.Playing, gm.State);

            // Entering the exit too early must not win.
            var exit = Object.FindFirstObjectByType<ExitPortal>();
            player.Teleport(exit.transform.position + Vector3.up * 0.05f, 0f);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            yield return null;
            Assert.IsFalse(gm.HasWon, "The exit must stay locked until everything is collected.");

            var collectibles = Object.FindObjectsByType<Collectible>(FindObjectsSortMode.None);
            int expected = collectibles.Length;
            foreach (var c in collectibles)
            {
                player.Teleport(c.transform.position + Vector3.up * 0.05f, 0f);
                yield return new WaitForFixedUpdate();
                yield return new WaitForFixedUpdate();
                yield return null;
            }
            Assert.AreEqual(expected, gm.Collected, "Walking onto each collectible should collect it.");
            Assert.IsTrue(gm.AllCollected);

            player.Teleport(exit.transform.position + Vector3.up * 0.05f, 0f);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            yield return null;

            Assert.IsTrue(gm.HasWon, "Entering the exit with everything collected should win.");
            Assert.AreEqual(GameState.Won, gm.State);
        }

        [UnityTest]
        public IEnumerator PlayerCannotWalkThroughWalls()
        {
            yield return LoadMain();

            var gm = GameManager.Instance;
            gm.diveDuration = 0.1f;
            var director = Object.FindFirstObjectByType<GameDirector>();
            var player = director.Player;
            gm.BeginRun();
            yield return new WaitForSeconds(0.4f);

            // Stand in the spawn cell and push hard toward the nearest outer boundary for a moment.
            var start = player.transform.position;
            var cc = player.GetComponent<CharacterController>();
            for (int i = 0; i < 60; i++)
            {
                cc.Move(Vector3.left * 0.5f + Vector3.down * 0.1f);
                yield return null;
            }
            Assert.Greater(player.transform.position.x, -director.config.wallThickness,
                "The outer boundary wall should have stopped the player.");
        }

        [UnityTest]
        public IEnumerator EnemyWaitsFarFromThePlayerWhenTheRunStarts()
        {
            yield return LoadMain();
            var enemy = Object.FindFirstObjectByType<Enemy>();
            var player = Object.FindFirstObjectByType<GameDirector>().Player;
            Assert.IsNotNull(enemy, "The scene should contain an enemy.");
            Assert.AreEqual(EnemyState.Dormant, enemy.State);
            float d = Vector3.Distance(enemy.transform.position, player.transform.position);
            Assert.Greater(d, 12f, "The enemy should start well away from the player.");
        }

        [UnityTest]
        public IEnumerator EnemyChasesAPlayerItCanSee()
        {
            yield return LoadMain();
            var gm = GameManager.Instance;
            gm.diveDuration = 0.1f;
            var director = Object.FindFirstObjectByType<GameDirector>();
            var player = director.Player;
            var enemy = Object.FindFirstObjectByType<Enemy>();
            gm.BeginRun();
            yield return new WaitForSeconds(0.4f);

            Assert.IsTrue(FindCorridor(director.Layout, 4, out int a, out int b) || FindCorridor(director.Layout, 3, out a, out b), "Expected a straight corridor of three or four cells.");
            float cs = director.config.cellSize;
            var g = director.Layout.Grid;
            Vector3 Centre(int c) => new Vector3((g.X(c) + 0.5f) * cs, 0.05f, (g.Y(c) + 0.5f) * cs);

            player.Teleport(Centre(a), 0f);
            enemy.TeleportTo(Centre(b));
            enemy.Frozen = false;
            enemy.Wake();
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(EnemyState.Chase, enemy.State, "It should chase a player in plain sight.");

            float before = Vector3.Distance(enemy.transform.position, player.transform.position);
            yield return new WaitForSeconds(1.0f);
            float after = Vector3.Distance(enemy.transform.position, player.transform.position);
            Assert.Less(after, before - 1.5f, "The enemy should be closing in.");
        }

        [UnityTest]
        public IEnumerator EnemyDoesNotChaseThroughWalls()
        {
            yield return LoadMain();
            var gm = GameManager.Instance;
            gm.diveDuration = 0.1f;
            var director = Object.FindFirstObjectByType<GameDirector>();
            var player = director.Player;
            var enemy = Object.FindFirstObjectByType<Enemy>();
            gm.BeginRun();
            yield return new WaitForSeconds(0.4f);

            // Player at spawn, enemy at its far start cell: no line of sight and far outside hearing range.
            enemy.Frozen = false;
            enemy.Wake();
            yield return new WaitForSeconds(0.5f);
            Assert.AreNotEqual(EnemyState.Chase, enemy.State);
        }

        [UnityTest]
        public IEnumerator BeingCaughtEndsTheRunAndDisablesControl()
        {
            yield return LoadMain();
            var gm = GameManager.Instance;
            gm.diveDuration = 0.1f;
            var director = Object.FindFirstObjectByType<GameDirector>();
            var player = director.Player;
            var enemy = Object.FindFirstObjectByType<Enemy>();
            gm.BeginRun();
            yield return new WaitForSeconds(0.4f);

            var light = Object.FindObjectsByType<Collectible>(FindObjectsSortMode.None)[0];
            player.Teleport(light.transform.position + Vector3.up * 0.05f, 0f);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            yield return null;
            Assert.AreEqual(1, gm.Collected);

            enemy.Frozen = false;
            enemy.Wake();
            enemy.TeleportTo(player.transform.position);
            yield return new WaitForSeconds(0.5f);

            Assert.AreEqual(GameState.Dead, gm.State, "Contact with the enemy should end the run.");
            Assert.IsFalse(player.ControlEnabled, "The player must not be able to move after dying.");
            Assert.IsFalse(gm.HasWon);

            // Collecting or entering the exit after death must not count.
            var exit = Object.FindFirstObjectByType<ExitPortal>();
            player.Teleport(exit.transform.position + Vector3.up * 0.05f, 0f);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.IsFalse(gm.HasWon);
        }

        [UnityTest]
        public IEnumerator ShieldProtectsFromTheEnemyThenItRunsOut()
        {
            yield return LoadMain();
            var gm = GameManager.Instance;
            gm.diveDuration = 0.1f;
            var director = Object.FindFirstObjectByType<GameDirector>();
            var player = director.Player;
            var enemy = Object.FindFirstObjectByType<Enemy>();
            var shield = player.GetComponent<PlayerShield>();
            gm.BeginRun();
            yield return new WaitForSeconds(0.4f);

            Assert.IsTrue(shield.Use(), "The shield should be ready at the start of a run.");
            Assert.IsTrue(shield.IsActive);

            enemy.Frozen = false;
            enemy.Wake();
            enemy.TeleportTo(player.transform.position);
            yield return new WaitForSeconds(1.0f);
            Assert.AreEqual(GameState.Playing, gm.State, "The enemy must not be able to kill a shielded player.");

            yield return new WaitForSeconds(shield.duration);
            Assert.IsFalse(shield.IsActive);

            // With the shield down, an enemy that reaches the player kills them.
            enemy.TeleportTo(player.transform.position);
            yield return new WaitForSeconds(0.4f);
            Assert.AreEqual(GameState.Dead, gm.State, "Once the shield drops, contact with the enemy kills.");
        }

        [UnityTest]
        public IEnumerator ShieldNudgesTheEnemyBackFromThePlayer()
        {
            yield return LoadMain();
            var gm = GameManager.Instance;
            gm.diveDuration = 0.1f;
            var player = Object.FindFirstObjectByType<GameDirector>().Player;
            var enemy = Object.FindFirstObjectByType<Enemy>();
            var shield = player.GetComponent<PlayerShield>();
            gm.BeginRun();
            yield return new WaitForSeconds(0.4f);

            shield.Use();
            enemy.Frozen = false;
            enemy.Wake();
            enemy.TeleportTo(player.transform.position);
            yield return new WaitForSeconds(0.2f);
            Assert.AreEqual(EnemyState.Recoil, enemy.State, "Contact with a raised shield should send the enemy backing away.");

            yield return new WaitForSeconds(0.5f);
            float d = Vector3.Distance(enemy.transform.position, player.transform.position);
            Assert.Greater(d, 1.8f, "The enemy should have been pushed out of the shield.");
            Assert.AreEqual(GameState.Playing, gm.State);
        }

        [UnityTest]
        public IEnumerator ShieldRechargesBeforeItCanBeUsedAgain()
        {
            yield return LoadMain();
            var gm = GameManager.Instance;
            gm.diveDuration = 0.1f;
            var player = Object.FindFirstObjectByType<GameDirector>().Player;
            var shield = player.GetComponent<PlayerShield>();
            gm.BeginRun();
            yield return new WaitForSeconds(0.4f);

            Assert.IsTrue(shield.Use());
            Assert.IsFalse(shield.Use(), "It cannot be raised twice at once.");
            yield return new WaitForSeconds(shield.duration + 0.3f);
            Assert.AreEqual(AbilityState.Recharging, shield.Timer.State);
            Assert.IsFalse(shield.Use(), "It must recharge first.");
            Assert.Greater(shield.Timer.SecondsUntilReady, 15f);
        }

        [UnityTest]
        public IEnumerator TheGameHasFourLights()
        {
            yield return LoadMain();
            Assert.AreEqual(4, GameManager.Instance.Total);
        }

        [UnityTest]
        public IEnumerator StaminaStartsFull()
        {
            yield return LoadMain();
            var player = Object.FindFirstObjectByType<GameDirector>().Player;
            Assert.AreEqual(1f, player.Stamina, 0.001f);
        }
    }
}
