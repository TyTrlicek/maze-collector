using UnityEngine;

namespace MazeCollector
{
    /// <summary>
    /// A floating light. It registers with GameManager when it appears and calls Collect() when the player
    /// touches it. Its look (orb, halo, sparkles, light) is assembled here from the materials on the prefab.
    /// </summary>
    [RequireComponent(typeof(SphereCollider), typeof(Rigidbody))]
    public sealed class Collectible : MonoBehaviour
    {
        [SerializeField] Material orbMaterial;
        [SerializeField] Material glowMaterial;
        [SerializeField] Material beamMaterial;
        [SerializeField] Color color = new Color(1f, 0.78f, 0.38f);
        [SerializeField] float hoverHeight = 1.25f;

        Transform _orb;
        Transform _haloRoot;
        MeshRenderer[] _beams;
        MaterialPropertyBlock _beamBlock;
        static readonly int Tint = Shader.PropertyToID("_Tint");
        Light _light;
        float _phase;
        bool _collected;

        void Awake()
        {
            _phase = Random.value * 10f;

            var sphere = GetComponent<SphereCollider>();
            sphere.isTrigger = true;
            sphere.radius = 0.75f;
            sphere.center = new Vector3(0f, hoverHeight, 0f);
            var body = GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;

            var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            orb.name = "Orb";
            Destroy(orb.GetComponent<Collider>());
            orb.transform.SetParent(transform, false);
            orb.transform.localPosition = new Vector3(0f, hoverHeight, 0f);
            orb.transform.localScale = Vector3.one * 0.34f;
            var mr = orb.GetComponent<MeshRenderer>();
            mr.sharedMaterial = orbMaterial;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _orb = orb.transform;

            var haloGo = new GameObject("HaloRoot");
            haloGo.transform.SetParent(transform, false);
            haloGo.transform.localPosition = new Vector3(0f, hoverHeight, 0f);
            _haloRoot = haloGo.transform;
            ParticleFactory.Halo(_haloRoot, glowMaterial, new Color(color.r, color.g, color.b, 0.55f), 1.7f, Vector3.zero);
            ParticleFactory.Sparkles(_haloRoot, glowMaterial, new Color(1f, 0.9f, 0.65f, 0.9f), 0.35f, 9f, Vector3.zero);

            // A soft golden shaft rising above the walls, so the lights can be seen from across the maze.
            if (beamMaterial != null)
            {
                _beamBlock = new MaterialPropertyBlock();
                var beamRoot = new GameObject("SkyBeam").transform;
                beamRoot.SetParent(transform, false);
                beamRoot.localPosition = new Vector3(0f, hoverHeight, 0f);
                _beams = new MeshRenderer[2];
                for (int i = 0; i < 2; i++)
                {
                    var q = new GameObject("BeamQuad" + i);
                    q.transform.SetParent(beamRoot, false);
                    q.transform.localRotation = Quaternion.Euler(0f, 90f * i, 0f);
                    q.AddComponent<MeshFilter>().sharedMesh = ProceduralMesh.StandingQuad(1.5f, 20f);
                    _beams[i] = q.AddComponent<MeshRenderer>();
                    _beams[i].sharedMaterial = beamMaterial;
                    _beams[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }

            var lightGo = new GameObject("Light");
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.localPosition = new Vector3(0f, hoverHeight, 0f);
            _light = lightGo.AddComponent<Light>();
            _light.type = LightType.Point;
            _light.color = Color.Lerp(color, Color.white, 0.2f);
            _light.range = 7.5f;
            _light.intensity = 2.4f;
            _light.shadows = LightShadows.None;
        }

        void Start()
        {
            if (GameManager.Instance != null) GameManager.Instance.Register();
        }

        void Update()
        {
            float t = Time.time + _phase;
            float bob = Mathf.Sin(t * 1.5f) * 0.13f;
            _orb.localPosition = new Vector3(0f, hoverHeight + bob, 0f);
            _haloRoot.localPosition = _orb.localPosition;
            _orb.Rotate(0f, 38f * Time.deltaTime, 0f, Space.Self);

            float breath = 1f + 0.09f * Mathf.Sin(t * 2.1f);
            _haloRoot.localScale = Vector3.one * breath;
            _light.intensity = 2.4f * (0.9f + 0.1f * Mathf.Sin(t * 2.1f));

            if (_beams != null)
            {
                float pulse = 0.85f + 0.15f * Mathf.Sin(t * 1.3f);
                _beamBlock.SetColor(Tint, new Color(color.r, color.g, color.b, 1f) * (0.60f * pulse));
                foreach (var b in _beams) b.SetPropertyBlock(_beamBlock);
            }
        }

        void OnTriggerEnter(Collider other)
        {
            if (_collected || !other.CompareTag("Player")) return;
            var gm = GameManager.Instance;
            if (gm == null || gm.State != GameState.Playing) return;

            _collected = true;
            gm.Collect();
            if (AudioDirector.Instance != null) AudioDirector.Instance.PlayPickup(gm.Collected - 1);
            ParticleFactory.Burst(_orb.position, glowMaterial, new Color(1f, 0.82f, 0.5f, 1f), 46, 3.2f, 0.12f);
            Destroy(gameObject);
        }
    }
}
