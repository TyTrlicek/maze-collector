using System.Collections.Generic;
using UnityEngine;

namespace MazeCollector
{
    /// <summary>Small mesh helpers so the game needs no imported art.</summary>
    public static class ProceduralMesh
    {
        /// <summary>A vertical quad from y = 0 up to height, centred on x, facing +z. UVs run 0..1.</summary>
        public static Mesh StandingQuad(float width, float height)
        {
            var mesh = new Mesh { name = "StandingQuad" };
            float hw = width * 0.5f;
            mesh.vertices = new[]
            {
                new Vector3(-hw, 0, 0), new Vector3(hw, 0, 0), new Vector3(hw, height, 0), new Vector3(-hw, height, 0)
            };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>A quad centred on the origin, facing +z.</summary>
        public static Mesh CentredQuad(float size)
        {
            var mesh = new Mesh { name = "CentredQuad" };
            float h = size * 0.5f;
            mesh.vertices = new[]
            {
                new Vector3(-h, -h, 0), new Vector3(h, -h, 0), new Vector3(h, h, 0), new Vector3(-h, h, 0)
            };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// A smooth surface of revolution around the Y axis. Heights must ascend. Each (radius, height) pair is one
        /// ring; normals follow the profile, so cloaks and hoods shade smoothly.
        /// </summary>
        public static Mesh Lathe(float[] radii, float[] heights, int segments = 28)
        {
            int n = radii.Length;
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            for (int i = 0; i < n; i++)
            {
                int a = Mathf.Max(i - 1, 0), b = Mathf.Min(i + 1, n - 1);
                float dr = radii[b] - radii[a], dh = heights[b] - heights[a];
                var profileNormal = new Vector2(dh, -dr).normalized;
                for (int s = 0; s <= segments; s++)
                {
                    float ang = (float)s / segments * Mathf.PI * 2f;
                    float c = Mathf.Cos(ang), sn = Mathf.Sin(ang);
                    verts.Add(new Vector3(radii[i] * c, heights[i], radii[i] * sn));
                    norms.Add(new Vector3(profileNormal.x * c, profileNormal.y, profileNormal.x * sn).normalized);
                    uvs.Add(new Vector2((float)s / segments, (float)i / (n - 1)));
                }
            }

            int stride = segments + 1;
            for (int i = 0; i < n - 1; i++)
            for (int s = 0; s < segments; s++)
            {
                int a = i * stride + s;
                int b = a + stride;
                tris.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
            }

            var mesh = new Mesh { name = "Lathe" };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>A ring in the XY plane (a doughnut lying upright, facing +z).</summary>
        public static Mesh Torus(float radius, float tube, int segments = 72, int sides = 16)
        {
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            for (int i = 0; i <= segments; i++)
            {
                float a = (float)i / segments * Mathf.PI * 2f;
                var centre = new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f);
                var outward = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                for (int j = 0; j <= sides; j++)
                {
                    float b = (float)j / sides * Mathf.PI * 2f;
                    var n = outward * Mathf.Cos(b) + Vector3.forward * Mathf.Sin(b);
                    verts.Add(centre + n * tube);
                    norms.Add(n);
                    uvs.Add(new Vector2((float)i / segments, (float)j / sides));
                }
            }

            int stride = sides + 1;
            for (int i = 0; i < segments; i++)
            for (int j = 0; j < sides; j++)
            {
                int a = i * stride + j;
                int b = a + stride;
                tris.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
            }

            var mesh = new Mesh { name = "Torus" };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    /// <summary>Which side of an axis-aligned box a face belongs to.</summary>
    public enum BoxFace { PosZ, NegZ, PosX, NegX, Top }

    /// <summary>
    /// Accumulates faces of axis-aligned boxes into one mesh, with UVs measured in world metres. Faces can be added
    /// one at a time, so each side of a wall can go to a different mesh (a different zone's material).
    /// </summary>
    public sealed class BoxMeshBuilder
    {
        readonly List<Vector3> _verts = new List<Vector3>();
        readonly List<Vector3> _norms = new List<Vector3>();
        readonly List<Vector2> _uvs = new List<Vector2>();
        readonly List<int> _tris = new List<int>();
        readonly float _uTile;
        readonly float _vTile;

        public int FaceCount => _verts.Count / 4;

        /// <param name="uTile">Metres of wall covered by one horizontal repeat of the texture.</param>
        /// <param name="vTile">Metres covered by one vertical repeat (the wall height).</param>
        public BoxMeshBuilder(float uTile, float vTile)
        {
            _uTile = uTile;
            _vTile = vTile;
        }

        /// <summary>
        /// Adds one face of a box standing on y = 0. Along the face, U is the world coordinate divided by the tile
        /// width plus <paramref name="uOffset"/>; pass a random offset so repeats do not line up. When
        /// <paramref name="centreTexture"/> is set, the texture's middle (U = 0.5) lands in the middle of the face,
        /// which is how decorated panels get their feature centred on the wall.
        /// </summary>
        public void AddFace(BoxFace face, Vector3 centre, Vector3 size, float uOffset = 0f, bool centreTexture = false)
        {
            float x0 = centre.x - size.x * 0.5f, x1 = centre.x + size.x * 0.5f;
            float z0 = centre.z - size.z * 0.5f, z1 = centre.z + size.z * 0.5f;
            float y0 = 0f, y1 = size.y;

            switch (face)
            {
                case BoxFace.PosZ:
                    Quad(new Vector3(x0, y0, z1), new Vector3(x1, y0, z1), new Vector3(x1, y1, z1), new Vector3(x0, y1, z1), Vector3.forward, x0, x1, uOffset, centreTexture);
                    break;
                case BoxFace.NegZ:
                    Quad(new Vector3(x1, y0, z0), new Vector3(x0, y0, z0), new Vector3(x0, y1, z0), new Vector3(x1, y1, z0), Vector3.back, -x1, -x0, uOffset, centreTexture);
                    break;
                case BoxFace.PosX:
                    Quad(new Vector3(x1, y0, z1), new Vector3(x1, y0, z0), new Vector3(x1, y1, z0), new Vector3(x1, y1, z1), Vector3.right, -z1, -z0, uOffset, centreTexture);
                    break;
                case BoxFace.NegX:
                    Quad(new Vector3(x0, y0, z0), new Vector3(x0, y0, z1), new Vector3(x0, y1, z1), new Vector3(x0, y1, z0), Vector3.left, z0, z1, uOffset, centreTexture);
                    break;
                case BoxFace.Top:
                    AddTop(x0, x1, z0, z1, y1);
                    break;
            }
        }

        /// <summary>Adds all five visible faces of a box to this one mesh.</summary>
        public void AddWallBox(Vector3 centre, Vector3 size)
        {
            foreach (BoxFace f in System.Enum.GetValues(typeof(BoxFace))) AddFace(f, centre, size);
        }

        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, float u0, float u1, float uOffset, bool centreTexture)
        {
            int start = _verts.Count;
            _verts.Add(a); _verts.Add(b); _verts.Add(c); _verts.Add(d);
            for (int i = 0; i < 4; i++) _norms.Add(normal);

            float ua, ub;
            if (centreTexture)
            {
                float half = (u1 - u0) * 0.5f / _uTile;
                ua = 0.5f - half;
                ub = 0.5f + half;
            }
            else
            {
                ua = u0 / _uTile + uOffset;
                ub = u1 / _uTile + uOffset;
            }

            float v1 = d.y / _vTile;
            _uvs.Add(new Vector2(ua, 0f));
            _uvs.Add(new Vector2(ub, 0f));
            _uvs.Add(new Vector2(ub, v1));
            _uvs.Add(new Vector2(ua, v1));
            _tris.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
        }

        void AddTop(float x0, float x1, float z0, float z1, float y)
        {
            int start = _verts.Count;
            _verts.Add(new Vector3(x0, y, z0)); _verts.Add(new Vector3(x1, y, z0));
            _verts.Add(new Vector3(x1, y, z1)); _verts.Add(new Vector3(x0, y, z1));
            for (int i = 0; i < 4; i++) _norms.Add(Vector3.up);
            // Sample the lit top strip of the texture so caps catch the light.
            for (int i = 0; i < 4; i++) _uvs.Add(new Vector2(0.5f, 0.98f));
            _tris.AddRange(new[] { start, start + 2, start + 1, start, start + 3, start + 2 });
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(_verts);
            mesh.SetNormals(_norms);
            mesh.SetUVs(0, _uvs);
            mesh.SetTriangles(_tris, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }
    }
}
