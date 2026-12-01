using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MazeCollector
{
    /// <summary>
    /// A short-lived shield on the F key (or B / right bumper on a controller). While it is up the enemy cannot
    /// kill the player; it keeps chasing. After it ends there is a long recharge. A hexagonal force field is drawn
    /// around the player, seen from inside through the camera.
    /// </summary>
    public sealed class PlayerShield : MonoBehaviour
    {
        [SerializeField] Material fieldMaterial;

        [Header("Timing (seconds)")]
        public float duration = 3f;
        public float cooldown = 20f;

        [Header("Bubble")]
        public float radius = 1.7f;
        public float centreHeight = 1.1f;

        AbilityTimer _timer;
        InputAction _use;
        Transform _bubble;
        MeshRenderer _renderer;
        MaterialPropertyBlock _block;
        float _show, _hit;
        Vector3 _hitDir = Vector3.forward;

        static readonly int Strength = Shader.PropertyToID("_Strength");
        static readonly int HitId = Shader.PropertyToID("_Hit");
        static readonly int HitDirId = Shader.PropertyToID("_HitDir");

        public AbilityTimer Timer => _timer;
        public bool IsActive => _timer != null && _timer.IsActive;

        public event Action Activated;
        public event Action Ended;
        public event Action BecameReady;

        void Awake()
        {
            _timer = new AbilityTimer(duration, cooldown);
            _timer.Activated += () => Activated?.Invoke();
            _timer.Ended += () => Ended?.Invoke();
            _timer.BecameReady += () => BecameReady?.Invoke();

            _use = new InputAction("Shield", InputActionType.Button);
            _use.AddBinding("<Keyboard>/f");
            _use.AddBinding("<Gamepad>/buttonEast");
            _use.AddBinding("<Gamepad>/rightShoulder");
            _use.performed += _ => Use();

            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "ForceField";
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, centreHeight, 0f);
            go.transform.localScale = Vector3.one * radius * 2f;
            _renderer = go.GetComponent<MeshRenderer>();
            _renderer.sharedMaterial = fieldMaterial;
            _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _renderer.enabled = false;
            _bubble = go.transform;
            _block = new MaterialPropertyBlock();
        }

        void OnEnable() => _use?.Enable();
        void OnDisable() => _use?.Disable();
        void OnDestroy() => _use?.Dispose();

        /// <summary>Tries to raise the shield. Only works while a run is in progress.</summary>
        public bool Use()
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.State != GameState.Playing) return false;
            return _timer.TryActivate();
        }

        void Update()
        {
            float dt = Time.deltaTime;
            _timer.Tick(dt);

            var gm = GameManager.Instance;
            if (gm != null && gm.State != GameState.Playing && gm.State != GameState.Paused && _timer.IsActive)
            {
                // The run ended (won or died): drop the shield.
                _timer.Reset();
            }

            float target = _timer.IsActive ? 1f : 0f;
            _show = Mathf.MoveTowards(_show, target, dt * (target > 0f ? 5f : 3.2f));

            bool visible = _show > 0.01f;
            _renderer.enabled = visible;
            if (!visible) return;

            // Pop in with a little overshoot, and breathe slowly.
            float e = _show * _show * (3f - 2f * _show);
            float pop = 0.55f + 0.45f * e + (target > 0f ? 0.06f * Mathf.Sin(_show * Mathf.PI) : 0f);
            float breathe = 1f + 0.015f * Mathf.Sin(Time.time * 2.2f);
            _bubble.localScale = Vector3.one * radius * 2f * pop * breathe;

            // Blink in the last moments as a warning.
            float strength = e;
            if (_timer.IsActive && _timer.SecondsLeftActive < 0.8f)
                strength *= 0.65f + 0.35f * Mathf.Sin(Time.time * 26f);

            UpdateHit(dt);
            _block.SetFloat(Strength, strength);
            _block.SetFloat(HitId, _hit);
            _block.SetVector(HitDirId, _hitDir);
            _renderer.SetPropertyBlock(_block);
        }

        void UpdateHit(float dt)
        {
            var enemy = Enemy.Current;
            if (enemy != null && enemy.isActiveAndEnabled && _timer.IsActive)
            {
                var centre = transform.position + Vector3.up * centreHeight;
                var toEnemy = enemy.transform.position + Vector3.up * 1.2f - centre;
                if (toEnemy.magnitude < radius + 1.1f)
                {
                    _hitDir = toEnemy.normalized;
                    _hit = Mathf.MoveTowards(_hit, 1f, dt * 6f);
                    return;
                }
            }
            _hit = Mathf.MoveTowards(_hit, 0f, dt * 2.5f);
        }
    }
}
