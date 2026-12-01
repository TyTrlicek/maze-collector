using System.IO;
using UnityEditor;
using UnityEngine;

namespace MazeCollector.Editor
{
    /// <summary>
    /// Generates the project's textures procedurally and saves them as PNGs. Noise is periodic, so the wall
    /// texture tiles seamlessly along its length and the floor texture tiles in both directions.
    /// </summary>
    public static class TextureFactory
    {
        // ---- Noise ----------------------------------------------------------------------------------------------

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 2147483647);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }

        static float Smooth(float t) => t * t * (3f - 2f * t);

        /// <summary>HLSL-style smoothstep: 0 below edge0, 1 above edge1, smooth in between (edge0 may exceed edge1).</summary>
        static float Step(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        /// <summary>Value noise that repeats every fx cells horizontally and fy cells vertically (u, v in 0..1).</summary>
        static float Periodic(float u, float v, int fx, int fy, int seed, bool wrapY)
        {
            float x = u * fx, y = v * fy;
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float xf = Smooth(x - xi), yf = Smooth(y - yi);
            int x0 = ((xi % fx) + fx) % fx, x1 = (x0 + 1) % fx;
            int y0 = wrapY ? ((yi % fy) + fy) % fy : yi;
            int y1 = wrapY ? (y0 + 1) % fy : yi + 1;
            float a = Mathf.Lerp(Hash(x0, y0, seed), Hash(x1, y0, seed), xf);
            float b = Mathf.Lerp(Hash(x0, y1, seed), Hash(x1, y1, seed), xf);
            return Mathf.Lerp(a, b, yf);
        }

        static float Fbm(float u, float v, int fx, int fy, int octaves, int seed, bool wrapY)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            for (int o = 0; o < octaves; o++)
            {
                sum += Periodic(u, v, fx, fy, seed + o * 31, wrapY) * amp;
                norm += amp;
                fx *= 2; fy *= 2; amp *= 0.5f;
            }
            return sum / norm;
        }

        // ---- Output ---------------------------------------------------------------------------------------------

        static void Save(string path, Texture2D tex)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        }

        static void Configure(string path, bool normalMap, bool srgb, TextureWrapMode wrap, int aniso, bool mips = true)
        {
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = normalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
            imp.sRGBTexture = srgb;
            imp.wrapMode = wrap;
            imp.anisoLevel = aniso;
            imp.mipmapEnabled = mips;
            imp.filterMode = FilterMode.Trilinear;
            imp.alphaSource = TextureImporterAlphaSource.FromInput;
            imp.alphaIsTransparency = false;
            imp.maxTextureSize = 4096;
            imp.textureCompression = TextureImporterCompression.CompressedHQ;
            imp.SaveAndReimport();
        }

        /// <summary>Converts a tileable height field into a tangent-space normal map.</summary>
        static Texture2D NormalFromHeight(float[] h, int w, int ht, float strength, bool wrapY)
        {
            var tex = new Texture2D(w, ht, TextureFormat.RGBA32, false, true);
            var px = new Color32[w * ht];
            for (int y = 0; y < ht; y++)
            for (int x = 0; x < w; x++)
            {
                int xl = (x - 1 + w) % w, xr = (x + 1) % w;
                int yd = wrapY ? (y - 1 + ht) % ht : Mathf.Max(0, y - 1);
                int yu = wrapY ? (y + 1) % ht : Mathf.Min(ht - 1, y + 1);
                float dx = (h[y * w + xr] - h[y * w + xl]) * strength;
                float dy = (h[yu * w + x] - h[yd * w + x]) * strength;
                var n = new Vector3(-dx, -dy, 1f).normalized;
                px[y * w + x] = new Color32(
                    (byte)((n.x * 0.5f + 0.5f) * 255f), (byte)((n.y * 0.5f + 0.5f) * 255f), (byte)((n.z * 0.5f + 0.5f) * 255f), 255);
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        // ---- Textures -------------------------------------------------------------------------------------------

        // ---- Walls: four styles, each with a plain and a decorated version -----------------------------------

        public const int WallStyleCount = 4;
        public static readonly string[] WallStyleNames = { "Plaster", "Sandstone", "Marble", "Moss" };

        static float Ao(float v) => Mathf.Lerp(0.50f, 1f, Step(0f, 0.42f, v)) * (1f + 0.10f * Step(0.80f, 1f, v));

        /// <summary>
        /// Periodic Worley (cellular) noise: distance to the nearest and second nearest feature point, plus the
        /// nearest point's cell. It tiles in x, and in y when wrapY is set.
        /// </summary>
        static void Worley(float u, float v, int gx, int gy, int seed, bool wrapY, out float f1, out float f2, out int cellX, out int cellY)
        {
            float px = u * gx, py = v * gy;
            int ix = Mathf.FloorToInt(px), iy = Mathf.FloorToInt(py);
            f1 = f2 = 9f;
            cellX = cellY = 0;
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int cx = ix + dx, cy = iy + dy;
                int wx = ((cx % gx) + gx) % gx;
                int wy = wrapY ? ((cy % gy) + gy) % gy : cy;
                float fx = cx + Hash(wx, wy, seed), fy = cy + Hash(wx, wy, seed + 17);
                float d = Mathf.Sqrt((px - fx) * (px - fx) + (py - fy) * (py - fy));
                if (d < f1)
                {
                    f2 = f1;
                    f1 = d;
                    cellX = wx;
                    cellY = wy;
                }
                else if (d < f2) f2 = d;
            }
        }

        /// <summary>Builds a 1024 x 512 wall texture (6 m wide, 3 m tall) from a shader that returns colour and height.</summary>
        static void WallTexture(string albedoPath, string normalPath, float normalStrength, System.Func<float, float, Vector4> shade)
        {
            const int w = 1024, h = 512;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
            var px = new Color32[w * h];
            var height = new float[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var s = shade((x + 0.5f) / w, (y + 0.5f) / h);
                px[y * w + x] = new Color(Mathf.Clamp01(s.x), Mathf.Clamp01(s.y), Mathf.Clamp01(s.z), 1f);
                height[y * w + x] = s.w;
            }
            tex.SetPixels32(px);
            tex.Apply();
            Save(albedoPath, tex);
            Configure(albedoPath, false, true, TextureWrapMode.Repeat, 8);

            Save(normalPath, NormalFromHeight(height, w, h, normalStrength, false));
            Configure(normalPath, true, false, TextureWrapMode.Repeat, 8);
        }

        public static void WallStyle(int style, bool accent, string albedoPath, string normalPath)
        {
            switch (style)
            {
                case 0: WallTexture(albedoPath, normalPath, 1.0f, (u, v) => Plaster(u, v, accent)); break;
                case 1: WallTexture(albedoPath, normalPath, 1.6f, (u, v) => Sandstone(u, v, accent)); break;
                case 2: WallTexture(albedoPath, normalPath, 0.8f, (u, v) => Marble(u, v, accent)); break;
                default: WallTexture(albedoPath, normalPath, 1.8f, (u, v) => Moss(u, v, accent)); break;
            }
        }

        /// <summary>Soft periwinkle plaster with a baseboard. The decorated version adds a crack and damp streaks.</summary>
        static Vector4 Plaster(float u, float v, bool accent)
        {
            var plaster = new Color(0.80f, 0.77f, 0.86f);
            var warm = new Color(0.88f, 0.80f, 0.84f);
            float large = Fbm(u, v, 4, 2, 3, 11, false);
            float grain = Fbm(u, v, 128, 64, 3, 23, false);
            float fine = Periodic(u, v, 256, 128, 41, false);

            var c = Color.Lerp(plaster, warm, large);
            float shade = 0.94f + (grain - 0.5f) * 0.07f + (fine - 0.5f) * 0.025f;
            float baseboard = v < 0.07f ? 0.90f : 1f;
            float groove = Mathf.Exp(-Mathf.Pow((v - 0.072f) / 0.004f, 2f));
            float k = shade * Ao(v) * baseboard * (1f - 0.45f * groove);
            float hgt = grain * 0.45f + fine * 0.25f - groove * 1.4f;

            if (accent)
            {
                float crackU = 0.5f + 0.03f * Mathf.Sin(v * 13f + 1f) + 0.012f * Mathf.Sin(v * 37f);
                float width = 0.0013f * (0.4f + (1f - v));
                float crack = (Mathf.Abs(u - crackU) < width && v > 0.18f && v < 0.96f) ? 1f : 0f;
                float branchU = 0.5f + 0.03f * Mathf.Sin(0.55f * 13f + 1f) + 0.012f * Mathf.Sin(0.55f * 37f) + (0.55f - v) * 0.25f;
                crack = Mathf.Max(crack, (v < 0.55f && v > 0.3f && Mathf.Abs(u - branchU) < 0.0018f) ? 1f : 0f);
                float streak = Step(0.55f, 0.8f, Periodic(u, v, 48, 3, 61, false)) * Step(0.35f, 0.95f, v);
                k *= 1f - 0.60f * crack - 0.30f * streak;
                hgt += -crack * 2.0f - streak * 0.1f;
            }
            return new Vector4(c.r * k, c.g * k, c.b * k, hgt);
        }

        /// <summary>Warm sandstone blocks in eight courses. The decorated version has a recessed arched niche.</summary>
        static Vector4 Sandstone(float u, float v, bool accent)
        {
            const int courses = 8;
            int course = Mathf.Clamp(Mathf.FloorToInt(v * courses), 0, courses - 1);
            float ly = v * courses - course;
            int blocks = 5 + (int)(Hash(course, 3, 5) * 2f);                 // 5 or 6 blocks per 6 m course
            float off = Hash(course, 7, 9);
            float bx = u * blocks + off;
            int k = Mathf.FloorToInt(bx);
            float lx = bx - k;

            float blockW = 6f / blocks, courseH = 3f / courses;
            float edge = Mathf.Min(Mathf.Min(lx, 1f - lx) * blockW, Mathf.Min(ly, 1f - ly) * courseH);
            float mortar = 1f - Step(0.012f, 0.030f, edge);

            float tone = 0.86f + 0.20f * Hash(course, ((k % blocks) + blocks) % blocks, 13);
            float grain = Fbm(u, v, 96, 48, 3, 29, false);
            var stone = new Color(1.00f, 0.70f, 0.42f) * (tone * (0.93f + grain * 0.14f));
            var mortarColor = new Color(0.58f, 0.42f, 0.30f);
            var c = Color.Lerp(stone, mortarColor, mortar);
            float hgt = tone * 0.2f + grain * 0.2f - mortar * 1.3f;
            float k2 = Ao(v);

            if (accent)
            {
                float ux = (u - 0.5f) * 6f, vy = v * 3f;
                const float a = 0.62f, y0 = 0.14f, ys = 1.50f;
                float inside = 0f;
                float rim = 0f;
                if (Mathf.Abs(ux) < a + 0.10f && vy > y0 - 0.08f)
                {
                    bool body = Mathf.Abs(ux) < a && vy > y0 && vy < ys;
                    float arch = Mathf.Sqrt(ux * ux + (vy - ys) * (vy - ys));
                    bool top = vy >= ys && arch < a;
                    if (body || top) inside = 1f;
                    bool rimBody = Mathf.Abs(ux) < a + 0.10f && vy > y0 - 0.08f && vy < ys && !body;
                    bool rimTop = vy >= ys && arch < a + 0.10f && arch >= a;
                    if (rimBody || rimTop) rim = 1f;
                }
                var niche = new Color(0.30f, 0.23f, 0.19f) * (0.7f + 0.3f * Mathf.Clamp01(vy / 1.8f));
                c = Color.Lerp(c, new Color(0.96f, 0.84f, 0.62f), rim * 0.8f);
                c = Color.Lerp(c, niche, inside);
                hgt += inside * -2.6f + rim * 0.5f;
            }
            return new Vector4(c.r * k2, c.g * k2, c.b * k2, hgt);
        }

        /// <summary>Pale rose marble with soft veins and a skirting board. The decorated version has framed gold inlay panels.</summary>
        static Vector4 Marble(float u, float v, bool accent)
        {
            var rose = new Color(1.00f, 0.58f, 0.72f);
            float warp = Fbm(u, v, 4, 2, 4, 51, false);
            float cloud = Fbm(u, v, 6, 3, 4, 57, false);
            float vein = Mathf.Abs(Mathf.Sin((u * 8f + warp * 5f + v * 2f) * Mathf.PI * 2f));
            float vein2 = Mathf.Abs(Mathf.Sin((u * 19f - warp * 7f + v * 5f) * Mathf.PI * 2f));
            float line = Step(0.975f, 1.0f, vein) * 0.30f + Step(0.992f, 1.0f, vein2) * 0.10f;

            var c = Color.Lerp(rose * (0.92f + cloud * 0.14f), new Color(0.55f, 0.38f, 0.46f), line);
            float k = Ao(v);
            float hgt = line * -0.3f;

            if (v < 0.065f)
            {
                c = Color.Lerp(c, new Color(0.62f, 0.48f, 0.54f), 0.8f);
                hgt += 0.4f;
            }
            float lip = Mathf.Exp(-Mathf.Pow((v - 0.068f) / 0.004f, 2f));
            c = Color.Lerp(c, new Color(1f, 0.93f, 0.95f), lip * 0.7f);

            if (accent)
            {
                float fu = 0.035f / 6f, fv = 0.035f / 3f;
                for (int p = 0; p < 2; p++)
                {
                    float uMin = p == 0 ? 0.07f : 0.54f, uMax = p == 0 ? 0.46f : 0.93f;
                    const float vMin = 0.14f, vMax = 0.86f;
                    if (u >= uMin && u <= uMax && v >= vMin && v <= vMax)
                    {
                        bool frame = u < uMin + fu || u > uMax - fu || v < vMin + fv || v > vMax - fv;
                        if (frame)
                        {
                            c = new Color(0.94f, 0.78f, 0.44f);
                            hgt += 0.6f;
                        }
                        else
                        {
                            c *= 0.92f;
                            hgt -= 0.9f;
                        }
                    }
                }
            }
            return new Vector4(c.r * k, c.g * k, c.b * k, hgt);
        }

        /// <summary>Rough green-grey stones with mossy patches. The decorated version has a moss canopy and hanging vines.</summary>
        static Vector4 Moss(float u, float v, bool accent)
        {
            Worley(u, v, 18, 8, 71, false, out float f1, out float f2, out int cx, out int cy);
            float edge = f2 - f1;
            float mortar = 1f - Step(0.025f, 0.075f, edge);
            float tone = 0.78f + 0.36f * Hash(cx, cy, 77);
            float grain = Fbm(u, v, 96, 48, 3, 83, false);
            var stone = new Color(0.46f, 0.76f, 0.46f) * (tone * (0.92f + grain * 0.16f));
            var c = Color.Lerp(stone, new Color(0.26f, 0.30f, 0.27f), mortar);
            float hgt = Mathf.Clamp01(edge * 3f) * 0.8f + grain * 0.3f - mortar * 0.8f;

            float patch = Fbm(u, v, 5, 3, 4, 91, false);
            float moss = Step(0.50f, 0.70f, patch) * 0.9f;
            c = Color.Lerp(c, new Color(0.40f, 0.70f, 0.20f), moss);

            if (accent)
            {
                float canopy = Step(0.62f, 1.0f, v) * (0.5f + 0.5f * Periodic(u, v, 40, 8, 97, false));
                int strand = Mathf.FloorToInt(u * 40f);
                float within = u * 40f - strand;
                float strandLen = 0.25f + 0.6f * Hash(strand, 1, 101);
                float vine = (within > 0.2f && within < 0.8f && v > 1f - strandLen) ? 1f : 0f;
                float leaf = Step(0.82f, 0.95f, Periodic(u, v, 160, 80, 103, false));
                float cover = Mathf.Clamp01(canopy * 0.85f + vine * 0.9f);
                c = Color.Lerp(c, new Color(0.22f, 0.46f, 0.18f), cover);
                c = Color.Lerp(c, new Color(0.45f, 0.70f, 0.30f), leaf * cover);
                hgt += cover * 0.9f;
            }
            float k = Ao(v);
            return new Vector4(c.r * k, c.g * k, c.b * k, hgt);
        }

        // ---- Floors: neutral textures, tinted per zone by the material ---------------------------------------

        static void FloorTexture(string albedoPath, string normalPath, float normalStrength, System.Func<float, float, Vector4> shade)
        {
            const int size = 1024;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false, false);
            var px = new Color32[size * size];
            var height = new float[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var s = shade((x + 0.5f) / size, (y + 0.5f) / size);
                px[y * size + x] = new Color(Mathf.Clamp01(s.x), Mathf.Clamp01(s.y), Mathf.Clamp01(s.z), 1f);
                height[y * size + x] = s.w;
            }
            tex.SetPixels32(px);
            tex.Apply();
            Save(albedoPath, tex);
            Configure(albedoPath, false, true, TextureWrapMode.Repeat, 8);

            Save(normalPath, NormalFromHeight(height, size, size, normalStrength, true));
            Configure(normalPath, true, false, TextureWrapMode.Repeat, 8);
        }

        /// <summary>Large square tiles, four by four per 4 m cell, with fine grout lines.</summary>
        public static void FloorTiles(string albedoPath, string normalPath)
        {
            const int tiles = 4;
            var slate = new Color(0.52f, 0.51f, 0.58f);
            FloorTexture(albedoPath, normalPath, 2.2f, (u, v) =>
            {
                int tx = Mathf.FloorToInt(u * tiles), ty = Mathf.FloorToInt(v * tiles);
                float lx = u * tiles - tx, ly = v * tiles - ty;
                float cloud = Fbm(u, v, 8, 8, 4, 5, true);
                float grain = Periodic(u, v, 256, 256, 9, true);
                float edge = Mathf.Min(Mathf.Min(lx, 1f - lx), Mathf.Min(ly, 1f - ly)) * (1024f / tiles);
                float grout = 1f - Step(1.2f, 3.2f, edge);
                float bevel = 1f - 0.12f * (1f - Step(3f, 14f, edge));
                float tone = 0.88f + Hash(tx, ty, 7) * 0.22f;
                float shade = tone * (0.90f + cloud * 0.22f) * (0.97f + (grain - 0.5f) * 0.07f) * bevel * (1f - 0.55f * grout);
                return new Vector4(slate.r * shade, slate.g * shade, slate.b * shade, cloud * 0.3f + grain * 0.1f - grout * 1.5f);
            });
        }

        /// <summary>Irregular flagstone slabs, found by cellular noise, with dark joints.</summary>
        public static void FloorFlagstone(string albedoPath, string normalPath)
        {
            var stone = new Color(0.55f, 0.53f, 0.55f);
            FloorTexture(albedoPath, normalPath, 2.6f, (u, v) =>
            {
                Worley(u, v, 5, 5, 131, true, out float f1, out float f2, out int cx, out int cy);
                float edge = f2 - f1;
                float joint = 1f - Step(0.025f, 0.075f, edge);
                float tone = 0.82f + 0.32f * Hash(cx, cy, 137);
                float cloud = Fbm(u, v, 8, 8, 4, 139, true);
                float grain = Periodic(u, v, 256, 256, 149, true);
                float shade = tone * (0.90f + cloud * 0.22f) * (0.97f + (grain - 0.5f) * 0.08f) * (1f - 0.6f * joint);
                float bevel = 0.9f + 0.1f * Step(0.0f, 0.25f, edge);
                shade *= bevel;
                return new Vector4(stone.r * shade, stone.g * shade, stone.b * shade, Mathf.Clamp01(edge * 3f) * 0.8f + cloud * 0.3f - joint * 1.2f);
            });
        }

        /// <summary>A soft round glow: white, with the falloff stored in alpha.</summary>
        public static void Glow(string path)
        {
            const int s = 256;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false, false);
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float dx = (x + 0.5f) / s * 2f - 1f, dy = (y + 0.5f) / s * 2f - 1f;
                float r2 = dx * dx + dy * dy;
                float a = Mathf.Exp(-r2 * 5.5f) * Step(1f, 0.85f, Mathf.Sqrt(r2));
                // A tiny hot core makes the centre read as a light source.
                a += Mathf.Exp(-r2 * 70f) * 0.9f;
                byte b = (byte)(Mathf.Clamp01(a) * 255f);
                px[y * s + x] = new Color32(255, 255, 255, b);
            }
            tex.SetPixels32(px);
            tex.Apply();
            Save(path, tex);
            Configure(path, false, false, TextureWrapMode.Clamp, 1, false);
        }

        /// <summary>A tall light shaft: narrow gaussian across, strong near the base, fading away upward.</summary>
        public static void Beam(string path)
        {
            const int w = 128, h = 512;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w * 2f - 1f;
                float v = (y + 0.5f) / h;
                float across = Mathf.Exp(-u * u * 7f);
                float along = Mathf.Pow(1f - v, 0.85f) * Step(0f, 0.03f, v);
                byte b = (byte)(Mathf.Clamp01(across * along) * 255f);
                px[y * w + x] = new Color32(255, 255, 255, b);
            }
            tex.SetPixels32(px);
            tex.Apply();
            Save(path, tex);
            Configure(path, false, false, TextureWrapMode.Clamp, 1, false);
        }
    }
}
