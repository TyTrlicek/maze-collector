using System;
using UnityEngine;

namespace MazeCollector
{
    public enum EnemyState
    {
        Dormant,
        Patrol,
        Chase,
        Search,
        Recoil,
        Finished
    }

    /// <summary>
    /// A hooded figure that drifts through the maze. It patrols between far-apart cells, chases when it sees or
    /// hears the player, searches the last place it saw them, then gives up and patrols again. It steers by walking
    /// distances on the maze grid, so it never cuts through walls. Sprinting outpaces it; stamina does not last.
    /// </summary>
    public sealed class Enemy : MonoBehaviour
    {
        public static Enemy Current { get; private set; }

        [SerializeField] Material robeMaterial;
        [SerializeField] Material faceMaterial;
        [SerializeField] Material eyeMaterial;
        [SerializeField] Material glowMaterial;

        [Header("Speeds (metres per second)")]
        public float patrolSpeed = 1.9f;
        public float searchSpeed = 2.6f;
        public float chaseSpeed = 3.7f;

        [Header("Senses (in maze cells)")]
        public int sightCells = 8;
        public int hearCells = 3;
        public int hearSprintCells = 6;
        public float loseTrackSeconds = 3.5f;

        [Header("Catching")]
        public float catchRadius = 0.95f;

        [Header("Shield repel")]
        [Tooltip("When the player's shield is up and the enemy is this close, it is nudged back.")]
        public float repelRadius = 2.3f;
        public float recoilSpeed = 4.6f;
        public float recoilSeconds = 0.8f;
        public float repelCooldown = 0.5f;

        MazeGrid _grid;
        float _cellSize;
        Transform _player;
        FirstPersonController _controller;
        PlayerShield _shield;
        System.Random _rng;

        Vector3 _pos;
        float _yaw;
        int _cell, _nextCell, _goal, _lastKnown;
        int[] _goalDist;
        int[] _playerDist;
        int _playerDistCell = -1;
        float _awakeTimer, _wakeDelay, _waitTimer, _lostTimer, _recoilTimer, _repelReadyAt;
        bool _arrivedAtGoal;

        Transform _visual;
        Light _light;
        ParticleSystem[] _eyeHalos;
        Transform[] _eyeHaloRoots;
        float _eyeGlow = 1f;

        public EnemyState State { get; private set; } = EnemyState.Dormant;

        /// <summary>0 to 1. How threatening the situation is right now (drives the heartbeat and the vignette).</summary>
        public float Threat { get; private set; }

        /// <summary>Tests and tools can freeze it in place.</summary>
        public bool Frozen { get; set; }

        public int Cell => _cell;
        public event Action Caught;

