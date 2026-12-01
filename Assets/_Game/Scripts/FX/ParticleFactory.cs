using UnityEngine;

namespace MazeCollector
{
    /// <summary>Builds the handful of particle systems the game uses, all with the additive Glow material.</summary>
    public static class ParticleFactory
    {
        static ParticleSystem Begin(Transform parent, string name, Material material, Vector3 localPosition, out ParticleSystemRenderer renderer)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return ps;
        }

        static Gradient FadeInOut(Color color, float peakAlpha)
        {
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(color, 0f), new GradientColorKey(color, 1f) },
                new[]
                {
                    new GradientAlphaKey(0f, 0f), new GradientAlphaKey(peakAlpha, 0.25f),
                    new GradientAlphaKey(peakAlpha, 0.7f), new GradientAlphaKey(0f, 1f)
                });
            return g;
        }

        /// <summary>One large soft sprite that sits still. Scale its transform to make it breathe.</summary>
        public static ParticleSystem Halo(Transform parent, Material material, Color color, float size, Vector3 localPosition)
        {
            var ps = Begin(parent, "Halo", material, localPosition, out _);
            var main = ps.main;
            main.loop = false;
            main.duration = 1f;
            main.startLifetime = 100000f;
            main.startSpeed = 0f;
            main.startSize = size;
            main.startColor = color;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = 1;
            main.playOnAwake = true;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)1) });

            var shape = ps.shape;
            shape.enabled = false;

            ps.Play();
            return ps;
        }

        /// <summary>Tiny motes that drift upward around a point.</summary>
        public static ParticleSystem Sparkles(Transform parent, Material material, Color color, float radius, float rate, Vector3 localPosition)
        {
            var ps = Begin(parent, "Sparkles", material, localPosition, out _);
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.25f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.08f);
            main.startColor = color;
            main.gravityModifier = -0.02f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 60;

            var emission = ps.emission;
            emission.rateOverTime = rate;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = radius;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = new ParticleSystem.MinMaxGradient(FadeInOut(Color.white, 1f));

            ps.Play();
            return ps;
        }

        /// <summary>A one-shot radial burst that cleans itself up.</summary>
        public static GameObject Burst(Vector3 position, Material material, Color color, int count, float speed, float size)
        {
            var root = new GameObject("Burst");
            root.transform.position = position;

            var ps = Begin(root.transform, "Particles", material, Vector3.zero, out _);
            var main = ps.main;
            main.loop = false;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.4f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
            main.startColor = color;
            main.gravityModifier = 0.15f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = count + 8;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.1f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = new ParticleSystem.MinMaxGradient(FadeInOut(Color.white, 1f));

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.2f)));

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.speedModifier = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.05f)));

            var lightGo = new GameObject("Flash");
            lightGo.transform.SetParent(root.transform, false);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = 5f;
            light.range = 8f;
            light.shadows = LightShadows.None;
            lightGo.AddComponent<LightFade>().duration = 0.9f;

            ps.Play();
            Object.Destroy(root, 2.5f);
            return root;
        }

        /// <summary>Slow drifting fireflies filling the whole maze, for depth and life.</summary>
        public static ParticleSystem Fireflies(Transform parent, Material material, Vector3 centre, Vector3 area, int count)
        {
            var ps = Begin(parent, "Fireflies", material, centre, out _);
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(9f, 16f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1f, 0.82f, 0.45f, 0.9f), new Color(0.65f, 0.6f, 1f, 0.8f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = count;
            main.prewarm = true;

            var emission = ps.emission;
            emission.rateOverTime = count / 12f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = area;

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.35f;
            noise.frequency = 0.18f;
            noise.scrollSpeed = 0.15f;
            noise.damping = true;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = new ParticleSystem.MinMaxGradient(FadeInOut(Color.white, 1f));

            ps.Play();
            return ps;
        }

        /// <summary>Particles that spiral slowly around the exit ring.</summary>
        public static ParticleSystem Swirl(Transform parent, Material material, Color color, float radius, Vector3 localPosition)
        {
            var ps = Begin(parent, "Swirl", material, localPosition, out _);
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.6f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
            main.startColor = color;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 90;

            var emission = ps.emission;
            emission.rateOverTime = 28f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = radius;
            shape.radiusThickness = 0.15f;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.orbitalZ = 1.4f;
            vel.radial = -0.18f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = new ParticleSystem.MinMaxGradient(FadeInOut(Color.white, 1f));

            ps.Play();
            return ps;
        }
    }

    /// <summary>Fades a light to nothing, then removes it.</summary>
    public sealed class LightFade : MonoBehaviour
    {
        public float duration = 1f;
        Light _light;
        float _start, _t;

        void Awake()
        {
            _light = GetComponent<Light>();
            _start = _light.intensity;
        }

        void Update()
        {
            if (_light == null) return;
            _t += Time.deltaTime / duration;
            _light.intensity = Mathf.Lerp(_start, 0f, _t * _t);
            if (_t >= 1f)
            {
                Destroy(_light);
                Destroy(this);
            }
        }
    }
}
