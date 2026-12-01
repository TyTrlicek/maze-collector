using UnityEngine;

namespace MazeCollector
{
    /// <summary>
    /// A glowing ring set into the far wall of the exit cell. It starts dim and closed; once every light has been
    /// gathered it blooms, throws a beam into the sky, and winning is just a step through it.
    /// </summary>
    [RequireComponent(typeof(BoxCollider), typeof(Rigidbody))]
    public sealed class ExitPortal : MonoBehaviour
    {
        [SerializeField] Material ringMaterial;
        [SerializeField] Material glowMaterial;
        [SerializeField] Material beamMaterial;

        static readonly Color LockedColor = new Color(0.55f, 0.42f, 0.95f);
        static readonly Color OpenColor = new Color(0.30f, 1.0f, 0.88f);

        MeshRenderer _ring, _disc;
        MeshRenderer[] _beams;
        Light _light;
        ParticleSystem _swirl;
        MaterialPropertyBlock _ringBlock, _discBlock, _beamBlock;
        float _glow;
        float _winFlare;
        float _lastToast = -10f;

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        static readonly int Tint = Shader.PropertyToID("_Tint");

        const float Radius = 0.95f;
        const float CentreHeight = 1.25f;

        void Awake()
        {
            var box = GetComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(2.0f, 2.6f, 1.3f);
            box.center = new Vector3(0f, 1.3f, 0f);
            var body = GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;

            _ringBlock = new MaterialPropertyBlock();
            _discBlock = new MaterialPropertyBlock();
            _beamBlock = new MaterialPropertyBlock();

            // Ring
            var ring = new GameObject("Ring");
            ring.transform.SetParent(transform, false);
            ring.transform.localPosition = new Vector3(0f, CentreHeight, 0f);
            ring.AddComponent<MeshFilter>().sharedMesh = ProceduralMesh.Torus(Radius, 0.07f);
            _ring = ring.AddComponent<MeshRenderer>();
            _ring.sharedMaterial = ringMaterial;
            _ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Soft glowing disc inside the ring
            var disc = new GameObject("Disc");
            disc.transform.SetParent(transform, false);
            disc.transform.localPosition = new Vector3(0f, CentreHeight, 0f);
            disc.AddComponent<MeshFilter>().sharedMesh = ProceduralMesh.CentredQuad(Radius * 2.1f);
            _disc = disc.AddComponent<MeshRenderer>();
            _disc.sharedMaterial = glowMaterial;
            _disc.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Beam: two crossed quads reaching well above the walls.
            var beamRoot = new GameObject("Beam");
            beamRoot.transform.SetParent(transform, false);
            beamRoot.transform.localPosition = new Vector3(0f, 0.2f, 0f);
            _beams = new MeshRenderer[2];
            for (int i = 0; i < 2; i++)
            {
                var b = new GameObject("BeamQuad" + i);
                b.transform.SetParent(beamRoot.transform, false);
                b.transform.localRotation = Quaternion.Euler(0f, 90f * i, 0f);
                b.AddComponent<MeshFilter>().sharedMesh = ProceduralMesh.StandingQuad(2.4f, 26f);
                _beams[i] = b.AddComponent<MeshRenderer>();
                _beams[i].sharedMaterial = beamMaterial;
                _beams[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            var lightGo = new GameObject("Light");
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.localPosition = new Vector3(0f, CentreHeight, 0.6f);
            _light = lightGo.AddComponent<Light>();
            _light.type = LightType.Point;
            _light.range = 6.5f;
            _light.shadows = LightShadows.None;

            _swirl = ParticleFactory.Swirl(transform, glowMaterial, new Color(1f, 1f, 1f, 0.9f), Radius, new Vector3(0f, CentreHeight, 0.02f));

            Apply(0f);
        }

        void OnEnable()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            gm.CountChanged += OnCountChanged;
            gm.Won += OnWon;
        }

        void OnDisable()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            gm.CountChanged -= OnCountChanged;
            gm.Won -= OnWon;
        }

        void OnCountChanged(int collected, int total)
        {
            if (total > 0 && collected >= total) GameEvents.ShowToast("The gate is open");
        }

        void OnWon() => _winFlare = 1f;

        void Update()
        {
            var gm = GameManager.Instance;
            float target = (gm != null && gm.AllCollected) ? 1f : 0f;
            _glow = Mathf.MoveTowards(_glow, target, Time.deltaTime * 0.55f);
            _winFlare = Mathf.MoveTowards(_winFlare, 0f, Time.deltaTime * 0.25f);
            Apply(Time.time);
        }

        void Apply(float time)
        {
            float e = _glow * _glow * (3f - 2f * _glow);
            float pulse = 1f + 0.12f * Mathf.Sin(time * 2.4f) * e;
            var col = Color.Lerp(LockedColor, OpenColor, e);

            // HDR emission: dim and violet while locked, bright cyan when open.
            float emission = Mathf.Lerp(0.7f, 1.6f, e) * pulse + _winFlare * 1.0f;
            _ringBlock.SetColor(BaseColor, col * 0.35f);
            _ringBlock.SetColor(EmissionColor, col * emission);
            _ring.SetPropertyBlock(_ringBlock);

            _discBlock.SetColor(Tint, col * Mathf.Lerp(0.15f, 0.55f, e) * (1f + _winFlare));
            _disc.SetPropertyBlock(_discBlock);

            _beamBlock.SetColor(Tint, col * (0.85f * e * pulse + _winFlare * 0.6f));
            foreach (var b in _beams)
            {
                b.enabled = e > 0.01f;
                b.SetPropertyBlock(_beamBlock);
            }

            _light.color = col;
            _light.intensity = Mathf.Lerp(0.9f, 2.0f, e) * pulse + _winFlare * 3f;

            if (_swirl != null)
            {
                var main = _swirl.main;
                main.startColor = new Color(col.r, col.g, col.b, 0.9f);
                var em = _swirl.emission;
                em.rateOverTime = Mathf.Lerp(6f, 34f, e);
            }
        }

        void OnTriggerEnter(Collider other)
        {
            if (!other.CompareTag("Player")) return;
            var gm = GameManager.Instance;
            if (gm == null || gm.State != GameState.Playing) return;

            if (gm.TryWin()) return;

            if (Time.time - _lastToast > 2.5f)
            {
                _lastToast = Time.time;
                int left = gm.Total - gm.Collected;
                GameEvents.ShowToast(left == 1 ? "One light still to find" : left + " lights still to find");
                if (AudioDirector.Instance != null) AudioDirector.Instance.PlayLocked();
            }
        }
    }
}
