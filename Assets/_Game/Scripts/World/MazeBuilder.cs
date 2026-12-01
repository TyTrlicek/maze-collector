using System.Collections.Generic;
using UnityEngine;

namespace MazeCollector
{
    /// <summary>
    /// Turns a MazeLayout into geometry. Walls are built as shared segments between corner pillars, and every wall
    /// face is placed in the mesh of the zone it faces, so a wall between two zones shows one style on each side.
    /// Each zone has two wall materials: a plain one and a decorated accent that appears on some faces.
    /// Also creates the named marker objects (SpawnPoint, CollectibleSpot, ExitSpot) from the team contract.
    /// </summary>
    public sealed class MazeBuilder : MonoBehaviour
    {
        [Tooltip("Two materials per zone: index zone * 2 is plain, zone * 2 + 1 is the decorated accent.")]
        [SerializeField] Material[] wallMaterials;
        [Tooltip("One floor material per zone.")]
        [SerializeField] Material[] floorMaterials;
        [SerializeField] Material exteriorFloorMaterial;

        [Tooltip("Metres of wall covered by one horizontal repeat of the wall texture.")]
        public float wallTextureWidth = 6f;
        [Range(0f, 1f)] public float accentChance = 0.3f;
        [Tooltip("How far past the maze the floor extends, so fog hides its edge.")]
        public float floorMargin = 160f;

        const string RootName = "MazeGeometry";

        public Transform SpawnPoint { get; private set; }
        public Transform ExitSpot { get; private set; }
        public readonly List<Transform> CollectibleSpots = new List<Transform>();
        public readonly List<Transform> LampSpots = new List<Transform>();

        public float CellSize { get; private set; }

        public Vector3 CellCenter(int cell, MazeGrid grid) =>
            new Vector3((grid.X(cell) + 0.5f) * CellSize, 0f, (grid.Y(cell) + 0.5f) * CellSize);

        public Vector3 MazeCenter(MazeGrid grid) =>
            new Vector3(grid.Width * CellSize * 0.5f, 0f, grid.Height * CellSize * 0.5f);

        public void Build(MazeLayout layout, GameConfig config)
        {
            Clear();
            CellSize = config.cellSize;

            var root = new GameObject(RootName).transform;
            root.SetParent(transform, false);

            BuildWalls(root, layout, config);
            BuildFloor(root, layout);
            BuildMarkers(root, layout, layout.Grid);
        }

        public void Clear()
        {
            var old = transform.Find(RootName);
            if (old == null) return;
            if (Application.isPlaying) Destroy(old.gameObject);
            else DestroyImmediate(old.gameObject);
            CollectibleSpots.Clear();
            LampSpots.Clear();
            SpawnPoint = null;
            ExitSpot = null;
        }

