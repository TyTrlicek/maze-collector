using UnityEngine;

namespace MazeCollector
{
    /// <summary>
    /// Drives the single camera. It slowly orbits above the maze on the title and win screens, and glides
    /// down into the player's eyes when a run begins. All transitions are eased blends between two poses.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class CameraRig : MonoBehaviour
    {
        public enum Mode { Orbit, Follow }

        [SerializeField] FirstPersonController player;

        [Header("Orbit view")]
        public float orbitSpeed = 0.07f;
        public float orbitFov = 58f;
        public float orbitFogDensity = 0.016f;

        [Header("Follow view")]
        public float followFov = 72f;
        public float sprintFovKick = 7f;
        public float followFogDensity = 0.028f;

        Camera _cam;
        Mode _mode = Mode.Orbit;
        Vector3 _center;
        float _radius = 34f, _height = 24f, _angle = 0.6f;

        Vector3 _fromPos;
        Quaternion _fromRot;
        float _fromFov, _fromFog;
        float _blend = 1f, _blendDuration = 1f;
        float _shake;

        public Mode CurrentMode => _mode;

        /// <summary>A short, decaying shake. 1 is a firm jolt.</summary>
        public void Kick(float strength) => _shake = Mathf.Max(_shake, strength);

        void Awake()
        {
            _cam = GetComponent<Camera>();
        }

        public void Bind(FirstPersonController controller) => player = controller;

        public void ConfigureOrbit(Vector3 center, float radius, float height)
        {
            _center = center;
            _radius = radius;
            _height = height;
            SnapToTarget();
        }

        public void BlendTo(Mode mode, float duration)
        {
            if (_cam == null) _cam = GetComponent<Camera>();
            _fromPos = transform.position;
            _fromRot = transform.rotation;
            _fromFov = _cam.fieldOfView;
            _fromFog = RenderSettings.fogDensity;
            _mode = mode;
            _blendDuration = Mathf.Max(0.01f, duration);
            _blend = 0f;
        }

        /// <summary>Jumps straight to the current target pose without blending. Used on startup and in tests.</summary>
        public void SnapToTarget()
        {
            if (_cam == null) _cam = GetComponent<Camera>();
            Target(out var pos, out var rot, out float fov, out float fog);
            transform.SetPositionAndRotation(pos, rot);
            _cam.fieldOfView = fov;
            RenderSettings.fogDensity = fog;
            _blend = 1f;
        }

        void Target(out Vector3 pos, out Quaternion rot, out float fov, out float fog)
        {
            if (_mode == Mode.Orbit || player == null)
            {
                pos = _center + new Vector3(Mathf.Cos(_angle) * _radius, _height, Mathf.Sin(_angle) * _radius);
                rot = Quaternion.LookRotation((_center - pos).normalized, Vector3.up);
                fov = orbitFov;
                fog = orbitFogDensity;
            }
            else
            {
                pos = player.EyePosition;
                rot = player.EyeRotation;
                fov = followFov + sprintFovKick * player.SprintBlend;
                fog = followFogDensity;
            }
        }

        void LateUpdate()
        {
            _angle += orbitSpeed * Time.unscaledDeltaTime;
            Target(out var pos, out var rot, out float fov, out float fog);

            if (_blend < 1f)
            {
                _blend = Mathf.Min(1f, _blend + Time.unscaledDeltaTime / _blendDuration);
                float e = _blend * _blend * (3f - 2f * _blend);
                e = e * e * (3f - 2f * e) * 0.5f + e * 0.5f; // a touch more ease at both ends
                pos = Vector3.Lerp(_fromPos, pos, e);
                rot = Quaternion.Slerp(_fromRot, rot, e);
                fov = Mathf.Lerp(_fromFov, fov, e);
                fog = Mathf.Lerp(_fromFog, fog, e);
            }

            if (_shake > 0f && _mode == Mode.Follow)
            {
                float t = Time.unscaledTime * 28f;
                var jolt = new Vector3(Mathf.PerlinNoise(t, 0.3f) - 0.5f, Mathf.PerlinNoise(t, 7.1f) - 0.5f, Mathf.PerlinNoise(t, 13.7f) - 0.5f);
                rot *= Quaternion.Euler(jolt.x * 5f * _shake, jolt.y * 5f * _shake, jolt.z * 6f * _shake);
                pos += rot * Vector3.up * (jolt.y * 0.05f * _shake);
            }
            _shake = Mathf.MoveTowards(_shake, 0f, Time.unscaledDeltaTime * 1.6f);

            transform.SetPositionAndRotation(pos, rot);
            _cam.fieldOfView = fov;
            RenderSettings.fogDensity = fog;
        }
    }
}
