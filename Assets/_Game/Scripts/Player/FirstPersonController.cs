using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MazeCollector
{
    /// <summary>
    /// Smooth first-person movement on a CharacterController. Movement eases in and out, the eye bobs very gently,
    /// and sprinting widens the field of view. The CameraRig reads the eye pose from here.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class FirstPersonController : MonoBehaviour
    {
        [Header("Movement")]
        public float walkSpeed = 3.4f;
        public float sprintSpeed = 5.8f;
        [Tooltip("Higher is snappier. Lower feels floaty.")]
        public float responsiveness = 9f;
        public float gravity = 20f;

        [Header("Look")]
        public float gamepadLookSpeed = 150f;
        public float maxPitch = 82f;

        [Header("Eye")]
        public float eyeHeight = 1.65f;
        public float bobHeight = 0.028f;
        public float bobSway = 0.018f;
        public float strideLength = 2.2f;

        [Header("Stamina")]
        public float sprintSeconds = 3.5f;
        public float regenPerSecond = 0.22f;
        public float regenDelay = 0.8f;
        [Range(0f, 1f)] public float exhaustedUntil = 0.3f;

        CharacterController _cc;
        InputAction _move, _lookMouse, _lookPad, _sprint;
        Vector3 _velocity;
        float _verticalVelocity;
        float _yaw, _pitch;
        float _bobPhase, _bobAmount, _strideDistance, _sprintBlend;
        bool _stepFlip;
        float _regenWait;
        bool _exhausted;

        /// <summary>When false the player stands still and ignores input.</summary>
        public bool ControlEnabled { get; set; }

        public float SprintBlend => _sprintBlend;

        /// <summary>1 when fresh, 0 when spent. Sprinting drains it; it refills while you walk or stand.</summary>
        public float Stamina { get; private set; } = 1f;

        /// <summary>True from running out until stamina recovers a little, so sprint cannot be tapped on and off.</summary>
        public bool Exhausted => _exhausted;

        public float HorizontalSpeed => new Vector3(_velocity.x, 0f, _velocity.z).magnitude;

        public event Action<bool> Stepped;

        public Vector3 EyePosition
        {
            get
            {
                var bob = new Vector3(Mathf.Sin(_bobPhase * 0.5f) * bobSway, Mathf.Sin(_bobPhase) * bobHeight, 0f) * _bobAmount;
                return transform.position + Vector3.up * eyeHeight + transform.rotation * bob;
            }
        }

        public Quaternion EyeRotation => Quaternion.Euler(_pitch, _yaw, Mathf.Sin(_bobPhase * 0.5f) * 0.35f * _bobAmount);

        void Awake()
        {
            _cc = GetComponent<CharacterController>();

            _move = new InputAction("Move", InputActionType.Value, expectedControlType: "Vector2");
            _move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            _move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
            _move.AddBinding("<Gamepad>/leftStick");

            _lookMouse = new InputAction("LookMouse", InputActionType.Value, "<Mouse>/delta", expectedControlType: "Vector2");
            _lookPad = new InputAction("LookPad", InputActionType.Value, "<Gamepad>/rightStick", expectedControlType: "Vector2");

            _sprint = new InputAction("Sprint", InputActionType.Button);
            _sprint.AddBinding("<Keyboard>/leftShift");
            _sprint.AddBinding("<Keyboard>/rightShift");
            _sprint.AddBinding("<Gamepad>/leftStickPress");
        }

        void OnEnable()
        {
            _move.Enable();
            _lookMouse.Enable();
            _lookPad.Enable();
            _sprint.Enable();
        }

        void OnDisable()
        {
            _move.Disable();
            _lookMouse.Disable();
            _lookPad.Disable();
            _sprint.Disable();
        }

        void OnDestroy()
        {
            _move?.Dispose();
            _lookMouse?.Dispose();
            _lookPad?.Dispose();
            _sprint?.Dispose();
        }

        /// <summary>Places the player instantly and faces the given world yaw (degrees).</summary>
        public void Teleport(Vector3 position, float yawDegrees, float pitchDegrees = 0f)
        {
            if (_cc == null) _cc = GetComponent<CharacterController>();
            bool was = _cc.enabled;
            _cc.enabled = false;
            transform.position = position;
            _cc.enabled = was;
            _velocity = Vector3.zero;
            _verticalVelocity = 0f;
            _yaw = yawDegrees;
            _pitch = pitchDegrees;
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            Vector2 moveInput = Vector2.zero;
            bool sprinting = false;

            if (ControlEnabled)
            {
                var mouse = _lookMouse.ReadValue<Vector2>();
                var pad = _lookPad.ReadValue<Vector2>();
                float sens = GameSettings.LookSensitivity;
                _yaw += mouse.x * sens + pad.x * gamepadLookSpeed * dt;
                _pitch = Mathf.Clamp(_pitch - mouse.y * sens - pad.y * gamepadLookSpeed * dt, -maxPitch, maxPitch);

                moveInput = Vector2.ClampMagnitude(_move.ReadValue<Vector2>(), 1f);
                sprinting = _sprint.IsPressed() && moveInput.y > -0.1f && moveInput.sqrMagnitude > 0.01f && !_exhausted && Stamina > 0f;
            }

            if (sprinting)
            {
                Stamina -= dt / sprintSeconds;
                _regenWait = regenDelay;
                if (Stamina <= 0f)
                {
                    Stamina = 0f;
                    _exhausted = true;
                    sprinting = false;
                }
            }
            else
            {
                _regenWait -= dt;
                if (_regenWait <= 0f) Stamina = Mathf.Min(1f, Stamina + regenPerSecond * dt);
                if (_exhausted && Stamina >= exhaustedUntil) _exhausted = false;
            }


            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);

            float speed = sprinting ? sprintSpeed : walkSpeed;
            var desired = (transform.forward * moveInput.y + transform.right * moveInput.x) * speed;
            float k = 1f - Mathf.Exp(-responsiveness * dt);
            _velocity = Vector3.Lerp(_velocity, desired, k);

            if (_cc.isGrounded) _verticalVelocity = -2f;
            else _verticalVelocity -= gravity * dt;

            _cc.Move((_velocity + Vector3.up * _verticalVelocity) * dt);

            float planar = HorizontalSpeed;
            _sprintBlend = Mathf.MoveTowards(_sprintBlend, sprinting ? 1f : 0f, dt * 4f);
            _bobAmount = Mathf.Lerp(_bobAmount, Mathf.Clamp01(planar / walkSpeed), 1f - Mathf.Exp(-8f * dt));
            _bobPhase += planar * dt * (sprinting ? 3.1f : 3.4f);

            _strideDistance += planar * dt;
            if (_strideDistance >= strideLength)
            {
                _strideDistance -= strideLength;
                _stepFlip = !_stepFlip;
                Stepped?.Invoke(_stepFlip);
            }
        }
    }
}