        /// <summary>A stable pseudo-random number in [0, 1) from a few integers.</summary>
        static float Hash01(int a, int b, int c, int seed)
        {
            unchecked
            {
                uint h = (uint)(a * 73856093) ^ (uint)(b * 19349663) ^ (uint)(c * 83492791) ^ (uint)(seed * 2654435761u);
                h ^= h >> 15;
                h *= 2246822519u;
                h ^= h >> 13;
                h *= 3266489917u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }

        void BuildWalls(Transform root, MazeLayout layout, GameConfig config)
        {
            var grid = layout.Grid;
            int W = grid.Width, H = grid.Height;
            float cs = config.cellSize, t = config.wallThickness, h = config.wallHeight;
            int zoneCount = layout.ZoneCount;
            var builders = new BoxMeshBuilder[zoneCount * 2];
            for (int i = 0; i < builders.Length; i++) builders[i] = new BoxMeshBuilder(wallTextureWidth, h);

            var colliders = new GameObject("WallColliders").transform;
            colliders.SetParent(root, false);

            int ZoneOf(int x, int y) => layout.Zones[grid.Index(x, y)];
            bool In(int x, int y) => grid.InBounds(x, y);

            // Which wall segments exist. hWall[x, j]: segment along X at y = j. vWall[i, y]: segment along Z at x = i.
            var hWall = new bool[W, H + 1];
            var vWall = new bool[W + 1, H];
            for (int x = 0; x < W; x++)
            for (int j = 0; j <= H; j++)
                hWall[x, j] = j < H ? grid.HasWall(x, j, Wall.South) : grid.HasWall(x, H - 1, Wall.North);
            for (int i = 0; i <= W; i++)
            for (int y = 0; y < H; y++)
                vWall[i, y] = i < W ? grid.HasWall(i, y, Wall.West) : grid.HasWall(W - 1, y, Wall.East);

            void AddCollider(Vector3 centre, Vector3 size)
            {
                var c = new GameObject("Wall");
                c.transform.SetParent(colliders, false);
                c.transform.position = centre + Vector3.up * (h * 0.5f);
                c.AddComponent<BoxCollider>().size = size;
            }

            void AddFaceTo(int zone, int cellKey, int faceKey, BoxFace face, Vector3 centre, Vector3 size)
            {
                bool accent = Hash01(cellKey, faceKey, 1, layout.Seed) < accentChance;
                float offset = Hash01(cellKey, faceKey, 2, layout.Seed);
                builders[zone * 2 + (accent ? 1 : 0)].AddFace(face, centre, size, offset, accent);
            }

            // Segments along X.
            for (int x = 0; x < W; x++)
            for (int j = 0; j <= H; j++)
            {
                if (!hWall[x, j]) continue;
                var centre = new Vector3((x + 0.5f) * cs, 0f, j * cs);
                // Visible segments stop at the corner pillars' faces, so no two faces ever share a plane and flicker.
                var size = new Vector3(cs - t, h, t);
                int below = In(x, j - 1) ? ZoneOf(x, j - 1) : ZoneOf(x, j);
                int above = In(x, j) ? ZoneOf(x, j) : ZoneOf(x, j - 1);
                int key = x * 1000 + j;
                AddFaceTo(above, key, 0, BoxFace.PosZ, centre, size);
                AddFaceTo(below, key, 1, BoxFace.NegZ, centre, size);
                AddFaceTo(above, key, 2, BoxFace.Top, centre, size);
                AddCollider(centre, new Vector3(cs + t, h, t));
            }

            // Segments along Z.
            for (int i = 0; i <= W; i++)
            for (int y = 0; y < H; y++)
            {
                if (!vWall[i, y]) continue;
                var centre = new Vector3(i * cs, 0f, (y + 0.5f) * cs);
                var size = new Vector3(t, h, cs - t);
                int left = In(i - 1, y) ? ZoneOf(i - 1, y) : ZoneOf(i, y);
                int right = In(i, y) ? ZoneOf(i, y) : ZoneOf(i - 1, y);
                int key = 500000 + i * 1000 + y;
                AddFaceTo(right, key, 0, BoxFace.PosX, centre, size);
                AddFaceTo(left, key, 1, BoxFace.NegX, centre, size);
                AddFaceTo(left, key, 2, BoxFace.Top, centre, size);
                AddCollider(centre, new Vector3(t, h, cs + t));
            }

            // Corner pillars close every joint, so segments never overlap and never flicker.
            for (int i = 0; i <= W; i++)
            for (int j = 0; j <= H; j++)
            {
                bool touched = (i >= 1 && hWall[i - 1, j]) || (i < W && hWall[i, j]) ||
                               (j >= 1 && vWall[i, j - 1]) || (j < H && vWall[i, j]);
                if (!touched) continue;

                int Pick(params (int x, int y)[] options)
                {
                    foreach (var (x, y) in options) if (In(x, y)) return ZoneOf(x, y);
                    return 0;
                }

                var centre = new Vector3(i * cs, 0f, j * cs);
                var size = new Vector3(t, h, t);
                int key = 900000 + i * 1000 + j;
                builders[Pick((i, j), (i - 1, j)) * 2].AddFace(BoxFace.PosZ, centre, size, Hash01(key, 0, 3, layout.Seed));
                builders[Pick((i, j - 1), (i - 1, j - 1)) * 2].AddFace(BoxFace.NegZ, centre, size, Hash01(key, 1, 3, layout.Seed));
                builders[Pick((i, j), (i, j - 1)) * 2].AddFace(BoxFace.PosX, centre, size, Hash01(key, 2, 3, layout.Seed));
                builders[Pick((i - 1, j), (i - 1, j - 1)) * 2].AddFace(BoxFace.NegX, centre, size, Hash01(key, 3, 3, layout.Seed));
                builders[Pick((i, j), (i - 1, j), (i, j - 1), (i - 1, j - 1)) * 2].AddFace(BoxFace.Top, centre, size);
            }

            var walls = new GameObject("Walls");
            walls.transform.SetParent(root, false);
            for (int i = 0; i < builders.Length; i++)
            {
                if (builders[i].FaceCount == 0) continue;
                var go = new GameObject("Walls_Zone" + (i / 2) + (i % 2 == 1 ? "_accent" : ""));
                go.transform.SetParent(walls.transform, false);
                go.isStatic = true;
                go.AddComponent<MeshFilter>().sharedMesh = builders[i].ToMesh("MazeWalls" + i);
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = wallMaterials[Mathf.Min(i, wallMaterials.Length - 1)];
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                mr.receiveShadows = true;
            }
        }

        void BuildFloor(Transform root, MazeLayout layout)
        {
            var grid = layout.Grid;
            float cs = CellSize;
            float w = grid.Width * cs, d = grid.Height * cs;

            var floor = new GameObject("Floor").transform;
            floor.SetParent(root, false);

            // One mesh per zone, one quad per cell, so each zone can have its own floor.
            for (int z = 0; z < layout.ZoneCount; z++)
            {
                var verts = new List<Vector3>();
                var uvs = new List<Vector2>();
                var tris = new List<int>();
                for (int c = 0; c < grid.CellCount; c++)
                {
                    if (layout.Zones[c] != z) continue;
                    int x = grid.X(c), y = grid.Y(c);
                    int s = verts.Count;
                    verts.Add(new Vector3(x * cs, 0f, y * cs));
                    verts.Add(new Vector3((x + 1) * cs, 0f, y * cs));
                    verts.Add(new Vector3((x + 1) * cs, 0f, (y + 1) * cs));
                    verts.Add(new Vector3(x * cs, 0f, (y + 1) * cs));
                    uvs.Add(new Vector2(x, y)); uvs.Add(new Vector2(x + 1, y));
                    uvs.Add(new Vector2(x + 1, y + 1)); uvs.Add(new Vector2(x, y + 1));
                    tris.AddRange(new[] { s, s + 2, s + 1, s, s + 3, s + 2 });
                }
                if (verts.Count == 0) continue;

                var mesh = new Mesh { name = "Floor" + z };
                mesh.SetVertices(verts);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(tris, 0);
                var normals = new Vector3[verts.Count];
                for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.up;
                mesh.SetNormals(normals);
                mesh.RecalculateBounds();
                mesh.RecalculateTangents();

                var go = new GameObject("Floor_Zone" + z);
                go.transform.SetParent(floor, false);
                go.isStatic = true;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = floorMaterials[Mathf.Min(z, floorMaterials.Length - 1)];
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // The ground beyond the maze, slightly lower so it never fights with the zone floors.
            float m = floorMargin;
            float x0 = -m, x1 = w + m, z0 = -m, z1 = d + m;
            var outer = new Mesh { name = "FloorOuter" };
            outer.vertices = new[]
            {
                new Vector3(x0, -0.02f, z0), new Vector3(x1, -0.02f, z0), new Vector3(x1, -0.02f, z1), new Vector3(x0, -0.02f, z1)
            };
            outer.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            outer.uv = new[]
            {
                new Vector2(x0 / cs, z0 / cs), new Vector2(x1 / cs, z0 / cs), new Vector2(x1 / cs, z1 / cs), new Vector2(x0 / cs, z1 / cs)
            };
            outer.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            outer.RecalculateBounds();
            outer.RecalculateTangents();

            var og = new GameObject("Floor_Outer");
            og.transform.SetParent(floor, false);
            og.isStatic = true;
            og.AddComponent<MeshFilter>().sharedMesh = outer;
            var omr = og.AddComponent<MeshRenderer>();
            omr.sharedMaterial = exteriorFloorMaterial != null ? exteriorFloorMaterial : floorMaterials[0];
            omr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var col = floor.gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3((x0 + x1) * 0.5f, -0.5f, (z0 + z1) * 0.5f);
            col.size = new Vector3(x1 - x0, 1f, z1 - z0);
        }

        void BuildMarkers(Transform root, MazeLayout layout, MazeGrid grid)
        {
            var markers = new GameObject("Markers").transform;
            markers.SetParent(root, false);

            Transform Marker(string name, int cell)
            {
                var go = new GameObject(name);
                go.transform.SetParent(markers, false);
                go.transform.position = CellCenter(cell, grid);
                return go.transform;
            }

            SpawnPoint = Marker("SpawnPoint", layout.Spawn);
            ExitSpot = Marker("ExitSpot", layout.Exit);
            foreach (int c in layout.Collectibles) CollectibleSpots.Add(Marker("CollectibleSpot", c));
            foreach (int c in layout.Lamps) LampSpots.Add(Marker("LampSpot", c));
        }
    }
}
