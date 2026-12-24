using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Gyroslash.EditorTools
{
    /// <summary>
    /// Menü: Gyroslash → Arena Doku ve Materyallerini Üret
    /// Arenanın dokularını ve materyallerini Assets/Resources/Arena altına yazar. Hepsi bu koddan üretilir, dışarıdan
    /// alınmış asset yok, lisans derdi yok. Üretilen dosyalar repoda durur; bu menüye sadece görünümü değiştirmek
    /// istersen bas. DİKKAT: tekrar basmak materyallerde elle yapılmış ayarların üstüne yazar.
    ///
    /// Materyaller çalışma anında kodla değil asset olarak duruyor, çünkü build sadece projede kullanılan shader
    /// varyantlarını (normal map, saydam parçacık) içine alır.
    /// </summary>
    public static class ArenaAssetBaker
    {
        const string Folder = "Assets/Resources/Arena";

        [MenuItem("Gyroslash/Arena Doku ve Materyallerini Üret")]
        public static void Bake()
        {
            Directory.CreateDirectory(Folder);

            BakeStone(1024);
            BakeSand(1024);
            BakeWood(512);
            BakeCloth(256);
            BakeBanner(512, 1024);
            BakeSky(2048, 512);
            BakeFlame(128);
            BakeRadial("Glow", 64, d => Mathf.Pow(Mathf.Clamp01(1f - d), 2.2f));
            BakeRadial("Speck", 32, d => Mathf.Clamp01((0.9f - d) * 3f));
            BakeCrowdPalette();
            AssetDatabase.Refresh();

            foreach (var n in new[] { "Stone", "Sand", "Wood", "Cloth" })
            {
                Import(n, TextureImporterType.Default, true);
                Import(n + "_N", TextureImporterType.NormalMap, true);
            }
            Import("Banner", TextureImporterType.Default, false);
            Import("Sky", TextureImporterType.Default, true, mips: false);
            foreach (var n in new[] { "Flame", "Glow", "Speck" }) Import(n, TextureImporterType.Default, false);
            Import("CrowdPalette", TextureImporterType.Default, false, mips: false, point: true);

            Lit("Sand", "Sand", Color.white, 0.05f, 0f, 1f);
            Lit("Stone", "Stone", Color.white, 0.12f, 0f, 1f);
            Lit("TrimStone", "Stone", new Color(1f, 0.96f, 0.88f), 0.16f, 0f, 0.8f);
            Lit("DarkStone", "Stone", new Color(0.70f, 0.64f, 0.60f), 0.16f, 0f, 1.1f);
            Lit("Wood", "Wood", new Color(0.86f, 0.62f, 0.42f), 0.18f, 0f, 1f);
            Lit("DarkWood", "Wood", new Color(0.50f, 0.35f, 0.25f), 0.14f, 0f, 1f);
            Lit("Iron", null, new Color(0.17f, 0.17f, 0.19f), 0.48f, 0.75f, 0f);
            Lit("Bronze", null, new Color(0.80f, 0.53f, 0.22f), 0.60f, 0.85f, 0f);
            Lit("Crimson", "Cloth", new Color(0.62f, 0.09f, 0.08f), 0.06f, 0f, 0.7f);
            Lit("Cream", "Cloth", new Color(0.90f, 0.81f, 0.64f), 0.06f, 0f, 0.7f);
            Lit("Rope", "Cloth", new Color(0.66f, 0.50f, 0.30f), 0.04f, 0f, 1f);
            Lit("Banner", "Banner", Color.white, 0.08f, 0f, 0f);
            Lit("Hills", null, new Color(0.50f, 0.42f, 0.33f), 0f, 0f, 0f);
            Lit("Crowd", "CrowdPalette", Color.white, 0.05f, 0f, 0f);

            var coal = Lit("Coal", null, new Color(0.05f, 0.03f, 0.025f), 0.1f, 0f, 0f);
            coal.EnableKeyword("_EMISSION");
            coal.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            coal.SetColor("_EmissionColor", new Color(1.15f, 0.15f, 0.01f));

            var sky = Load("Sky", "Universal Render Pipeline/Unlit");
            sky.SetTexture("_BaseMap", Tex("Sky"));

            Particle("Flame", "Flame", true);
            Particle("Ember", "Speck", true);
            Particle("Dust", "Glow", false);

            AssetDatabase.SaveAssets();
            Debug.Log("[Gyroslash] Arena dokuları ve materyalleri üretildi: " + Folder);
        }

        // ---------- Dokular ----------

        /// <summary>Kesme taş duvar: 4 sıra, her sırada farklı enlerde bloklar. Kenarları pahlı, yer yer kırık ve çatlak.</summary>
        static void BakeStone(int size)
        {
            var col = new Color[size * size];
            var height = new float[size * size];
            var cuts = new[]
            {
                new[] { 0.00f, 0.38f, 0.66f },
                new[] { 0.14f, 0.50f, 0.84f },
                new[] { 0.04f, 0.30f, 0.70f },
                new[] { 0.20f, 0.58f, 0.86f }
            };
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var u = x / (float)size;
                var v = y / (float)size;
                var wobble = (Fbm(u, v, 14, 3, 5) - 0.5f) * 0.008f;
                var row = Mathf.Min(3, (int)(v * 4f));
                var vIn = v * 4f - row;
                var edgeV = Mathf.Min(vIn, 1f - vIn) / 4f;
                Block(cuts[row], u, out var block, out var edgeU);
                var d = Mathf.Min(edgeU, edgeV) + wobble;

                var id = row * 3 + block;
                var chip = Step(0.62f, 0.74f, Fbm(u, v, 9, 3, 31)) * Mathf.Clamp01(1f - d / 0.035f);
                var bevel = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((d - 0.0015f) / 0.007f));
                var surface = Fbm(u, v, 7, 5, 11);
                var grain = Fbm(u, v, 90, 2, 17);
                var pit = Step(0.70f, 0.80f, Fbm(u, v, 46, 2, 23));
                var crackN = Mathf.Abs(Fbm(u, v, 5, 4, 41 + id) - 0.5f);
                var crack = Hash(id, 7) > 0.62f ? Mathf.Clamp01(1f - crackN / 0.006f) * Mathf.Clamp01(d / 0.02f) : 0f;

                height[y * size + x] = bevel * (0.72f + 0.20f * surface + 0.05f * grain) - chip * 0.35f - pit * 0.10f - crack * 0.22f;

                var tone = 0.86f + 0.26f * Hash(id, 1);
                var warm = Hash(id, 2);
                var baseCol = Color.Lerp(new Color(0.74f, 0.65f, 0.52f), new Color(0.80f, 0.68f, 0.50f), warm);
                var c = baseCol * (tone * (0.86f + 0.26f * surface) * (0.95f + 0.10f * grain));
                c *= Mathf.Lerp(0.90f, 1.05f, vIn);                                       // alt kenar hafif kirli
                c = Color.Lerp(c, c * 1.12f, Band(d, 0.006f, 0.014f));                    // aşınmış açık kenar
                c = Color.Lerp(c, c * 0.72f, Mathf.Max(pit * 0.6f, crack));
                c = Color.Lerp(new Color(0.36f, 0.29f, 0.22f), c, bevel);
                c = Color.Lerp(c, c * 0.84f, chip);
                col[y * size + x] = Opaque(c);
            }
            Save("Stone", size, size, col);
            SaveNormal("Stone_N", size, height, 9f);
        }

        static void Block(float[] cuts, float u, out int block, out float edge)
        {
            block = cuts.Length - 1;
            for (var i = 0; i < cuts.Length; i++) if (u >= cuts[i]) block = i;
            if (u < cuts[0]) block = cuts.Length - 1;
            edge = 1f;
            foreach (var c in cuts)
            {
                var d = Mathf.Abs(u - c);
                edge = Mathf.Min(edge, Mathf.Min(d, 1f - d));
            }
        }

        static void BakeSand(int size)
        {
            var col = new Color[size * size];
            var height = new float[size * size];
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var u = x / (float)size;
                var v = y / (float)size;
                var broad = Fbm(u, v, 3, 4, 3);
                var warp = Fbm(u, v, 4, 3, 9);
                var ripple = 0.5f + 0.5f * Mathf.Sin((v * 26f + warp * 5f) * Mathf.PI * 2f);
                var rippleMask = Step(0.42f, 0.68f, Fbm(u, v, 3, 2, 57));
                var grain = Fbm(u, v, 200, 2, 13);
                var clump = Fbm(u, v, 26, 3, 19);
                var pebble = Pebble(u, v, 34, 71, out var pebbleTone);

                height[y * size + x] = broad * 0.8f + ripple * rippleMask * 0.10f + clump * 0.22f + grain * 0.07f + pebble * 0.28f;

                var c = Color.Lerp(new Color(0.66f, 0.54f, 0.40f), new Color(0.80f, 0.69f, 0.53f), 0.25f + 0.55f * broad + 0.2f * clump);
                c *= 0.90f + 0.20f * grain;
                c *= 1f - 0.05f * rippleMask * (1f - ripple);
                c = Color.Lerp(c, new Color(0.52f, 0.45f, 0.37f) * (0.75f + 0.6f * pebbleTone), Mathf.Clamp01(pebble * 3f) * 0.85f);
                col[y * size + x] = Opaque(c);
            }
            Save("Sand", size, size, col);
            SaveNormal("Sand_N", size, height, 7f);
        }

        /// <summary>Seyrek çakıl: her hücrede belli ihtimalle bir taş. Dönen değer 0..1 kubbe yüksekliği.</summary>
        static float Pebble(float u, float v, int cells, int seed, out float tone)
        {
            var best = 0f;
            tone = 0f;
            var cx = Mathf.FloorToInt(u * cells);
            var cy = Mathf.FloorToInt(v * cells);
            for (var j = -1; j <= 1; j++)
            for (var i = -1; i <= 1; i++)
            {
                var px = Mod(cx + i, cells);
                var py = Mod(cy + j, cells);
                var h = Hash(px + py * cells, seed);
                if (h < 0.88f) continue;
                var ox = cx + i + 0.25f + 0.5f * Hash(px + py * cells, seed + 1);
                var oy = cy + j + 0.25f + 0.5f * Hash(px + py * cells, seed + 2);
                var r = Mathf.Lerp(0.07f, 0.24f, Mathf.Pow(Hash(px + py * cells, seed + 3), 3f));
                var d = new Vector2(u * cells - ox, (v * cells - oy) * 1.3f).magnitude / r;
                if (d >= 1f) continue;
                var k = Mathf.Sqrt(1f - d * d) * (r / 0.24f);
                if (k > best) { best = k; tone = Hash(px + py * cells, seed + 4); }
            }
            return best;
        }

        /// <summary>Dikey tahtalar: damar V boyunca akar, U boyunca 4 tahta.</summary>
        static void BakeWood(int size)
        {
            var col = new Color[size * size];
            var height = new float[size * size];
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var u = x / (float)size;
                var v = y / (float)size;
                var plank = Mathf.Min(3, (int)(u * 4f));
                var inP = u * 4f - plank;
                var edge = Mathf.Min(inP, 1f - inP);
                var warp = Fbm(u, v, 4, 3, 5 + plank) * 0.09f;
                var grain = Noise(u * 40f + warp * 40f, v * 2f, 40, 2, 3 + plank);
                var fine = Noise(u * 120f + warp * 60f, v * 5f, 120, 5, 21);
                var gap = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(edge / 0.05f));

                height[y * size + x] = gap * (0.7f + 0.22f * grain + 0.08f * fine);
                var tone = 0.80f + 0.32f * Hash(plank, 9);
                var c = Color.Lerp(new Color(0.56f, 0.44f, 0.33f), new Color(0.96f, 0.86f, 0.72f), 0.65f * grain + 0.35f * fine) * tone;
                c = Color.Lerp(new Color(0.16f, 0.11f, 0.08f), c, gap);
                col[y * size + x] = Opaque(c);
            }
            Save("Wood", size, size, col);
            SaveNormal("Wood_N", size, height, 4f);
        }

        static void BakeCloth(int size)
        {
            var col = new Color[size * size];
            var height = new float[size * size];
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var u = x / (float)size;
                var v = y / (float)size;
                var weave = 0.5f + 0.25f * (Mathf.Sin(u * 48f * Mathf.PI * 2f) + Mathf.Sin(v * 48f * Mathf.PI * 2f));
                var worn = Fbm(u, v, 4, 4, 8);
                height[y * size + x] = weave * 0.35f + worn * 0.4f;
                var k = 0.80f + 0.24f * worn + 0.06f * weave;
                col[y * size + x] = new Color(k, k, k, 1f);
            }
            Save("Cloth", size, size, col);
            SaveNormal("Cloth_N", size, height, 1.6f);
        }

        /// <summary>Kırmızı sancak: altın çerçeve, defne çelengi içinde dikey kılıç.</summary>
        static void BakeBanner(int w, int h)
        {
            var col = new Color[w * h];
            var gold = new Color(0.86f, 0.63f, 0.25f);
            for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                var u = x / (float)w;
                var v = y / (float)h;
                var p = new Vector2((u - 0.5f) * 1f, (v - 0.56f) * 2f); // birim = sancak eni
                var weave = 0.95f + 0.05f * Mathf.Sin(x * 1.6f) * Mathf.Sin(y * 1.6f);
                var worn = Fbm(u, v, 4, 4, 77);
                var c = new Color(0.60f, 0.075f, 0.065f) * (0.78f + 0.36f * worn);

                var m = 0f;
                var side = Mathf.Min(u, 1f - u);
                m = Mathf.Max(m, Band(side, 0.045f, 0.075f));
                m = Mathf.Max(m, Band(side, 0.090f, 0.100f));
                m = Mathf.Max(m, Band(1f - v, 0.025f, 0.045f));

                // Defne çelengi: çember üstüne dizilmiş yapraklar, tepesi açık.
                for (var s = -1; s <= 1; s += 2)
                for (var i = 0; i < 9; i++)
                {
                    var a = Mathf.Lerp(-82f, 52f, i / 8f) * Mathf.Deg2Rad;
                    var center = new Vector2(Mathf.Cos(a) * s, Mathf.Sin(a)) * 0.27f;
                    var tangent = new Vector2(-Mathf.Sin(a) * s, Mathf.Cos(a));
                    var outward = center.normalized;
                    for (var o = -1; o <= 1; o += 2)
                    {
                        var dir = (tangent + outward * (0.55f * o)).normalized;
                        m = Mathf.Max(m, Leaf(p - center - dir * 0.035f, dir, 0.052f, 0.017f));
                    }
                }

                // Kılıç.
                var q = p;
                m = Mathf.Max(m, Box(q - new Vector2(0f, 0.045f), 0.022f * Mathf.Clamp01((0.30f - q.y) / 0.08f), 0.255f));
                m = Mathf.Max(m, Box(q - new Vector2(0f, -0.215f), 0.095f, 0.016f));
                m = Mathf.Max(m, Box(q - new Vector2(0f, -0.275f), 0.013f, 0.055f));
                m = Mathf.Max(m, Mathf.Clamp01((0.028f - (q - new Vector2(0f, -0.345f)).magnitude) * 300f));

                c = Color.Lerp(c, gold * (0.80f + 0.34f * worn), m) * weave;
                c *= Mathf.Lerp(0.78f, 1f, Mathf.Clamp01(v * 3f));  // etek ucu tozlu ve koyu
                col[y * w + x] = Opaque(c);
            }
            Save("Banner", w, h, col);
        }

        static float Leaf(Vector2 p, Vector2 dir, float len, float width)
        {
            var along = Vector2.Dot(p, dir) / len;
            if (Mathf.Abs(along) >= 1f) return 0f;
            var across = Mathf.Abs(p.x * dir.y - p.y * dir.x);
            return Mathf.Clamp01((width * (1f - along * along) - across) * 300f);
        }

        static float Box(Vector2 p, float hx, float hy) =>
            Mathf.Clamp01((hx - Mathf.Abs(p.x)) * 300f) * Mathf.Clamp01((hy - Mathf.Abs(p.y)) * 300f);

        /// <summary>Öğleden sonra göğü. U = ufuk boyunca tur (güneş U=SunU'da), V = ufuktan tepeye.</summary>
        static void BakeSky(int w, int h)
        {
            var col = new Color[w * h];
            var horizon = new Color(0.93f, 0.80f, 0.62f);
            var mid = new Color(0.50f, 0.66f, 0.80f);
            var zenith = new Color(0.17f, 0.36f, 0.62f);
            for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                var u = x / (float)w;
                var v = y / (float)h;
                var c = v < 0.30f
                    ? Color.Lerp(horizon, mid, Mathf.SmoothStep(0f, 1f, v / 0.30f))
                    : Color.Lerp(mid, zenith, Mathf.SmoothStep(0f, 1f, (v - 0.30f) / 0.70f));

                // Bulutlar tepeye doğru kutup sıkışmasını gizlemek için söner.
                var n = Noise(u * 10f, v * 9f, 10, 64, 4) * 0.55f + Noise(u * 24f, v * 22f, 24, 64, 6) * 0.28f + Noise(u * 60f, v * 50f, 60, 64, 8) * 0.17f;
                var cover = Step(0.52f, 0.68f, n) * Mathf.Clamp01(v / 0.10f) * Mathf.Clamp01((0.80f - v) / 0.30f);
                var shade = Step(0.52f, 0.85f, n);
                c = Color.Lerp(c, Color.Lerp(new Color(1f, 0.94f, 0.84f), new Color(0.80f, 0.74f, 0.72f), shade), cover * 0.85f);
                col[y * w + x] = Opaque(c);
            }
            Save("Sky", w, h, col);
        }

        static void BakeFlame(int size)
        {
            var col = new Color[size * size];
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var v = y / (float)(size - 1);
                var u = x / (float)(size - 1) - 0.5f;
                var sway = Mathf.Sin(v * 6.5f) * 0.05f * v;
                var width = 0.36f * Mathf.Pow(Mathf.Clamp01(v / 0.22f), 0.5f) * Mathf.Pow(1f - v, 0.75f) + 0.001f;
                var d = Mathf.Abs(u + sway) / width;
                var a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - d) * 1.6f)) * Mathf.Clamp01((1f - v) * 4f) * Mathf.Clamp01(v * 9f);
                col[y * size + x] = new Color(1f, 1f, 1f, a);
            }
            Save("Flame", size, size, col);
        }

        static void BakeRadial(string name, int size, Func<float, float> alpha)
        {
            var col = new Color[size * size];
            var half = size * 0.5f;
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
                col[y * size + x] = new Color(1f, 1f, 1f, alpha(new Vector2(x + 0.5f - half, y + 0.5f - half).magnitude / half));
            Save(name, size, size, col);
        }

        /// <summary>ArenaCrowd.Swatch ile aynı sıra: 0-9 kumaş, 10-13 ten, 14-15 saç ve göz için koyu tonlar.</summary>
        static void BakeCrowdPalette()
        {
            var c = new[]
            {
                new Color(0.86f, 0.80f, 0.68f), new Color(0.78f, 0.70f, 0.56f), new Color(0.66f, 0.20f, 0.15f), new Color(0.76f, 0.52f, 0.20f),
                new Color(0.28f, 0.40f, 0.52f), new Color(0.42f, 0.46f, 0.26f), new Color(0.58f, 0.36f, 0.22f), new Color(0.46f, 0.26f, 0.38f),
                new Color(0.90f, 0.87f, 0.80f), new Color(0.36f, 0.29f, 0.24f), new Color(0.88f, 0.67f, 0.50f), new Color(0.76f, 0.54f, 0.38f),
                new Color(0.56f, 0.37f, 0.25f), new Color(0.40f, 0.26f, 0.18f), new Color(0.13f, 0.09f, 0.07f), new Color(0.36f, 0.22f, 0.12f)
            };
            Save("CrowdPalette", 4, 4, c);
        }

        // ---------- Gürültü (hepsi kenarlarda dikişsiz) ----------

        static float Fbm(float u, float v, int period, int octaves, int seed)
        {
            float sum = 0f, amp = 0.5f, total = 0f;
            for (var o = 0; o < octaves; o++)
            {
                sum += Noise(u * period, v * period, period, period, seed + o * 13) * amp;
                total += amp;
                amp *= 0.5f;
                period *= 2;
            }
            return sum / total;
        }

        static float Noise(float x, float y, int px, int py, int seed)
        {
            var x0 = Mathf.FloorToInt(x);
            var y0 = Mathf.FloorToInt(y);
            var fx = x - x0;
            var fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float H(int i, int j) => Hash(Mod(i, px) + Mod(j, py) * 4099, seed);
            return Mathf.Lerp(Mathf.Lerp(H(x0, y0), H(x0 + 1, y0), fx), Mathf.Lerp(H(x0, y0 + 1), H(x0 + 1, y0 + 1), fx), fy);
        }

        static float Hash(int n, int seed)
        {
            unchecked
            {
                var h = (uint)n * 374761393u + (uint)seed * 668265263u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                h *= 2246822519u;
                h ^= h >> 13;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }

        static float Step(float from, float to, float x) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((x - from) / (to - from)));

        static int Mod(int a, int m) => ((a % m) + m) % m;

        static float Band(float d, float from, float to)
        {
            var soft = (to - from) * 0.15f;
            return Mathf.Clamp01((d - from) / soft) * Mathf.Clamp01((to - d) / soft);
        }

        static Color Opaque(Color c) => new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), 1f);

        // ---------- Kaydetme ----------

        static void Save(string name, int w, int h, Color[] pixels)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels(pixels);
            File.WriteAllBytes($"{Folder}/{name}.png", tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        static void SaveNormal(string name, int size, float[] height, float strength)
        {
            var pixels = new Color[size * size];
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var dx = (height[y * size + Mod(x + 1, size)] - height[y * size + Mod(x - 1, size)]) * strength;
                var dy = (height[Mod(y + 1, size) * size + x] - height[Mod(y - 1, size) * size + x]) * strength;
                var n = new Vector3(-dx, -dy, 1f).normalized * 0.5f;
                pixels[y * size + x] = new Color(n.x + 0.5f, n.y + 0.5f, n.z + 0.5f, 1f);
            }
            Save(name, size, size, pixels);
        }

        static void Import(string name, TextureImporterType type, bool repeat, bool mips = true, bool point = false)
        {
            var imp = (TextureImporter)AssetImporter.GetAtPath($"{Folder}/{name}.png");
            imp.textureType = type;
            imp.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            imp.mipmapEnabled = mips;
            imp.filterMode = point ? FilterMode.Point : FilterMode.Trilinear;
            imp.anisoLevel = mips ? 8 : 1;
            imp.alphaIsTransparency = type == TextureImporterType.Default;
            imp.textureCompression = point ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
            imp.SaveAndReimport();
        }

        static Texture2D Tex(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{Folder}/{name}.png");

        static Material Load(string name, string shader)
        {
            var path = $"{Folder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find(shader));
                AssetDatabase.CreateAsset(mat, path);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material Lit(string name, string texture, Color tint, float smoothness, float metallic, float bump)
        {
            var mat = Load(name, "Universal Render Pipeline/Lit");
            mat.SetColor("_BaseColor", tint);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
            if (texture != null) mat.SetTexture("_BaseMap", Tex(texture));
            if (texture != null && bump > 0f)
            {
                mat.SetTexture("_BumpMap", Tex(texture + "_N"));
                mat.SetFloat("_BumpScale", bump);
                mat.EnableKeyword("_NORMALMAP");
            }
            return mat;
        }

        static void Particle(string name, string texture, bool additive)
        {
            var mat = Load(name, "Universal Render Pipeline/Particles/Unlit");
            mat.SetTexture("_BaseMap", Tex(texture));
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", additive ? 2f : 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)RenderQueue.Transparent;
        }
    }
}
