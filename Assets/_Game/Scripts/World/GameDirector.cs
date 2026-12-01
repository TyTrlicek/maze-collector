using UnityEngine;
using UnityEngine.Rendering;

namespace MazeCollector
{
    /// <summary>
    /// Builds a level from a seed and wires the pieces together: maze geometry, player, collectibles, exit,
    /// lamps, fireflies, and the camera. Also reacts to game state to move the camera and enable control.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class GameDirector : MonoBehaviour
    {
        [Header("Config")]
        public GameConfig config;

        [Header("Scene references")]
        public MazeBuilder mazeBuilder;
        public Volume winVolume;
        public Volume dangerVolume;
        public Volume shieldVolume;

        [Header("Prefabs")]
        public GameObject playerPrefab;
        public GameObject collectiblePrefab;
        public GameObject exitPrefab;
        public GameObject lampPrefab;
        public GameObject enemyPrefab;

        [Header("Materials")]
        public Material glowMaterial;

        const string WorldName = "World";

        /// <summary>Lamp colour for each visual zone: amber, ember, rose and lime, matching the wall styles.</summary>
        public static readonly Color[] ZoneLampColors =
        {
            new Color(1.00f, 0.66f, 0.34f),
            new Color(1.00f, 0.46f, 0.22f),
            new Color(1.00f, 0.48f, 0.76f),
            new Color(0.76f, 1.00f, 0.42f)
        };

        public MazeLayout Layout { get; private set; }
        public FirstPersonController Player { get; private set; }
        public CameraRig Rig { get; private set; }
        public Enemy Enemy { get; private set; }
        public int Seed { get; private set; }

        float _winWeight, _dangerWeight, _shieldWeight;

        void Awake()
        {
            if (Application.isPlaying) BuildWorld();
        }

        void Start()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            gm.StateChanged += OnStateChanged;
            OnStateChanged(gm.State, gm.State);
        }

        void OnDestroy()
        {
            var gm = GameManager.Instance;
            if (gm != null) gm.StateChanged -= OnStateChanged;
        }

