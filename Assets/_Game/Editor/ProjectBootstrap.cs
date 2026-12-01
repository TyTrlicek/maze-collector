using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace MazeCollector.Editor
{
    /// <summary>
    /// One menu command that (re)creates every generated asset: textures, materials, volume profiles, prefabs and the
    /// Main scene. It is safe to run repeatedly. Hand-tweaked GameConfig values are kept.
    /// </summary>
    public static class ProjectBootstrap
    {
        const string Root = "Assets/_Game";
        const string Textures = Root + "/Textures";
        const string Materials = Root + "/Materials";
        const string Prefabs = Root + "/Prefabs";
        const string Settings = Root + "/Settings";
        const string ScenePath = Root + "/Scenes/Main.unity";

        // Palette: a moonlit lavender night with warm lights.
        static readonly Color FogColor = new Color(0.115f, 0.100f, 0.235f);
        static readonly Color Gold = new Color(1f, 0.78f, 0.38f);
        static readonly Color Amber = new Color(1f, 0.64f, 0.32f);

        [MenuItem("Maze Collector/Build Assets and Scene")]
        public static void BuildAll()
        {
            EnsureFolders();
            BuildTextures();
            var mats = BuildMaterials();
            var config = BuildConfig();
            var profiles = BuildProfiles();
            var prefabs = BuildPrefabs(mats);
            BuildScene(mats, config, profiles, prefabs);
            ApplyProjectSettings();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Maze Collector: assets and scene built.");
        }

        static void EnsureFolders()
        {
            foreach (var f in new[] { Textures, Materials, Prefabs, Settings, Root + "/Scenes" })
                Directory.CreateDirectory(f);
            AssetDatabase.Refresh();
        }

        // ---- Textures -------------------------------------------------------------------------------------------

        static string WallTexName(int style, bool accent) => "Wall_" + TextureFactory.WallStyleNames[style] + (accent ? "_Accent" : "");

        static void BuildTextures()
        {
            // Remove the single-style textures and materials from earlier versions.
            foreach (var old in new[] { Textures + "/Wall_Albedo.png", Textures + "/Wall_Normal.png", Textures + "/Floor_Albedo.png",
                                        Textures + "/Floor_Normal.png", Materials + "/Wall.mat", Materials + "/Floor.mat" })
                if (File.Exists(old)) AssetDatabase.DeleteAsset(old);

            for (int style = 0; style < TextureFactory.WallStyleCount; style++)
            for (int a = 0; a < 2; a++)
            {
                string n = WallTexName(style, a == 1);
                TextureFactory.WallStyle(style, a == 1, Textures + "/" + n + "_Albedo.png", Textures + "/" + n + "_Normal.png");
            }
            TextureFactory.FloorTiles(Textures + "/Floor_Tiles_Albedo.png", Textures + "/Floor_Tiles_Normal.png");
            TextureFactory.FloorFlagstone(Textures + "/Floor_Flagstone_Albedo.png", Textures + "/Floor_Flagstone_Normal.png");
            TextureFactory.Glow(Textures + "/Glow.png");
            TextureFactory.Beam(Textures + "/Beam.png");
        }

        static Texture2D Tex(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>(Textures + "/" + name);

        // ---- Materials ------------------------------------------------------------------------------------------

        sealed class Mats
        {
            public Material[] Walls = new Material[8];
            public Material[] Floors = new Material[4];
            public Material Exterior;
            public Material Orb, Lantern, Post, Ring, Glow, Beam, Sky, Robe, Face, Eye, Field;
        }

        static Material Mat(string name, Shader shader)
        {
            string path = Materials + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            return m;
        }

        static Material Lit(string name, Color baseColor, float smoothness, float metallic)
        {
            var m = Mat(name, Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", baseColor);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            return m;
        }

        static void Emissive(Material m, Color hdr)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", hdr);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }

        static void NormalMap(Material m, Texture2D normal, float scale)
        {
            m.SetTexture("_BumpMap", normal);
            m.SetFloat("_BumpScale", scale);
            m.EnableKeyword("_NORMALMAP");
        }

        static Mats BuildMaterials()
        {
            var mats = new Mats();

            // Four wall styles, each plain and decorated.
            float[] smooth = { 0.16f, 0.10f, 0.55f, 0.12f };
            float[] bump = { 0.30f, 0.55f, 0.20f, 0.60f };
            for (int style = 0; style < TextureFactory.WallStyleCount; style++)
            for (int a = 0; a < 2; a++)
            {
                string n = WallTexName(style, a == 1);
                var m = Lit(n, Color.white, smooth[style], 0f);
                m.SetTexture("_BaseMap", Tex(n + "_Albedo.png"));
                NormalMap(m, Tex(n + "_Normal.png"), bump[style]);
                mats.Walls[style * 2 + a] = m;
            }

            // Floors: two neutral textures, tinted per zone.
            var floorTints = new[]
            {
                new Color(0.72f, 0.70f, 1.00f), new Color(1.00f, 0.78f, 0.55f),
                new Color(1.00f, 0.68f, 0.84f), new Color(0.64f, 0.95f, 0.78f)
            };
            bool[] flagstone = { false, true, false, true };
            for (int z = 0; z < 4; z++)
            {
                var m = Lit("Floor_Zone" + z, floorTints[z], 0.5f, 0f);
                string tex = flagstone[z] ? "Floor_Flagstone" : "Floor_Tiles";
                m.SetTexture("_BaseMap", Tex(tex + "_Albedo.png"));
                NormalMap(m, Tex(tex + "_Normal.png"), 1f);
                mats.Floors[z] = m;
            }
            mats.Exterior = mats.Floors[0];

            mats.Orb = Lit("Orb", new Color(1f, 0.86f, 0.55f), 0.9f, 0f);
            Emissive(mats.Orb, Gold * 2.4f);

            mats.Lantern = Lit("Lantern", new Color(1f, 0.85f, 0.6f), 0.8f, 0f);
            Emissive(mats.Lantern, new Color(1f, 0.86f, 0.56f) * 2.2f);

            mats.Post = Lit("LampPost", new Color(0.09f, 0.08f, 0.13f), 0.55f, 0.5f);

            mats.Ring = Lit("PortalRing", new Color(0.3f, 0.3f, 0.4f), 0.6f, 0f);
            mats.Ring.SetFloat("_Cull", 0f);
            Emissive(mats.Ring, new Color(0.3f, 1f, 0.88f) * 2f);

            var glowShader = Shader.Find("MazeCollector/Glow");
            mats.Glow = Mat("Glow", glowShader);
            mats.Glow.SetTexture("_MainTex", Tex("Glow.png"));
            mats.Glow.SetColor("_Tint", Color.white);
            mats.Glow.SetFloat("_Intensity", 1f);
            mats.Glow.renderQueue = 3000;

            mats.Beam = Mat("Beam", glowShader);
            mats.Beam.SetTexture("_MainTex", Tex("Beam.png"));
            mats.Beam.SetColor("_Tint", Color.white);
            mats.Beam.SetFloat("_Intensity", 3.2f);
            mats.Beam.renderQueue = 3000;

            mats.Robe = Lit("EnemyRobe", new Color(0.055f, 0.045f, 0.095f), 0.28f, 0f);
            mats.Robe.SetFloat("_Cull", 0f);
            mats.Face = Lit("EnemyFace", new Color(0.0f, 0.0f, 0.0f), 0.0f, 0f);
            mats.Face.SetFloat("_SpecularHighlights", 0f);
            mats.Face.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            mats.Face.SetFloat("_EnvironmentReflections", 0f);
            mats.Face.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            mats.Eye = Lit("EnemyEye", new Color(0.8f, 0.7f, 1f), 0.2f, 0f);
            Emissive(mats.Eye, new Color(0.78f, 0.64f, 1f) * 6f);

            mats.Field = Mat("ForceField", Shader.Find("MazeCollector/ForceField"));
            mats.Field.SetColor("_Tint", new Color(1.0f, 0.80f, 0.40f) * 1.6f);
            mats.Field.SetFloat("_HexScale", 8f);
            mats.Field.renderQueue = 3010;

            mats.Sky = Mat("Sky", Shader.Find("MazeCollector/SkyGradient"));

            foreach (var m in new[] { mats.Orb, mats.Lantern, mats.Post, mats.Ring, mats.Glow, mats.Beam, mats.Sky, mats.Robe, mats.Face, mats.Eye, mats.Field })
                EditorUtility.SetDirty(m);
            foreach (var m in mats.Walls) EditorUtility.SetDirty(m);
            foreach (var m in mats.Floors) EditorUtility.SetDirty(m);
            return mats;
        }

        // ---- Config ---------------------------------------------------------------------------------------------

        static GameConfig BuildConfig()
        {
            string path = Settings + "/GameConfig.asset";
            var cfg = AssetDatabase.LoadAssetAtPath<GameConfig>(path);
            if (cfg == null)
            {
                cfg = ScriptableObject.CreateInstance<GameConfig>();
                AssetDatabase.CreateAsset(cfg, path);
            }
            return cfg;
        }

        // ---- Volume profiles ------------------------------------------------------------------------------------

        sealed class Profiles
        {
            public VolumeProfile Main, Win, Danger, Shield;
        }

        static VolumeProfile NewProfile(string name)
        {
            string path = Settings + "/" + name + ".asset";
            if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(path) != null) AssetDatabase.DeleteAsset(path);
            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(p, path);
            return p;
        }

        static T Add<T>(VolumeProfile p) where T : VolumeComponent
        {
            var c = p.Add<T>(true);
            c.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(c, p);
            return c;
        }

        static Profiles BuildProfiles()
        {
            var profiles = new Profiles { Main = NewProfile("MainVolume"), Win = NewProfile("WinVolume"), Danger = NewProfile("DangerVolume"), Shield = NewProfile("ShieldVolume") };

            var bloom = Add<Bloom>(profiles.Main);
            bloom.threshold.Override(0.82f);
            bloom.intensity.Override(0.75f);
            bloom.scatter.Override(0.74f);
            bloom.tint.Override(new Color(1f, 0.93f, 1f));
            bloom.highQualityFiltering.Override(true);

            var tone = Add<Tonemapping>(profiles.Main);
            tone.mode.Override(TonemappingMode.ACES);

            var grade = Add<ColorAdjustments>(profiles.Main);
            grade.postExposure.Override(0.25f);
            grade.contrast.Override(10f);
            grade.saturation.Override(14f);

            var vig = Add<Vignette>(profiles.Main);
            vig.color.Override(new Color(0.02f, 0.01f, 0.07f));
            vig.intensity.Override(0.30f);
            vig.smoothness.Override(0.55f);

            var win = Add<Bloom>(profiles.Win);
            win.intensity.Override(2.2f);
            win.threshold.Override(0.6f);
            var winGrade = Add<ColorAdjustments>(profiles.Win);
            winGrade.postExposure.Override(0.55f);
            winGrade.colorFilter.Override(new Color(0.85f, 1f, 0.98f));

            var dangerVig = Add<Vignette>(profiles.Danger);
            dangerVig.color.Override(new Color(0.22f, 0.0f, 0.10f));
            dangerVig.intensity.Override(0.52f);
            dangerVig.smoothness.Override(0.45f);
            var dangerGrade = Add<ColorAdjustments>(profiles.Danger);
            dangerGrade.saturation.Override(-22f);
            dangerGrade.postExposure.Override(-0.25f);
            dangerGrade.colorFilter.Override(new Color(1f, 0.88f, 0.95f));

            var shieldGrade = Add<ColorAdjustments>(profiles.Shield);
            shieldGrade.postExposure.Override(0.30f);
            shieldGrade.colorFilter.Override(new Color(1.0f, 0.93f, 0.78f));
            shieldGrade.saturation.Override(8f);
            var shieldVig = Add<Vignette>(profiles.Shield);
            shieldVig.color.Override(new Color(0.85f, 0.55f, 0.10f));
            shieldVig.intensity.Override(0.34f);
            shieldVig.smoothness.Override(0.65f);
            var shieldBloom = Add<Bloom>(profiles.Shield);
            shieldBloom.intensity.Override(1.3f);

            EditorUtility.SetDirty(profiles.Shield);
            EditorUtility.SetDirty(profiles.Danger);
            EditorUtility.SetDirty(profiles.Main);
            EditorUtility.SetDirty(profiles.Win);
            AssetDatabase.SaveAssets();
            return profiles;
        }

        // ---- Prefabs --------------------------------------------------------------------------------------------

        sealed class PrefabSet
        {
            public GameObject Player, Collectible, Exit, Lamp, Enemy;
        }

        static void SetRefs(Object target, params (string field, Object value)[] refs)
        {
            var so = new SerializedObject(target);
            foreach (var (field, value) in refs)
            {
                var prop = so.FindProperty(field);
                if (prop == null) throw new System.Exception("Missing serialized field '" + field + "' on " + target.GetType().Name);
                prop.objectReferenceValue = value;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetRefArray(Object target, string field, Object[] values)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(field);
            if (prop == null) throw new System.Exception("Missing serialized field '" + field + "' on " + target.GetType().Name);
            prop.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static GameObject SavePrefab(GameObject go, string name)
        {
            string path = Prefabs + "/" + name + ".prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return prefab;
        }

        static PrefabSet BuildPrefabs(Mats mats)
        {
            var set = new PrefabSet();

            // Player: capsule controller with the camera as a child.
            var player = new GameObject("Player") { tag = "Player" };
            var cc = player.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.32f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.stepOffset = 0.25f;
            cc.skinWidth = 0.03f;
            player.AddComponent<FirstPersonController>();
            var shield = player.AddComponent<PlayerShield>();
            SetRefs(shield, ("fieldMaterial", mats.Field));

            var camGo = new GameObject("Camera") { tag = "MainCamera" };
            camGo.transform.SetParent(player.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 1.65f, 0f);
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 500f;
            cam.fieldOfView = 72f;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.allowHDR = true;
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<CameraRig>();
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
            SetRefs(camGo.GetComponent<CameraRig>(), ("player", player.GetComponent<FirstPersonController>()));
            set.Player = SavePrefab(player, "Player");

            var orb = new GameObject("Collectible");
            var collectible = orb.AddComponent<Collectible>();
            SetRefs(collectible, ("orbMaterial", mats.Orb), ("glowMaterial", mats.Glow), ("beamMaterial", mats.Beam));
            set.Collectible = SavePrefab(orb, "Collectible");

            var exit = new GameObject("ExitPortal");
            var portal = exit.AddComponent<ExitPortal>();
            SetRefs(portal, ("ringMaterial", mats.Ring), ("glowMaterial", mats.Glow), ("beamMaterial", mats.Beam));
            set.Exit = SavePrefab(exit, "ExitPortal");

            var lampGo = new GameObject("Lamp");
            var lamp = lampGo.AddComponent<Lamp>();
            SetRefs(lamp, ("postMaterial", mats.Post), ("lanternMaterial", mats.Lantern), ("glowMaterial", mats.Glow));
            set.Lamp = SavePrefab(lampGo, "Lamp");

            var enemyGo = new GameObject("Enemy");
            var enemy = enemyGo.AddComponent<Enemy>();
            SetRefs(enemy, ("robeMaterial", mats.Robe), ("faceMaterial", mats.Face), ("eyeMaterial", mats.Eye), ("glowMaterial", mats.Glow));
            set.Enemy = SavePrefab(enemyGo, "Enemy");

            return set;
        }

        // ---- Scene ----------------------------------------------------------------------------------------------

        static void BuildScene(Mats mats, GameConfig config, Profiles profiles, PrefabSet prefabs)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Moonlight: soft, cool and low enough to throw long wall shadows.
            var moonGo = new GameObject("Moon");
            moonGo.transform.rotation = Quaternion.Euler(32f, -38f, 0f);
            var moon = moonGo.AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color(0.62f, 0.70f, 1f);
            moon.intensity = 1.15f;
            moon.shadows = LightShadows.Soft;
            moon.shadowStrength = 0.92f;
            RenderSettings.sun = moon;

            // Sky, fog, ambient.
            var moonDir = -moonGo.transform.forward;
            mats.Sky.SetColor("_Zenith", new Color(0.02f, 0.022f, 0.09f));
            mats.Sky.SetColor("_Horizon", new Color(0.20f, 0.17f, 0.38f));
            mats.Sky.SetColor("_Ground", new Color(0.075f, 0.065f, 0.15f));
            mats.Sky.SetVector("_MoonDir", new Vector4(moonDir.x, moonDir.y, moonDir.z, 0f));
            mats.Sky.SetColor("_MoonColor", new Color(1.5f, 1.5f, 1.9f));
            mats.Sky.SetFloat("_StarIntensity", 1.3f);
            EditorUtility.SetDirty(mats.Sky);

            RenderSettings.skybox = mats.Sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.24f, 0.26f, 0.50f);
            RenderSettings.ambientEquatorColor = new Color(0.27f, 0.25f, 0.46f);
            RenderSettings.ambientGroundColor = new Color(0.15f, 0.13f, 0.27f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = FogColor;
            RenderSettings.fogDensity = 0.028f;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.reflectionIntensity = 0.7f;

            // Global volumes.
            var mainVolGo = new GameObject("Global Volume");
            var mainVol = mainVolGo.AddComponent<Volume>();
            mainVol.isGlobal = true;
            mainVol.sharedProfile = profiles.Main;

            var winVolGo = new GameObject("Win Volume");
            var winVol = winVolGo.AddComponent<Volume>();
            winVol.isGlobal = true;
            winVol.priority = 10f;
            winVol.weight = 0f;
            winVol.sharedProfile = profiles.Win;

            var dangerVolGo = new GameObject("Danger Volume");
            var dangerVol = dangerVolGo.AddComponent<Volume>();
            dangerVol.isGlobal = true;
            dangerVol.priority = 5f;
            dangerVol.weight = 0f;
            dangerVol.sharedProfile = profiles.Danger;

            var shieldVolGo = new GameObject("Shield Volume");
            var shieldVol = shieldVolGo.AddComponent<Volume>();
            shieldVol.isGlobal = true;
            shieldVol.priority = 6f;
            shieldVol.weight = 0f;
            shieldVol.sharedProfile = profiles.Shield;

            // Game root.
            var root = new GameObject("Game");
            root.AddComponent<GameManager>();
            root.AddComponent<AudioDirector>();
            root.AddComponent<UiRoot>();

            var mazeGo = new GameObject("Maze");
            mazeGo.transform.SetParent(root.transform, false);
            var builder = mazeGo.AddComponent<MazeBuilder>();
            SetRefArray(builder, "wallMaterials", mats.Walls);
            SetRefArray(builder, "floorMaterials", mats.Floors);
            SetRefs(builder, ("exteriorFloorMaterial", mats.Exterior));

            var director = root.AddComponent<GameDirector>();
            director.config = config;
            director.mazeBuilder = builder;
            director.winVolume = winVol;
            director.dangerVolume = dangerVol;
            director.shieldVolume = shieldVol;
            director.enemyPrefab = prefabs.Enemy;
            director.playerPrefab = prefabs.Player;
            director.collectiblePrefab = prefabs.Collectible;
            director.exitPrefab = prefabs.Exit;
            director.lampPrefab = prefabs.Lamp;
            director.glowMaterial = mats.Glow;
            EditorUtility.SetDirty(director);

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        // ---- Project settings -----------------------------------------------------------------------------------

        static void ApplyProjectSettings()
        {
            PlayerSettings.productName = "Maze Collector";
            PlayerSettings.companyName = "CS4361 Team 10";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.runInBackground = true;

            var pc = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
            if (pc != null)
            {
                GraphicsSettings.defaultRenderPipeline = pc;
                int current = QualitySettings.GetQualityLevel();
                for (int i = 0; i < QualitySettings.names.Length; i++)
                {
                    QualitySettings.SetQualityLevel(i, false);
                    QualitySettings.renderPipeline = pc;
                }
                QualitySettings.SetQualityLevel(current, false);
            }
        }

        // ---- Command line entry points --------------------------------------------------------------------------

        /// <summary>Builds the macOS standalone player into Builds/macOS.</summary>
        public static void BuildMacPlayer()
        {
            BuildAll();
            Directory.CreateDirectory("Builds/macOS");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = "Builds/macOS/MazeCollector.app",
                target = BuildTarget.StandaloneOSX,
                options = BuildOptions.None
            });
            Debug.Log("Build result: " + report.summary.result + ", size " + report.summary.totalSize + " bytes");
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                EditorApplication.Exit(1);
        }

        [MenuItem("Maze Collector/Build macOS Player")]
        static void BuildMacMenu() => BuildMacPlayer();
    }
}
