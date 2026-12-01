using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace MazeCollector
{
    public enum GameState
    {
        Title,
        Starting,
        Playing,
        Paused,
        Won,
        Dead
    }

    /// <summary>
    /// The one place that knows what state the game is in. Collectibles, the exit and the UI all talk through here.
    /// Keeps the same public contract as the team work plan: Register, Collect, TryWin, CountChanged, Won.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public sealed class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        /// <summary>Seed for the next scene load. Null means use the one in GameConfig.</summary>
        public static int? PendingSeed;
        /// <summary>When true, the next scene load skips the title screen.</summary>
        public static bool AutoBegin;

        [Tooltip("Seconds the camera takes to dive from the title view into the maze.")]
        public float diveDuration = 3.2f;

        readonly GameProgress _progress = new GameProgress();
        InputAction _pause;
        InputAction _begin;

        public GameState State { get; private set; } = GameState.Title;
        public float Elapsed { get; private set; }
        public int Seed { get; set; }

        public int Total => _progress.Total;
        public int Collected => _progress.Collected;
        public bool AllCollected => _progress.AllCollected;
        public bool HasWon => _progress.HasWon;

        public event Action<int, int> CountChanged;
        public event Action Won;
        public event Action<GameState, GameState> StateChanged;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            Time.timeScale = 1f;

            _progress.CountChanged += (c, t) => CountChanged?.Invoke(c, t);
            _progress.Won += () =>
            {
                SetState(GameState.Won);
                Won?.Invoke();
            };

            _pause = new InputAction("Pause", InputActionType.Button);
            _pause.AddBinding("<Keyboard>/escape");
            _pause.AddBinding("<Gamepad>/start");
            _pause.performed += _ => TogglePause();

            _begin = new InputAction("Begin", InputActionType.Button);
            _begin.AddBinding("<Keyboard>/enter");
            _begin.AddBinding("<Keyboard>/space");
            _begin.AddBinding("<Gamepad>/buttonSouth");
            _begin.performed += _ =>
            {
                if (State == GameState.Title) BeginRun();
            };
        }

        void OnEnable()
        {
            _pause?.Enable();
            _begin?.Enable();
        }

        void OnDisable()
        {
            _pause?.Disable();
            _begin?.Disable();
        }

        void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
                Time.timeScale = 1f;
            }
            _pause?.Dispose();
            _begin?.Dispose();
        }

        void Start()
        {
            if (AutoBegin)
            {
                AutoBegin = false;
                StartCoroutine(BeginSoon());
            }
        }

        IEnumerator BeginSoon()
        {
            yield return new WaitForSeconds(0.6f);
            BeginRun();
        }

        void Update()
        {
            if (State == GameState.Playing) Elapsed += Time.deltaTime;
        }

        // ---- Contract used by collectibles and the exit -------------------------------------------------

        public void Register() => _progress.Register();
        public void Collect() => _progress.Collect();
        public bool TryWin() => _progress.TryWin();

        /// <summary>The enemy caught the player. Ends the run until they retry.</summary>
        public void Die()
        {
            if (State == GameState.Playing) SetState(GameState.Dead);
        }

        // ---- Flow -----------------------------------------------------------------------------------------

        public void BeginRun()
        {
            if (State != GameState.Title) return;
            SetState(GameState.Starting);
            StartCoroutine(FinishStarting());
        }

        IEnumerator FinishStarting()
        {
            yield return new WaitForSeconds(diveDuration);
            if (State == GameState.Starting) SetState(GameState.Playing);
        }

        public void TogglePause()
        {
            if (State == GameState.Playing) Pause();
            else if (State == GameState.Paused) Resume();
        }

        public void Pause()
        {
            if (State != GameState.Playing) return;
            Time.timeScale = 0f;
            SetState(GameState.Paused);
        }

        public void Resume()
        {
            if (State != GameState.Paused) return;
            Time.timeScale = 1f;
            SetState(GameState.Playing);
        }

        /// <summary>Same maze again.</summary>
        public void Restart() => Reload(Seed);

        /// <summary>A fresh random maze.</summary>
        public void NewMaze() => Reload(new System.Random().Next(1, int.MaxValue));

        void Reload(int seed)
        {
            Time.timeScale = 1f;
            PendingSeed = seed;
            AutoBegin = true;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        public void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void SetState(GameState next)
        {
            if (State == next) return;
            var previous = State;
            State = next;
            StateChanged?.Invoke(previous, next);
        }
    }
}