        public void BuildWorld()
        {
            var old = transform.Find(WorldName);
            if (old != null)
            {
                if (Application.isPlaying) Destroy(old.gameObject);
                else DestroyImmediate(old.gameObject);
            }
            var world = new GameObject(WorldName).transform;
            world.SetParent(transform, false);


            Seed = GameManager.PendingSeed ?? config.seed;
            if (Seed == 0) Seed = new System.Random().Next(1, int.MaxValue);
            GameManager.PendingSeed = null;
            if (GameManager.Instance != null) GameManager.Instance.Seed = Seed;

            Layout = MazeLayout.Create(config.width, config.height, Seed, config.loopFactor, config.collectibleCount, config.lampCount, config.zoneCount);
            mazeBuilder.Build(Layout, config);
            var grid = Layout.Grid;

            // Collectibles at the marker spots.
            foreach (var spot in mazeBuilder.CollectibleSpots)
                Instantiate(collectiblePrefab, spot.position, Quaternion.identity, world);

            // Lamps sit against the wall opposite the cell's first opening, so they never block a corridor.
            for (int i = 0; i < mazeBuilder.LampSpots.Count; i++)
            {
                int cell = Layout.Lamps[i];
                var dir = Layout.FirstOpenDirection(cell);
                MazeGrid.Delta(MazeGrid.Opposite(dir), out int dx, out int dy);
                var offset = new Vector3(dx, 0f, dy) * (config.cellSize * 0.30f);
                var lampGo = Instantiate(lampPrefab, mazeBuilder.LampSpots[i].position + offset, Quaternion.identity, world);
                lampGo.GetComponent<Lamp>().color = ZoneLampColors[Layout.Zones[cell] % ZoneLampColors.Length];
            }

            // Exit portal at the back of its cell, facing the opening.
            {
                var dir = Layout.FirstOpenDirection(Layout.Exit);
                MazeGrid.Delta(dir, out int dx, out int dy);
                var facing = new Vector3(dx, 0f, dy);
                var pos = mazeBuilder.ExitSpot.position - facing * (config.cellSize * 0.5f - config.wallThickness * 0.5f - 0.12f);
                Instantiate(exitPrefab, pos, Quaternion.LookRotation(facing, Vector3.up), world);
            }

            // Player at spawn, looking down the first corridor.
            {
                var dir = Layout.FirstOpenDirection(Layout.Spawn);
                MazeGrid.Delta(dir, out int dx, out int dy);
                float yaw = Mathf.Atan2(dx, dy) * Mathf.Rad2Deg;
                var playerGo = Instantiate(playerPrefab, world);
                Player = playerGo.GetComponent<FirstPersonController>();
                Player.Teleport(mazeBuilder.SpawnPoint.position + Vector3.up * 0.06f, yaw);
                Player.ControlEnabled = false;

                Rig = playerGo.GetComponentInChildren<CameraRig>();
                Rig.Bind(Player);
                Rig.ConfigureOrbit(mazeBuilder.MazeCenter(grid),
                    Mathf.Max(grid.Width, grid.Height) * config.cellSize * 0.72f,
                    Mathf.Max(grid.Width, grid.Height) * config.cellSize * 0.40f);

                var audio = AudioDirector.Instance;
                if (audio != null) Player.Stepped += audio.PlayStep;
            }

            // The hooded figure.
            Enemy = null;
            if (config.enemyEnabled && enemyPrefab != null)
            {
                var enemyGo = Instantiate(enemyPrefab, world);
                Enemy = enemyGo.GetComponent<Enemy>();
                Enemy.Initialize(Layout, config.cellSize, Player.transform, config.enemyWakeDelay, Seed);
                Enemy.Caught += OnCaught;
            }

            // Fireflies drifting through the whole maze.
            var area = new Vector3(grid.Width * config.cellSize + 24f, 3.2f, grid.Height * config.cellSize + 24f);
            ParticleFactory.Fireflies(world, glowMaterial, mazeBuilder.MazeCenter(grid) + Vector3.up * 1.9f, area, 300);
        }

        void OnStateChanged(GameState previous, GameState state)
        {
            if (Rig == null || Player == null) return;

            Player.ControlEnabled = state == GameState.Playing;

            if (state == GameState.Starting)
                Rig.BlendTo(CameraRig.Mode.Follow, GameManager.Instance.diveDuration);
            else if (state == GameState.Won)
            {
                Rig.BlendTo(CameraRig.Mode.Orbit, 4.5f);
                if (Enemy != null) Enemy.gameObject.SetActive(false);
            }
            else if (state == GameState.Dead)
                Rig.BlendTo(CameraRig.Mode.Orbit, 4f);
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (winVolume != null)
            {
                float target = gm != null && gm.State == GameState.Won ? 1f : 0f;
                _winWeight = Mathf.MoveTowards(_winWeight, target, Time.unscaledDeltaTime * 0.5f);
                winVolume.weight = _winWeight;
            }
            if (shieldVolume != null)
            {
                float target = Player != null && Player.GetComponent<PlayerShield>().IsActive ? 1f : 0f;
                _shieldWeight = Mathf.MoveTowards(_shieldWeight, target, Time.unscaledDeltaTime * 5f);
                shieldVolume.weight = _shieldWeight;
            }
            if (dangerVolume != null)
            {
                float target = Enemy != null && gm != null && gm.State == GameState.Playing ? Enemy.Threat : 0f;
                _dangerWeight = Mathf.MoveTowards(_dangerWeight, target, Time.unscaledDeltaTime * 2f);
                dangerVolume.weight = _dangerWeight;
            }
        }

        // ---- The enemy catches the player -------------------------------------------------------------------------

        void OnCaught()
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.State != GameState.Playing) return;

            Rig.Kick(1f);
            if (AudioDirector.Instance != null) AudioDirector.Instance.PlayCaught();
            gm.Die();
        }
    }
}
