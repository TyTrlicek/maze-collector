using UnityEngine;

namespace MazeCollector
{
    /// <summary>A small standing lantern with a gently flickering warm light.</summary>
    public sealed class Lamp : MonoBehaviour
    {
        [SerializeField] Material postMaterial;
        [SerializeField] Material lanternMaterial;
        [SerializeField] Material glowMaterial;
        /// <summary>Set right after instantiating, before the first frame. Each maze zone has its own lamp colour.</summary>
        public Color color = new Color(1f, 0.66f, 0.34f);

        const float Height = 1.15f;

        Light _light;
        Transform _halo;
        float _phase;

        void Start()
        {
            _phase = Random.value * 100f;

            var post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            post.name = "Post";
            Destroy(post.GetComponent<Collider>());
            post.transform.SetParent(transform, false);
            post.transform.localPosition = new Vector3(0f, Height * 0.5f, 0f);
            post.transform.localScale = new Vector3(0.07f, Height * 0.5f, 0.07f);
            post.GetComponent<MeshRenderer>().sharedMaterial = postMaterial;

            var lantern = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            lantern.name = "Lantern";
            Destroy(lantern.GetComponent<Collider>());
            lantern.transform.SetParent(transform, false);
            lantern.transform.localPosition = new Vector3(0f, Height + 0.12f, 0f);
            lantern.transform.localScale = Vector3.one * 0.26f;
            var mr = lantern.GetComponent<MeshRenderer>();
            mr.sharedMaterial = lanternMaterial;
            var block = new MaterialPropertyBlock();
            block.SetColor("_EmissionColor", Color.Lerp(color, Color.white, 0.35f) * 2.2f);
            block.SetColor("_BaseColor", Color.Lerp(color, Color.white, 0.5f));
            mr.SetPropertyBlock(block);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var haloGo = new GameObject("HaloRoot");
            haloGo.transform.SetParent(transform, false);
            haloGo.transform.localPosition = new Vector3(0f, Height + 0.12f, 0f);
            _halo = haloGo.transform;
            ParticleFactory.Halo(_halo, glowMaterial, new Color(color.r, color.g, color.b, 0.5f), 1.9f, Vector3.zero);

            var lightGo = new GameObject("Light");
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.localPosition = new Vector3(0f, Height + 0.2f, 0f);
            _light = lightGo.AddComponent<Light>();
            _light.type = LightType.Point;
            _light.color = color;
            _light.range = 10f;
            _light.intensity = 3.2f;
            _light.shadows = LightShadows.None;
        }

        void Update()
        {
            float t = Time.time * 1.7f + _phase;
            float flicker = 0.9f + 0.07f * Mathf.Sin(t * 2.3f) + 0.05f * Mathf.Sin(t * 5.7f + 1.3f);
            _light.intensity = 3.2f * flicker;
            _halo.localScale = Vector3.one * (0.95f + 0.1f * flicker);
        }
    }
}
