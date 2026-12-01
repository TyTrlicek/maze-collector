using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MazeCollector.Tests
{
    /// <summary>
    /// Renders a set of reference frames from the real Main scene to PNG files so the look can be reviewed without
    /// opening the editor. Output goes to the folder in MC_SHOTS_DIR, or Screenshots/ inside the project.
    /// </summary>
    [Category("Visual")]
    public class VisualCaptureTests
    {
        const int W = 1920, H = 1080;

        static string OutDir
        {
            get
            {
                string dir = System.Environment.GetEnvironmentVariable("MC_SHOTS_DIR");
                if (string.IsNullOrEmpty(dir)) dir = Path.Combine(Application.dataPath, "..", "Screenshots");
                Directory.CreateDirectory(dir);
                return dir;
            }
        }

        static void Shoot(Camera cam, string name)
        {
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(OutDir, name + ".png"), tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = prev;
            Object.Destroy(rt);
            Object.Destroy(tex);
        }

        static IEnumerator Settle(int frames = 4)
        {
            for (int i = 0; i < frames; i++) yield return null;
        }

        static void Face(FirstPersonController player, Vector3 from, Vector3 target)
        {
            var eye = from + Vector3.up * player.eyeHeight;
            var d = target - eye;
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
            player.Teleport(from, yaw, pitch);
        }

        [UnityTest]
        public IEnumerator CaptureReferenceFrames()
        {
            GameManager.PendingSeed = null;
            GameManager.AutoBegin = false;
            var op = SceneManager.LoadSceneAsync("Main");
            while (!op.isDone) yield return null;
            yield return Settle();

            var gm = GameManager.Instance;
            var director = Object.FindFirstObjectByType<GameDirector>();
            var ui = Object.FindFirstObjectByType<UiRoot>();
            var player = director.Player;
            var cam = player.GetComponentInChildren<Camera>();
            ui.AttachToCamera(cam);
            yield return Settle(20);

            // Title: orbit view with the title screen up.
            Shoot(cam, "01_title");

            // Gameplay.
            gm.diveDuration = 0.1f;
            var enemy = Object.FindFirstObjectByType<Enemy>();
            if (enemy != null) enemy.Frozen = true;   // it would wake mid-capture; it is posed by hand below
            gm.BeginRun();
            yield return new WaitForSeconds(1.2f);
            var rig = player.GetComponentInChildren<CameraRig>();
            rig.SnapToTarget();

            Shoot(cam, "02_spawn");

            // Look at the first collectible from a few metres away.
            var orb = Object.FindObjectsByType<Collectible>(FindObjectsSortMode.None)[0];
            var orbPos = orb.transform.position;
            var layout = director.Layout;
            var grid = layout.Grid;
            float cs = director.config.cellSize;

            Vector3 StandNear(Vector3 target, float back)
            {
                // Choose the open direction from the target cell that has the longest clear run behind it.
                int cell = grid.Index(Mathf.FloorToInt(target.x / cs), Mathf.FloorToInt(target.z / cs));
                foreach (var dir in grid.OpenDirections(grid.X(cell), grid.Y(cell)))
                {
                    MazeGrid.Delta(dir, out int dx, out int dy);
                    return target + new Vector3(dx, 0f, dy) * back;
                }
                return target + Vector3.back * back;
            }

            var orbStand = StandNear(new Vector3(orbPos.x, 0.05f, orbPos.z), 2.6f);
            Face(player, orbStand, orbPos);
            yield return Settle();
            Shoot(cam, "03_orb");

            // A lamp.
            var lamp = Object.FindFirstObjectByType<Lamp>();
            var lampPos = lamp.transform.position;
            var lampStand = StandNear(new Vector3(lampPos.x, 0.05f, lampPos.z), 3.0f);
            Face(player, lampStand, lampPos + Vector3.up);
            yield return Settle();
            Shoot(cam, "04_lamp");

            // Exit, locked.
            var exit = Object.FindFirstObjectByType<ExitPortal>();
            var exitPos = exit.transform.position;
            var exitStand = exitPos + exit.transform.forward * 3.4f;
            exitStand.y = 0.05f;
            Face(player, exitStand, exitPos + Vector3.up * 1.2f);
            yield return Settle();
            Shoot(cam, "05_exit_locked");

            // Collect everything with the real triggers, then show the open gate.
            var all = Object.FindObjectsByType<Collectible>(FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                player.Teleport(all[i].transform.position + Vector3.up * 0.05f, 0f);
                yield return new WaitForFixedUpdate();
                yield return new WaitForFixedUpdate();
                yield return null;
            }
            Face(player, exitStand, exitPos + Vector3.up * 1.2f);
            yield return new WaitForSeconds(2.2f);
            Shoot(cam, "06_exit_open");

            // From farther away, to see the beam over the walls.
            var far = exitPos + exit.transform.forward * 7.5f;
            far.y = 0.05f;
            Face(player, far, exitPos + Vector3.up * 9f);
            yield return Settle();
            Shoot(cam, "07_beam");
            var bm = exit.GetComponentsInChildren<MeshRenderer>()[2];
            Debug.Log("BEAM MAT intensity=" + bm.sharedMaterial.GetFloat("_Intensity") + " tex=" + bm.sharedMaterial.GetTexture("_MainTex") + " queue=" + bm.sharedMaterial.renderQueue);
            var mpb = new MaterialPropertyBlock();
            bm.GetPropertyBlock(mpb);
            Debug.Log("BEAM MPB tint=" + mpb.GetColor("_Tint"));
            // Close, looking straight up the beam.
            var below = exitPos + exit.transform.forward * 1.6f;
            below.y = 0.05f;
            Face(player, below, exitPos + Vector3.up * 12f);
            yield return Settle();
            Shoot(cam, "07b_beam_close");
            foreach (var r in exit.GetComponentsInChildren<MeshRenderer>())
                Debug.Log("PORTAL RENDERER " + r.name + " enabled=" + r.enabled + " visible=" + r.isVisible + " bounds=" + r.bounds + " mat=" + r.sharedMaterial);

            // The enemy, from across a corridor and up close.
            if (enemy != null)
            {
                int ea = -1, eb = -1;
                var g2 = layout.Grid;
                for (int len = 4; len >= 3 && ea < 0; len--)
                for (int i = 0; i < g2.CellCount && ea < 0; i++)
                foreach (var dir in MazeGrid.Directions)
                {
                    MazeGrid.Delta(dir, out int ddx, out int ddy);
                    int x = g2.X(i) + ddx * len, y = g2.Y(i) + ddy * len;
                    if (!g2.InBounds(x, y)) continue;
                    int j = g2.Index(x, y);
                    if (MazeSight.CanSee(g2, i, j, len)) { ea = i; eb = j; break; }
                }
                var pa = new Vector3((g2.X(ea) + 0.5f) * cs, 0.05f, (g2.Y(ea) + 0.5f) * cs);
                var pb = new Vector3((g2.X(eb) + 0.5f) * cs, 0.05f, (g2.Y(eb) + 0.5f) * cs);
                enemy.TeleportTo(pb);
                enemy.FaceTowards(pa);
                // Turn the figure to face the player.
                Face(player, pa, pb + Vector3.up * 2.0f);
                yield return Settle(10);
                Shoot(cam, "10_enemy_far");

                var near = pb + (pa - pb).normalized * 3.6f;
                near.y = 0.05f;
                Face(player, near, pb + Vector3.up * 2.0f);
                yield return Settle(6);
                Shoot(cam, "11_enemy_close");
            }

            // The shield: first on its own, then with the enemy pressing against it.
            if (enemy != null)
            {
                var sh = player.GetComponent<PlayerShield>();
                var from = new Vector3((layout.Grid.X(layout.Spawn) + 0.5f) * cs, 0.05f, (layout.Grid.Y(layout.Spawn) + 0.5f) * cs);
                MazeGrid.Delta(layout.FirstOpenDirection(layout.Spawn), out int sdx, out int sdy);
                var along = new Vector3(sdx, 0f, sdy);
                Face(player, from, from + along * 5f + Vector3.up * 0.8f);
                yield return Settle(4);
                sh.Use();
                yield return new WaitForSeconds(0.9f);
                Shoot(cam, "14_shield");

                enemy.TeleportTo(from + along * 2.5f);
                enemy.FaceTowards(from);
                yield return Settle(10);
                Shoot(cam, "15_shield_enemy");

                yield return new WaitForSeconds(sh.duration + 0.5f);
            }

            // Corner and pillar close-ups, to check for flicker or seams where walls meet.
            for (int z = 0; z < layout.ZoneCount; z++)
            {
                int cell = -1;
                for (int i = 0; i < grid.CellCount && cell < 0; i++)
                    if (layout.Zones[i] == z && grid.OpenCount(grid.X(i), grid.Y(i)) == 2) cell = i;
                if (cell < 0) continue;
                var centre = new Vector3((grid.X(cell) + 0.5f) * cs, 0.05f, (grid.Y(cell) + 0.5f) * cs);
                // Look at a corner of the cell from its middle.
                Face(player, centre, centre + new Vector3(1f, 0f, 1f) * 2.6f + Vector3.up * 1.3f);
                yield return Settle(4);
                Shoot(cam, "16_corner_zone" + z);
            }

            // Each visual zone, looking down one of its corridors.
            for (int z = 0; z < layout.ZoneCount; z++)
            {
                int cell = -1;
                MazeGrid.Delta(Wall.North, out _, out _);
                for (int i = 0; i < grid.CellCount && cell < 0; i++) if (layout.Zones[i] == z && grid.OpenCount(grid.X(i), grid.Y(i)) >= 2) cell = i;
                if (cell < 0) continue;
                Wall open = layout.FirstOpenDirection(cell);
                MazeGrid.Delta(open, out int ox, out int oy);
                var from = new Vector3((grid.X(cell) + 0.5f) * cs, 0.05f, (grid.Y(cell) + 0.5f) * cs);
                Face(player, from, from + new Vector3(ox, 0f, oy) * 6f + Vector3.up * 1.4f);
                yield return Settle(6);
                Shoot(cam, "13_zone" + z);
            }

            // Pause menu.
            gm.Pause();
            yield return new WaitForSecondsRealtime(0.9f);
            Shoot(cam, "08_pause");
            gm.Resume();

            // Win.
            player.Teleport(exitPos + Vector3.up * 0.05f, 0f);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            yield return new WaitForSeconds(4.5f);
            Shoot(cam, "09_win");

            Assert.IsTrue(gm.HasWon);
        }

        [UnityTest]
        public IEnumerator CaptureDeathScreen()
        {
            GameManager.PendingSeed = null;
            GameManager.AutoBegin = false;
            var op = SceneManager.LoadSceneAsync("Main");
            while (!op.isDone) yield return null;
            yield return Settle();

            var gm = GameManager.Instance;
            var director = Object.FindFirstObjectByType<GameDirector>();
            var ui = Object.FindFirstObjectByType<UiRoot>();
            var player = director.Player;
            var cam = player.GetComponentInChildren<Camera>();
            var enemy = Object.FindFirstObjectByType<Enemy>();
            ui.AttachToCamera(cam);

            gm.diveDuration = 0.1f;
            gm.BeginRun();
            yield return new WaitForSeconds(0.5f);

            var one = Object.FindObjectsByType<Collectible>(FindObjectsSortMode.None)[0];
            player.Teleport(one.transform.position + Vector3.up * 0.05f, 0f);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();

            enemy.Wake();
            enemy.TeleportTo(player.transform.position);
            yield return new WaitForSeconds(5.5f);
            Shoot(cam, "12_death");
            Assert.AreEqual(GameState.Dead, gm.State);
        }
    }
}