        void Awake()
        {
            Current = this;
            BuildVisual();
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        public void Initialize(MazeLayout layout, float cellSize, Transform player, float wakeDelay, int seed)
        {
            _grid = layout.Grid;
            _cellSize = cellSize;
            _player = player;
            _controller = player.GetComponent<FirstPersonController>();
            _shield = player.GetComponent<PlayerShield>();
            _rng = new System.Random(seed * 17 + 3);
            _wakeDelay = wakeDelay;
            _cell = _nextCell = _goal = _lastKnown = layout.EnemyStart;
            _pos = CellCenter(_cell);
            _yaw = 0f;
            transform.position = _pos;
        }

        // ---- Public hooks (also used by tests) ------------------------------------------------------------------

        public void Wake()
        {
            _awakeTimer = _wakeDelay;
            if (State == EnemyState.Dormant) EnterPatrol();
        }

        public void TeleportTo(Vector3 worldPosition)
        {
            _pos = new Vector3(worldPosition.x, 0f, worldPosition.z);
            _cell = CellOf(_pos);
            _nextCell = _cell;
            transform.position = _pos;
        }

        /// <summary>Turns the figure to look at a world position.</summary>
        public void FaceTowards(Vector3 worldPosition)
        {
            var d = worldPosition - _pos;
            _yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        }

        public void ForceChase()
        {
            _lostTimer = 0f;
            _lastKnown = CellOf(_player.position);
            State = EnemyState.Chase;
        }

        // ---- Helpers ---------------------------------------------------------------------------------------------

        Vector3 CellCenter(int cell) => new Vector3((_grid.X(cell) + 0.5f) * _cellSize, 0f, (_grid.Y(cell) + 0.5f) * _cellSize);

        int CellOf(Vector3 p)
        {
            int x = Mathf.Clamp(Mathf.FloorToInt(p.x / _cellSize), 0, _grid.Width - 1);
            int y = Mathf.Clamp(Mathf.FloorToInt(p.z / _cellSize), 0, _grid.Height - 1);
            return _grid.Index(x, y);
        }

        void SetGoal(int goal)
        {
            _goal = goal;
            _goalDist = MazeGenerator.Distances(_grid, goal);
            _arrivedAtGoal = false;
            _nextCell = _cell == goal ? _cell : MazeNavigator.NextCell(_grid, _cell, _goalDist);
        }

        void EnterPatrol()
        {
            State = EnemyState.Patrol;
            _waitTimer = 0.5f;
            PickPatrolGoal();
        }

        void PickPatrolGoal()
        {
            var fromHere = MazeGenerator.Distances(_grid, _cell);
            int[] fromPlayer = _player != null ? MazeGenerator.Distances(_grid, CellOf(_player.position)) : null;

            // Wander somewhere reasonably far, and prefer not to wander straight at the player.
            for (int attempt = 0; attempt < 40; attempt++)
            {
                int c = _rng.Next(_grid.CellCount);
                if (fromHere[c] < 6) continue;
                if (attempt < 30 && fromPlayer != null && fromPlayer[c] < 4) continue;
                SetGoal(c);
                return;
            }
            SetGoal(_rng.Next(_grid.CellCount));
        }

        // ---- Update -----------------------------------------------------------------------------------------------

        void Update()
        {
            AnimateVisual();
            if (_grid == null || Frozen) return;

            var gm = GameManager.Instance;
            if (gm == null || gm.State != GameState.Playing)
            {
                Threat = Mathf.MoveTowards(Threat, 0f, Time.deltaTime * 2f);
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (State == EnemyState.Dormant)
            {
                _awakeTimer += dt;
                if (_awakeTimer < _wakeDelay) return;
                EnterPatrol();
            }

            int playerCell = CellOf(_player.position);
            UpdatePlayerDistances(playerCell);

            bool sprinting = _controller != null && _controller.SprintBlend > 0.5f;

            // A raised shield pushes the enemy back a little each time it gets close.
            if (_shield != null && _shield.IsActive && Time.time >= _repelReadyAt &&
                (State == EnemyState.Chase || State == EnemyState.Patrol || State == EnemyState.Search) &&
                PlanarDistanceToPlayer() < repelRadius)
                StartRecoil();

            bool sees = State != EnemyState.Finished && State != EnemyState.Recoil &&
                        (MazeSight.CanSee(_grid, _cell, playerCell, sightCells) ||
                         _playerDist[_cell] <= (sprinting ? hearSprintCells : hearCells));

            switch (State)
            {
                case EnemyState.Patrol:
                    if (sees) StartChase(playerCell);
                    break;
                case EnemyState.Chase:
                    if (sees)
                    {
                        _lostTimer = 0f;
                        _lastKnown = playerCell;
                        if (_goal != playerCell) SetGoal(playerCell);
                    }
                    else
                    {
                        _lostTimer += dt;
                        if (_lostTimer > loseTrackSeconds)
                        {
                            State = EnemyState.Search;
                            _waitTimer = 2f;
                            SetGoal(_lastKnown);
                        }
                    }
                    break;
                case EnemyState.Search:
                    if (sees) StartChase(playerCell);
                    break;
                case EnemyState.Recoil:
                    _recoilTimer -= dt;
                    if (_recoilTimer <= 0f)
                    {
                        _repelReadyAt = Time.time + repelCooldown;
                        StartChase(playerCell);
                    }
                    break;
            }

            if (State != EnemyState.Finished) Move(dt, playerCell);
            CheckCatch();
            UpdateThreat(dt);
        }

        float PlanarDistanceToPlayer() =>
            new Vector3(_player.position.x - _pos.x, 0f, _player.position.z - _pos.z).magnitude;

        /// <summary>Backs away along the corridors: to whichever neighbouring cell is farthest from the player.</summary>
        void StartRecoil()
        {
            State = EnemyState.Recoil;
            _recoilTimer = recoilSeconds;
            _arrivedAtGoal = false;

            var playerPos = new Vector3(_player.position.x, 0f, _player.position.z);
            int best = _cell;
            float bestDist = (CellCenter(_cell) - playerPos).magnitude;
            int x = _grid.X(_cell), y = _grid.Y(_cell);
            foreach (var dir in MazeGrid.Directions)
            {
                if (_grid.HasWall(x, y, dir)) continue;
                MazeGrid.Delta(dir, out int dx, out int dy);
                int n = _grid.Index(x + dx, y + dy);
                float d = (CellCenter(n) - playerPos).magnitude;
                if (d > bestDist)
                {
                    bestDist = d;
                    best = n;
                }
            }
            _nextCell = best;
        }

        void StartChase(int playerCell)
        {
            State = EnemyState.Chase;
            _lostTimer = 0f;
            _lastKnown = playerCell;
            SetGoal(playerCell);
        }

        void UpdatePlayerDistances(int playerCell)
        {
            if (playerCell == _playerDistCell) return;
            _playerDistCell = playerCell;
            _playerDist = MazeGenerator.Distances(_grid, playerCell);
        }

        void Move(float dt, int playerCell)
        {
            float speed = State == EnemyState.Chase ? chaseSpeed
                : State == EnemyState.Recoil ? recoilSpeed
                : State == EnemyState.Search ? searchSpeed : patrolSpeed;

            if (State == EnemyState.Recoil)
            {
                // Slide back to the chosen cell centre, then hold until the recoil ends.
                var back = CellCenter(_nextCell) - _pos;
                float stepBack = speed * dt;
                if (back.magnitude > stepBack) _pos += back.normalized * stepBack;
                else
                {
                    _pos = CellCenter(_nextCell);
                    _cell = _nextCell;
                }
                return;
            }

            if (_arrivedAtGoal)
            {
                _waitTimer -= dt;
                if (_waitTimer > 0f) return;
                if (State == EnemyState.Search) EnterPatrol();
                else PickPatrolGoal();
                return;
            }

            // In the same cell as the player while chasing: close in on them directly.
            Vector3 target = (State == EnemyState.Chase && _cell == playerCell)
                ? new Vector3(_player.position.x, 0f, _player.position.z)
                : CellCenter(_nextCell);

            var to = target - _pos;
            float step = speed * dt;
            if (to.magnitude > step)
            {
                _pos += to.normalized * step;
                _yaw = Mathf.LerpAngle(_yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, 1f - Mathf.Exp(-8f * dt));
                return;
            }

            _pos = target;
            _cell = _nextCell;

            if (_cell == _goal)
            {
                _arrivedAtGoal = true;
                _waitTimer = State == EnemyState.Search ? 2f : 1f + (float)_rng.NextDouble() * 1.5f;
                // Chasing and reached the player's cell: keep chasing by re-targeting on the next frame.
                if (State == EnemyState.Chase) _arrivedAtGoal = false;
            }
            else
            {
                _nextCell = MazeNavigator.NextCell(_grid, _cell, _goalDist);
            }
        }

        void CheckCatch()
        {
            if (State == EnemyState.Finished || State == EnemyState.Dormant) return;
            // A raised shield makes the player untouchable. The enemy keeps chasing and can strike the moment it drops.
            if (_shield != null && _shield.IsActive) return;
            var delta = new Vector3(_player.position.x - _pos.x, 0f, _player.position.z - _pos.z);
            if (delta.magnitude > catchRadius) return;

            State = EnemyState.Finished;
            Caught?.Invoke();
        }

        void UpdateThreat(float dt)
        {
            float target = 0f;
            if (State == EnemyState.Chase)
            {
                float d = Vector3.Distance(_pos, new Vector3(_player.position.x, 0f, _player.position.z));
                target = Mathf.Lerp(1f, 0.45f, Mathf.Clamp01(d / 14f));
            }
            else if (State == EnemyState.Search) target = 0.25f;
            Threat = Mathf.MoveTowards(Threat, target, dt * 1.5f);
        }

        // ---- Look -------------------------------------------------------------------------------------------------

        void BuildVisual()
        {
            var root = new GameObject("Figure").transform;
            root.SetParent(transform, false);
            _visual = root;

            // Robe: a tall, flared cone that narrows to the shoulders.
            AddLathe(root, "Robe", robeMaterial,
                new[] { 0.58f, 0.55f, 0.46f, 0.36f, 0.32f, 0.35f, 0.27f, 0.15f },
                new[] { 0.10f, 0.40f, 0.95f, 1.40f, 1.55f, 1.66f, 1.78f, 1.88f }, Vector3.zero, Quaternion.identity);

            // Hood: a pointed, forward-leaning shell.
            AddLathe(root, "Hood", robeMaterial,
                new[] { 0.0f, 0.27f, 0.34f, 0.34f, 0.29f, 0.20f, 0.09f, 0.0f },
                new[] { 0.00f, 0.04f, 0.18f, 0.36f, 0.50f, 0.64f, 0.76f, 0.82f },
                new Vector3(0f, 1.62f, 0f), Quaternion.Euler(9f, 0f, 0f)); // tilts about its base, not the feet

            // The hollow beneath the hood.
            var face = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            face.name = "Face";
            Destroy(face.GetComponent<Collider>());
            face.transform.SetParent(root, false);
            face.transform.localPosition = new Vector3(0f, 1.92f, 0.27f);
            face.transform.localScale = new Vector3(0.34f, 0.42f, 0.28f);
            face.GetComponent<MeshRenderer>().sharedMaterial = faceMaterial;
            face.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Long sleeves.
            for (int side = -1; side <= 1; side += 2)
            {
                AddLathe(root, side < 0 ? "SleeveL" : "SleeveR", robeMaterial,
                    new[] { 0.17f, 0.14f, 0.11f, 0.12f },
                    new[] { -0.78f, -0.45f, -0.15f, 0.0f },
                    new Vector3(side * 0.40f, 1.50f, 0.04f), Quaternion.Euler(-14f, 0f, side * -9f));
            }

            // Eyes: two cold points of light.
            _eyeHalos = new ParticleSystem[2];
            _eyeHaloRoots = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                float x = i == 0 ? -0.085f : 0.085f;
                var eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                eye.name = "Eye";
                Destroy(eye.GetComponent<Collider>());
                eye.transform.SetParent(root, false);
                eye.transform.localPosition = new Vector3(x, 1.95f, 0.40f);
                eye.transform.localScale = new Vector3(0.07f, 0.045f, 0.04f);
                var mr = eye.GetComponent<MeshRenderer>();
                mr.sharedMaterial = eyeMaterial;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                var haloRoot = new GameObject("EyeHalo").transform;
                haloRoot.SetParent(root, false);
                haloRoot.localPosition = new Vector3(x, 1.95f, 0.43f);
                _eyeHaloRoots[i] = haloRoot;
                _eyeHalos[i] = ParticleFactory.Halo(haloRoot, glowMaterial, new Color(0.72f, 0.58f, 1f, 0.9f), 0.42f, Vector3.zero);
            }

            var lightGo = new GameObject("Light");
            lightGo.transform.SetParent(root, false);
            lightGo.transform.localPosition = new Vector3(0f, 1.9f, 0.55f);
            _light = lightGo.AddComponent<Light>();
            _light.type = LightType.Point;
            _light.color = new Color(0.62f, 0.5f, 1f);
            _light.range = 6.5f;
            _light.intensity = 1.5f;
            _light.shadows = LightShadows.None;
        }

        static void AddLathe(Transform parent, string name, Material material, float[] radii, float[] heights, Vector3 position, Quaternion rotation)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = rotation;
            go.AddComponent<MeshFilter>().sharedMesh = ProceduralMesh.Lathe(radii, heights, 32);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = material;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        }

        void AnimateVisual()
        {
            float t = Time.time;
            float lean = State == EnemyState.Chase ? 7f : 0f;

            transform.position = new Vector3(_pos.x, 0.28f + Mathf.Sin(t * 1.4f) * 0.07f, _pos.z);
            _visual.localRotation = Quaternion.Euler(lean, _yaw, Mathf.Sin(t * 0.9f) * 1.8f);

            float eyeTarget = State == EnemyState.Finished ? 1.9f : State == EnemyState.Recoil ? 0.35f : State == EnemyState.Chase ? 1.5f : 1f;
            _eyeGlow = Mathf.Lerp(_eyeGlow, eyeTarget, 1f - Mathf.Exp(-6f * Time.deltaTime));
            foreach (var root in _eyeHaloRoots) root.localScale = Vector3.one * _eyeGlow;
            _light.intensity = 1.5f * (0.6f + 0.4f * _eyeGlow);
        }
    }
}
