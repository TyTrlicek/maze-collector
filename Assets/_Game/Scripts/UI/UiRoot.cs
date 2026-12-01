using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace MazeCollector
{
    /// <summary>
    /// Builds and drives every screen: title, HUD, pause menu and win panel. All of it is created in code so the
    /// scene stays small and the look is defined in one place.
    /// </summary>
    public sealed class UiRoot : MonoBehaviour
    {
        sealed class Screen
        {
            public CanvasGroup Group;
            public bool Visible;
            public float Alpha;
            public float Speed = 3f;
            public GameObject FirstSelected;
        }

        sealed class Dot
        {
            public Image Fill, Glow;
            public float Value, Pop;
            public bool On;
        }

        readonly List<Screen> _screens = new List<Screen>();
        readonly List<Dot> _dots = new List<Dot>();

        Canvas _canvas;
        Screen _title, _hud, _pause, _win, _dead;
        RectTransform _dotRow;
        Text _countLabel, _timeLabel, _toast, _seedLabel, _winStats, _pauseSeed, _deadStats;
        Image _crosshair;
        Image _staminaFill;
        CanvasGroup _staminaGroup;
        FirstPersonController _player;
        PlayerShield _shield;
        Image _abilityFill, _abilityGlow;
        Text _abilityKey;
        float _toastTimer;
        float _winShowAt = -1f, _deadShowAt = -1f;
        Color _dotColor = UiKit.Gold;

        void Awake()
        {
            EnsureEventSystem();
            Build();
        }

        void Start()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            gm.CountChanged += OnCountChanged;
            gm.StateChanged += OnStateChanged;
            gm.Won += OnWon;
            GameEvents.Toast += ShowToast;
            OnCountChanged(gm.Collected, gm.Total);
            OnStateChanged(gm.State, gm.State);
        }

        void OnDestroy()
        {
            GameEvents.Toast -= ShowToast;
            var gm = GameManager.Instance;
            if (gm == null) return;
            gm.CountChanged -= OnCountChanged;
            gm.StateChanged -= OnStateChanged;
            gm.Won -= OnWon;
        }

        /// <summary>Renders the interface through a camera instead of as an overlay. Used for screenshots.</summary>
        public void AttachToCamera(Camera cam)
        {
            _canvas.renderMode = RenderMode.ScreenSpaceCamera;
            _canvas.worldCamera = cam;
            _canvas.planeDistance = 1f;
        }

        static void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            var go = new GameObject("EventSystem", typeof(EventSystem));
            var module = go.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();
        }

        // ---- Construction ---------------------------------------------------------------------------------------

        void Build()
        {
            var canvasGo = new GameObject("UI", typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 10;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            BuildTitle(canvasGo.transform);
            BuildHud(canvasGo.transform);
            BuildPause(canvasGo.transform);
            BuildWin(canvasGo.transform);
            BuildDead(canvasGo.transform);
        }

        Screen NewScreen(Transform parent, string name, float speed = 3f)
        {
            var rt = UiKit.Node(name, parent);
            UiKit.Stretch(rt);
            var s = new Screen { Group = rt.gameObject.AddComponent<CanvasGroup>(), Speed = speed };
            s.Group.alpha = 0f;
            s.Group.interactable = false;
            s.Group.blocksRaycasts = false;
            _screens.Add(s);
            return s;
        }

        void BuildTitle(Transform parent)
        {
            _title = NewScreen(parent, "Title", 2.2f);
            var root = _title.Group.transform;

            var veil = UiKit.Picture(root, "Veil", null, new Color(UiKit.Night.r, UiKit.Night.g, UiKit.Night.b, 0.42f));
            UiKit.Stretch(veil.rectTransform);
            var shade = UiKit.Picture(root, "Shade", UiKit.Gradient, new Color(UiKit.Night.r, UiKit.Night.g, UiKit.Night.b, 0.78f));
            UiKit.Stretch(shade.rectTransform);

            var heading = UiKit.Label(root, "Heading", UiKit.Spaced("MAZE COLLECTOR"), 84, UiKit.Ink, TextAnchor.MiddleCenter);
            UiKit.SoftShadow(heading);
            UiKit.Place(heading.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 170f), new Vector2(1600f, 120f));

            var sub = UiKit.Label(root, "Subtitle", "gather every light, then find the gate", 30, new Color(0.86f, 0.84f, 1f, 0.95f), TextAnchor.MiddleCenter);
            UiKit.SoftShadow(sub);
            UiKit.Place(sub.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 88f), new Vector2(1400f, 50f));

            var begin = UiKit.SoftButton(root, "BEGIN", () => GameManager.Instance?.BeginRun(), true, 300f, 66f);
            UiKit.Place((RectTransform)begin.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(300f, 66f));
            _title.FirstSelected = begin.gameObject;

            var hint = UiKit.Label(root, "Hint", "WASD  move      Mouse  look      Shift  sprint      F  shield      Esc  pause", 22,
                new Color(1f, 1f, 1f, 0.55f), TextAnchor.MiddleCenter, false);
            UiKit.Place(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 70f), new Vector2(1600f, 40f));
        }

        void BuildHud(Transform parent)
        {
            _hud = NewScreen(parent, "Hud", 2.5f);
            var root = _hud.Group.transform;

            _dotRow = UiKit.Node("Dots", root);
            UiKit.Place(_dotRow, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -52f), new Vector2(900f, 40f));
            var layout = _dotRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 18f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            _countLabel = UiKit.Label(root, "Count", "", 22, new Color(1f, 1f, 1f, 0.6f), TextAnchor.MiddleCenter, false);
            UiKit.Place(_countLabel.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -92f), new Vector2(600f, 32f));

            _timeLabel = UiKit.Label(root, "Time", "0:00", 28, new Color(1f, 1f, 1f, 0.7f), TextAnchor.MiddleRight);
            UiKit.Place(_timeLabel.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-56f, -40f), new Vector2(300f, 44f));

            _seedLabel = UiKit.Label(root, "Seed", "", 16, new Color(1f, 1f, 1f, 0.28f), TextAnchor.MiddleLeft, false);
            UiKit.Place(_seedLabel.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(40f, 28f), new Vector2(400f, 28f));

            _crosshair = UiKit.Picture(root, "Crosshair", UiKit.Circle, new Color(1f, 1f, 1f, 0.55f));
            UiKit.Place(_crosshair.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(6f, 6f));

            // Shield ring, bottom right: fills as it recharges, drains while the shield is up.
            var ability = UiKit.Node("Ability", root);
            UiKit.Place(ability, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-64f, 56f), new Vector2(84f, 84f));
            _abilityGlow = UiKit.Picture(ability, "Glow", UiKit.SoftCircle, new Color(UiKit.Gold.r, UiKit.Gold.g, UiKit.Gold.b, 0f));
            UiKit.Place(_abilityGlow.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(190f, 190f));
            var ringTrack = UiKit.Picture(ability, "Track", UiKit.Circle, new Color(1f, 1f, 1f, 0.14f));
            UiKit.Stretch(ringTrack.rectTransform);
            _abilityFill = UiKit.Picture(ability, "Fill", UiKit.Circle, UiKit.Gold);
            _abilityFill.type = Image.Type.Filled;
            _abilityFill.fillMethod = Image.FillMethod.Radial360;
            _abilityFill.fillOrigin = (int)Image.Origin360.Top;
            _abilityFill.fillClockwise = false;
            UiKit.Stretch(_abilityFill.rectTransform);
            var hole = UiKit.Picture(ability, "Hole", UiKit.Circle, new Color(UiKit.Night.r, UiKit.Night.g, UiKit.Night.b, 0.85f));
            UiKit.Place(hole.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(70f, 70f));
            _abilityKey = UiKit.Label(ability, "Key", "F", 32, UiKit.Ink, TextAnchor.MiddleCenter);
            UiKit.Stretch(_abilityKey.rectTransform);
            var caption = UiKit.Label(ability, "Caption", UiKit.Spaced("SHIELD"), 14, new Color(1f, 1f, 1f, 0.5f), TextAnchor.MiddleCenter, false);
            UiKit.Place(caption.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(200f, 22f));

            var staminaRoot = UiKit.Node("Stamina", root);
            UiKit.Place(staminaRoot, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 62f), new Vector2(260f, 6f));
            _staminaGroup = staminaRoot.gameObject.AddComponent<CanvasGroup>();
            _staminaGroup.alpha = 0f;
            var track = UiKit.Picture(staminaRoot, "Track", UiKit.Rounded, new Color(1f, 1f, 1f, 0.16f), true);
            UiKit.Stretch(track.rectTransform);
            _staminaFill = UiKit.Picture(staminaRoot, "Fill", UiKit.Rounded, UiKit.Gold, true);
            _staminaFill.rectTransform.anchorMin = Vector2.zero;
            _staminaFill.rectTransform.anchorMax = Vector2.one;
            _staminaFill.rectTransform.offsetMin = Vector2.zero;
            _staminaFill.rectTransform.offsetMax = Vector2.zero;

            _toast = UiKit.Label(root, "Toast", "", 34, UiKit.Ink, TextAnchor.MiddleCenter);
            UiKit.Place(_toast.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 130f), new Vector2(1400f, 60f));
            UiKit.SoftShadow(_toast);
            _toast.color = new Color(1f, 1f, 1f, 0f);
        }

        void BuildPause(Transform parent)
        {
            _pause = NewScreen(parent, "Pause", 6f);
            var root = _pause.Group.transform;

            var dim = UiKit.Picture(root, "Dim", null, new Color(UiKit.Night.r, UiKit.Night.g, UiKit.Night.b, 0.72f));
            UiKit.Stretch(dim.rectTransform);

            var heading = UiKit.Label(root, "Heading", UiKit.Spaced("PAUSED"), 64, UiKit.Ink, TextAnchor.MiddleCenter);
            UiKit.Place(heading.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 300f), new Vector2(900f, 100f));

            var column = UiKit.Node("Column", root);
            UiKit.Place(column, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), new Vector2(0f, 220f), new Vector2(400f, 700f));
            var vlg = column.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 16f;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = false;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = false;
            vlg.childForceExpandHeight = false;

            var resume = UiKit.SoftButton(column, "RESUME", () => GameManager.Instance?.Resume(), true);
            UiKit.SoftButton(column, "RESTART", () => GameManager.Instance?.Restart());
            UiKit.SoftButton(column, "NEW MAZE", () => GameManager.Instance?.NewMaze());
            _pause.FirstSelected = resume.gameObject;

            SliderRow(column, "LOOK", GameSettings.MinSensitivity, GameSettings.MaxSensitivity, GameSettings.LookSensitivity,
                v => GameSettings.LookSensitivity = v);
            SliderRow(column, "VOLUME", 0f, 1f, GameSettings.MasterVolume, v => GameSettings.MasterVolume = v);

            UiKit.SoftButton(column, "QUIT", () => GameManager.Instance?.Quit());

            _pauseSeed = UiKit.Label(root, "Seed", "", 18, new Color(1f, 1f, 1f, 0.4f), TextAnchor.MiddleCenter, false);
            UiKit.Place(_pauseSeed.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(900f, 30f));
        }

        static void SliderRow(Transform parent, string label, float min, float max, float value, UnityEngine.Events.UnityAction<float> changed)
        {
            var row = UiKit.Node(label + "Row", parent);
            var le = row.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = 320f;
            le.preferredHeight = 56f;
            var v = row.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = 2f;
            v.childControlWidth = false;
            v.childControlHeight = false;
            v.childForceExpandWidth = false;
            v.childForceExpandHeight = false;
            v.childAlignment = TextAnchor.UpperCenter;

            var text = UiKit.Label(row, "Label", UiKit.Spaced(label), 16, new Color(1f, 1f, 1f, 0.6f), TextAnchor.MiddleLeft, false);
            var tle = text.gameObject.AddComponent<LayoutElement>();
            tle.preferredWidth = 320f;
            tle.preferredHeight = 22f;
            text.rectTransform.sizeDelta = new Vector2(320f, 22f);
            UiKit.SoftSlider(row, min, max, value, changed);
        }

        void BuildWin(Transform parent)
        {
            _win = NewScreen(parent, "Win", 1.6f);
            var root = _win.Group.transform;

            var shade = UiKit.Picture(root, "Shade", UiKit.Gradient, new Color(UiKit.Night.r, UiKit.Night.g, UiKit.Night.b, 0.7f));
            UiKit.Stretch(shade.rectTransform);

            var heading = UiKit.Label(root, "Heading", UiKit.Spaced("YOU FOUND THE WAY"), 78, UiKit.Ink, TextAnchor.MiddleCenter);
            UiKit.SoftShadow(heading);
            UiKit.Place(heading.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 170f), new Vector2(1700f, 120f));

            _winStats = UiKit.Label(root, "Stats", "", 30, new Color(UiKit.Mint.r, UiKit.Mint.g, UiKit.Mint.b, 0.95f), TextAnchor.MiddleCenter);
            UiKit.SoftShadow(_winStats);
            UiKit.Place(_winStats.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 84f), new Vector2(1400f, 50f));

            var row = UiKit.Node("Buttons", root);
            UiKit.Place(row, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -30f), new Vector2(1100f, 70f));
            var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 24f;
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = false;
            h.childControlHeight = false;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = false;

            var again = UiKit.SoftButton(row, "PLAY AGAIN", () => GameManager.Instance?.Restart(), true, 300f, 66f);
            UiKit.SoftButton(row, "NEW MAZE", () => GameManager.Instance?.NewMaze(), false, 300f, 66f);
            UiKit.SoftButton(row, "QUIT", () => GameManager.Instance?.Quit(), false, 220f, 66f);
            _win.FirstSelected = again.gameObject;
        }

        void BuildDead(Transform parent)
        {
            _dead = NewScreen(parent, "Dead", 1.6f);
            var root = _dead.Group.transform;

            var veil = UiKit.Picture(root, "Veil", null, new Color(0.10f, 0.0f, 0.05f, 0.40f));
            UiKit.Stretch(veil.rectTransform);
            var shade = UiKit.Picture(root, "Shade", UiKit.Gradient, new Color(UiKit.Night.r, UiKit.Night.g, UiKit.Night.b, 0.75f));
            UiKit.Stretch(shade.rectTransform);

            var heading = UiKit.Label(root, "Heading", UiKit.Spaced("YOU WERE FOUND"), 78, new Color(1f, 0.90f, 0.93f), TextAnchor.MiddleCenter);
            UiKit.SoftShadow(heading);
            UiKit.Place(heading.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 170f), new Vector2(1700f, 120f));

            _deadStats = UiKit.Label(root, "Stats", "", 30, new Color(1f, 0.62f, 0.66f, 0.95f), TextAnchor.MiddleCenter);
            UiKit.SoftShadow(_deadStats);
            UiKit.Place(_deadStats.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 84f), new Vector2(1400f, 50f));

            var row = UiKit.Node("Buttons", root);
            UiKit.Place(row, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -30f), new Vector2(1100f, 70f));
            var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 24f;
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = false;
            h.childControlHeight = false;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = false;

            var again = UiKit.SoftButton(row, "TRY AGAIN", () => GameManager.Instance?.Restart(), true, 300f, 66f);
            UiKit.SoftButton(row, "NEW MAZE", () => GameManager.Instance?.NewMaze(), false, 300f, 66f);
            UiKit.SoftButton(row, "QUIT", () => GameManager.Instance?.Quit(), false, 220f, 66f);
            _dead.FirstSelected = again.gameObject;
        }

        // ---- Events ---------------------------------------------------------------------------------------------

        void OnCountChanged(int collected, int total)
        {
            while (_dots.Count < total) AddDot();
            for (int i = 0; i < _dots.Count; i++)
            {
                bool on = i < collected;
                if (on && !_dots[i].On) _dots[i].Pop = 1f;
                _dots[i].On = on;
            }
            _countLabel.text = total == 0 ? "" : collected + " of " + total;
            if (total > 0 && collected >= total) _countLabel.text = "the gate is open";
            _dotColor = (total > 0 && collected >= total) ? UiKit.Mint : UiKit.Gold;
        }

        void AddDot()
        {
            var rt = UiKit.Node("Dot", _dotRow);
            rt.sizeDelta = new Vector2(20f, 20f);
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = 20f;
            le.preferredHeight = 20f;

            var glow = UiKit.Picture(rt, "Glow", UiKit.SoftCircle, new Color(UiKit.Gold.r, UiKit.Gold.g, UiKit.Gold.b, 0f));
            UiKit.Place(glow.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(64f, 64f));
            var ring = UiKit.Picture(rt, "Ring", UiKit.Circle, new Color(1f, 1f, 1f, 0.18f));
            UiKit.Stretch(ring.rectTransform);
            var fill = UiKit.Picture(rt, "Fill", UiKit.Circle, UiKit.Gold);
            UiKit.Stretch(fill.rectTransform);
            fill.rectTransform.localScale = Vector3.zero;

            _dots.Add(new Dot { Fill = fill, Glow = glow });
        }

        void OnStateChanged(GameState previous, GameState state)
        {
            bool title = state == GameState.Title;
            bool playing = state == GameState.Starting || state == GameState.Playing || state == GameState.Paused;
            _title.Visible = title;
            _hud.Visible = playing;
            _pause.Visible = state == GameState.Paused;
            if (state == GameState.Won) _winShowAt = Time.unscaledTime + 2.6f;
            else
            {
                _win.Visible = false;
                _winShowAt = -1f;
            }
            if (state == GameState.Dead)
            {
                _deadShowAt = Time.unscaledTime + 1.8f;
                var g = GameManager.Instance;
                _deadStats.text = g.Collected + " of " + g.Total + " lights gathered";
            }
            else
            {
                _dead.Visible = false;
                _deadShowAt = -1f;
            }

            bool menu = title || state == GameState.Paused || state == GameState.Won || state == GameState.Dead;
            Cursor.lockState = menu ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = menu;

            if (state == GameState.Paused) Select(_pause);
            else if (title) Select(_title);

            var gm = GameManager.Instance;
            string seed = "seed " + (gm != null ? gm.Seed : 0);
            _seedLabel.text = seed;
            _pauseSeed.text = seed;
        }

        void OnWon()
        {
            var gm = GameManager.Instance;
            int m = Mathf.FloorToInt(gm.Elapsed / 60f), s = Mathf.FloorToInt(gm.Elapsed % 60f);
            _winStats.text = gm.Total + " lights gathered in " + m + ":" + s.ToString("00");
        }

        void Select(Screen s)
        {
            if (s.FirstSelected != null && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(s.FirstSelected);
        }

        public void ShowToast(string message)
        {
            _toast.text = message;
            _toastTimer = 3f;
        }

        void UpdateAbility()
        {
            if (_shield == null) _shield = FindFirstObjectByType<PlayerShield>();
            if (_shield == null) return;

            var t = _shield.Timer;
            _abilityFill.fillAmount = t.Charge;

            Color ring, glow;
            string label = "F";
            float labelAlpha = 1f;
            switch (t.State)
            {
                case AbilityState.Active:
                    ring = new Color(1f, 0.95f, 0.72f, 1f);
                    glow = new Color(UiKit.Gold.r, UiKit.Gold.g, UiKit.Gold.b, 0.75f);
                    break;
                case AbilityState.Recharging:
                    ring = new Color(0.62f, 0.58f, 0.92f, 0.85f);
                    glow = new Color(0f, 0f, 0f, 0f);
                    label = Mathf.CeilToInt(t.SecondsUntilReady).ToString();
                    labelAlpha = 0.55f;
                    break;
                default:
                    ring = UiKit.Gold;
                    glow = new Color(UiKit.Gold.r, UiKit.Gold.g, UiKit.Gold.b, 0.30f + 0.15f * Mathf.Sin(Time.unscaledTime * 3f));
                    break;
            }
            _abilityFill.color = ring;
            _abilityGlow.color = glow;
            _abilityKey.text = label;
            _abilityKey.color = new Color(1f, 1f, 1f, labelAlpha);
        }

        void UpdateStamina(float dt)
        {
            if (_player == null) _player = FindFirstObjectByType<FirstPersonController>();
            if (_player == null) return;

            float s = _player.Stamina;
            _staminaFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(s), 1f);
            _staminaFill.color = _player.Exhausted ? new Color(1f, 0.45f, 0.4f, 1f) : UiKit.Gold;
            float visible = s < 0.995f ? 1f : 0f;
            _staminaGroup.alpha = Mathf.MoveTowards(_staminaGroup.alpha, visible, dt * (visible > 0f ? 6f : 1.2f));
        }

        // ---- Per-frame ------------------------------------------------------------------------------------------

        void Update()
        {
            float dt = Time.unscaledDeltaTime;

            if (_winShowAt > 0f && Time.unscaledTime >= _winShowAt)
            {
                _winShowAt = -1f;
                _win.Visible = true;
                Select(_win);
            }

            if (_deadShowAt > 0f && Time.unscaledTime >= _deadShowAt)
            {
                _deadShowAt = -1f;
                _dead.Visible = true;
                Select(_dead);
            }

            foreach (var s in _screens)
            {
                s.Alpha = Mathf.MoveTowards(s.Alpha, s.Visible ? 1f : 0f, dt * s.Speed);
                s.Group.alpha = s.Alpha * s.Alpha * (3f - 2f * s.Alpha);
                bool live = s.Visible && s.Alpha > 0.6f;
                s.Group.interactable = live;
                s.Group.blocksRaycasts = live;
            }

            var gm = GameManager.Instance;
            if (gm != null)
            {
                int m = Mathf.FloorToInt(gm.Elapsed / 60f), sec = Mathf.FloorToInt(gm.Elapsed % 60f);
                _timeLabel.text = m + ":" + sec.ToString("00");
            }

            foreach (var d in _dots)
            {
                d.Value = Mathf.MoveTowards(d.Value, d.On ? 1f : 0f, dt * 5f);
                d.Pop = Mathf.MoveTowards(d.Pop, 0f, dt * 2.2f);
                float pop = Mathf.Sin(d.Pop * Mathf.PI);
                float scale = Mathf.SmoothStep(0f, 1f, d.Value) * (1f + 0.55f * pop);
                d.Fill.rectTransform.localScale = new Vector3(scale, scale, 1f);
                d.Fill.color = _dotColor;
                d.Glow.color = new Color(_dotColor.r, _dotColor.g, _dotColor.b, 0.5f * d.Value + 0.5f * pop);
            }

            UpdateStamina(dt);
            UpdateAbility();

            if (_toastTimer > 0f)
            {
                _toastTimer -= dt;
                float a = Mathf.Clamp01(Mathf.Min(_toastTimer / 0.6f, (3f - _toastTimer) / 0.25f));
                _toast.color = new Color(1f, 1f, 1f, a);
            }
        }
    }
}
