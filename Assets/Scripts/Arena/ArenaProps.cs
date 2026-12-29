using System.Collections.Generic;
using UnityEngine;
using MeshBuilder = Gyroslash.Round.ColosseumBuilder.MeshBuilder;

namespace Gyroslash.Round
{
    /// <summary>
    /// Arenanın sabit eşyaları (mangal, meşale, fıçı, sandık, silah rafı...). Aynı materyaldeki bütün parçalar tek
    /// mesh'te toplanır, yani yüzlerce obje yerine materyal başına bir obje oluşur.
    /// </summary>
    public sealed class ArenaProps
    {
        private const float WoodTile = 0.7f;
        private static readonly Rect Unit = new Rect(0f, 0f, 1f, 1f);

        private readonly Dictionary<string, MeshBuilder> _byMaterial = new Dictionary<string, MeshBuilder>();
        private Matrix4x4 _place = Matrix4x4.identity;

        public IEnumerable<KeyValuePair<string, MeshBuilder>> Batches => _byMaterial;

        private MeshBuilder On(string material)
        {
            if (!_byMaterial.TryGetValue(material, out var mb))
                _byMaterial[material] = mb = new MeshBuilder();
            mb.Xform = _place;
            return mb;
        }

        private void At(Vector3 pos, Quaternion rot, float scale = 1f)
        {
            _place = Matrix4x4.TRS(pos, rot, Vector3.one * scale);
        }

        private void Wood(string mat, Vector3 center, Vector3 size, Quaternion? rot = null) =>
            On(mat).AddBlock(center, size, rot ?? Quaternion.identity, WoodTile);

        private void Metal(string mat, Vector3 center, Vector3 size, Quaternion? rot = null) =>
            On(mat).AddBox(center, size, rot ?? Quaternion.identity, Unit);

        private void Turn(string mat, Vector3 origin, Quaternion rot, int sides, params float[] radiusHeight)
        {
            var profile = new Vector2[radiusHeight.Length / 2];
            for (var i = 0; i < profile.Length; i++)
                profile[i] = new Vector2(radiusHeight[i * 2], radiusHeight[i * 2 + 1]);
            On(mat).AddLathe(origin, rot, profile, sides, WoodTile);
        }

        private void Bar(string mat, Vector3 from, Vector3 to, float width)
        {
            var d = to - from;
            Metal(mat, (from + to) * 0.5f, new Vector3(width, d.magnitude, width), Quaternion.FromToRotation(Vector3.up, d));
        }

        /// <summary>Üç ayaklı bronz mangal. Ateşin çıkış noktası yerelde (0, 1.22, 0).</summary>
        public void Brazier(Vector3 pos, int seed)
        {
            At(pos, Quaternion.Euler(0f, seed * 47f, 0f));
            On("DarkStone").AddLathe(Vector3.zero, Quaternion.identity,
                new[] { new Vector2(0.46f, 0f), new Vector2(0.46f, 0.12f), new Vector2(0.38f, 0.16f), new Vector2(0.38f, 0.24f), new Vector2(0f, 0.24f) }, 8, 1.2f);
            for (var i = 0; i < 3; i++)
            {
                var a = i * 120f * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                Bar("Iron", dir * 0.30f + Vector3.up * 0.24f, dir * 0.13f + Vector3.up * 0.66f, 0.05f);
                Bar("Iron", dir * 0.13f + Vector3.up * 0.64f, dir * 0.30f + Vector3.up * 1.02f, 0.05f);
                Metal("Bronze", dir * 0.31f + Vector3.up * 0.27f, new Vector3(0.10f, 0.07f, 0.12f), Quaternion.LookRotation(dir));
            }
            Turn("Bronze", Vector3.zero, Quaternion.identity, 10, 0.135f, 0.62f, 0.17f, 0.65f, 0.135f, 0.68f);
            // Çanak: dış yüz, ağız, sonra içeri.
            Turn("Iron", Vector3.zero, Quaternion.identity, 12, 0.0f, 0.88f, 0.20f, 0.90f, 0.36f, 1.02f, 0.41f, 1.17f);
            Turn("Bronze", Vector3.zero, Quaternion.identity, 12, 0.41f, 1.15f, 0.455f, 1.18f, 0.445f, 1.23f, 0.38f, 1.22f, 0.36f, 1.13f);
            Turn("Coal", Vector3.zero, Quaternion.identity, 9, 0.37f, 1.14f, 0.24f, 1.19f, 0f, 1.21f);
            for (var i = 0; i < 9; i++)
            {
                var a = (i * 40f + Rand(seed, i) * 25f) * Mathf.Deg2Rad;
                var r = 0.10f + 0.20f * Rand(seed, i + 20);
                Metal(i % 3 == 0 ? "Coal" : "Iron", new Vector3(Mathf.Sin(a) * r, 1.205f, Mathf.Cos(a) * r), Vector3.one * (0.08f + 0.05f * Rand(seed, i + 40)),
                    Quaternion.Euler(Rand(seed, i) * 90f, Rand(seed, i + 7) * 90f, 30f));
            }
            for (var i = 0; i < 3; i++) // çapraz odunlar
                Wood("DarkWood", new Vector3(0f, 1.25f, 0f), new Vector3(0.07f, 0.52f, 0.07f), Quaternion.Euler(0f, i * 62f, 74f));
        }

        /// <summary>Duvar meşalesi. Yerel -Z arenaya bakar, alev noktası (0, 0.50, -0.34).</summary>
        public void Torch(Vector3 pos, Quaternion rot)
        {
            At(pos, rot);
            Metal("Iron", new Vector3(0f, 0.05f, -0.03f), new Vector3(0.13f, 0.34f, 0.05f));
            Bar("Iron", new Vector3(0f, 0.02f, -0.03f), new Vector3(0f, 0.12f, -0.27f), 0.045f);
            Turn("Iron", new Vector3(0f, 0.10f, -0.265f), Quaternion.Euler(-12f, 0f, 0f), 8, 0.045f, 0f, 0.055f, 0.03f, 0.045f, 0.06f);
            Turn("DarkWood", new Vector3(0f, -0.16f, -0.22f), Quaternion.Euler(-12f, 0f, 0f), 7, 0f, 0f, 0.022f, 0.01f, 0.036f, 0.50f);
            Turn("Iron", new Vector3(0f, 0.32f, -0.315f), Quaternion.Euler(-12f, 0f, 0f), 8, 0.04f, 0f, 0.095f, 0.10f, 0.105f, 0.17f, 0.085f, 0.17f, 0.07f, 0.12f);
            Turn("Coal", new Vector3(0f, 0.32f, -0.315f), Quaternion.Euler(-12f, 0f, 0f), 7, 0.082f, 0.12f, 0.07f, 0.20f, 0f, 0.24f);
        }

        public void Barrel(Vector3 pos, float yaw, bool lying = false)
        {
            At(lying ? pos + Vector3.up * 0.33f : pos, lying ? Quaternion.Euler(90f, yaw, 0f) : Quaternion.Euler(0f, yaw, 0f));
            var y = lying ? -0.45f : 0f;
            var o = new Vector3(0f, y, 0f);
            Turn("Wood", o, Quaternion.identity, 14, 0.255f, 0f, 0.300f, 0.20f, 0.325f, 0.45f, 0.300f, 0.70f, 0.255f, 0.90f);
            Turn("DarkWood", o, Quaternion.identity, 14, 0.255f, 0.90f, 0.225f, 0.90f, 0.225f, 0.86f, 0f, 0.86f);
            if (lying) Turn("DarkWood", o, Quaternion.identity, 14, 0f, 0.03f, 0.225f, 0.03f, 0.225f, 0f, 0.255f, 0f);
            foreach (var h in new[] { 0.06f, 0.26f, 0.60f, 0.79f })
            {
                float R(float t) => 0.255f + 0.07f * (1f - Mathf.Pow(Mathf.Abs(t - 0.45f) / 0.45f, 1.7f)) + 0.010f;
                Turn("Iron", o, Quaternion.identity, 14, R(h) - 0.02f, h, R(h), h, R(h + 0.05f), h + 0.05f, R(h + 0.05f) - 0.02f, h + 0.05f);
            }
        }

        /// <summary>Tahta kaplı, köşeleri takozlu sandık. pos: tabanın ortası.</summary>
        public void Crate(Vector3 pos, float yaw, Vector3 size)
        {
            At(pos, Quaternion.Euler(0f, yaw, 0f));
            var c = Vector3.up * (size.y * 0.5f);
            Wood("Wood", c, size * 0.94f);
            const float b = 0.075f;
            for (var axis = 0; axis < 3; axis++)
            for (var i = -1; i <= 1; i += 2)
            for (var j = -1; j <= 1; j += 2)
            {
                var a1 = (axis + 1) % 3;
                var a2 = (axis + 2) % 3;
                var p = Vector3.zero;
                p[a1] = i * (size[a1] - b) * 0.5f;
                p[a2] = j * (size[a2] - b) * 0.5f;
                var s = Vector3.one * b;
                s[axis] = size[axis] - (axis == 1 ? 0f : b * 0.5f);
                Wood("DarkWood", c + p, s);
                if (axis == 1) Metal("Iron", c + p + Vector3.up * (size.y * 0.5f - 0.05f), new Vector3(b, 0.09f, b) * 1.12f);
            }
            // Ön ve arkada çapraz destek.
            var ang = Mathf.Atan2(size.x - b, size.y - b) * Mathf.Rad2Deg;
            for (var s = -1; s <= 1; s += 2)
                Wood("DarkWood", c + Vector3.forward * (s * size.z * 0.48f), new Vector3(b * 0.9f, new Vector2(size.x, size.y).magnitude - b * 2.2f, 0.035f), Quaternion.Euler(0f, 0f, s * ang));
        }

        public void WeaponRack(Vector3 pos, Quaternion rot)
        {
            At(pos, rot);
            for (var s = -1; s <= 1; s += 2)
            {
                Wood("DarkWood", new Vector3(0.78f * s, 0.72f, 0.12f), new Vector3(0.09f, 1.50f, 0.09f), Quaternion.Euler(-9f, 0f, 0f));
                Wood("DarkWood", new Vector3(0.78f * s, 0.66f, 0.36f), new Vector3(0.07f, 1.36f, 0.07f), Quaternion.Euler(16f, 0f, 0f) * Quaternion.Euler(-32f, 0f, 0f));
                Wood("DarkWood", new Vector3(0.78f * s, 0.05f, 0.24f), new Vector3(0.11f, 0.10f, 0.80f));
            }
            Wood("Wood", new Vector3(0f, 0.42f, 0.04f), new Vector3(1.66f, 0.10f, 0.07f));
            Wood("Wood", new Vector3(0f, 1.26f, 0.17f), new Vector3(1.66f, 0.10f, 0.07f));

            var lean = Quaternion.Euler(9f, 0f, 0f);
            foreach (var x in new[] { -0.62f, -0.44f, 0.46f, 0.64f })
                Spear(new Vector3(x, 0.02f, -0.16f), lean * Quaternion.Euler(0f, 0f, x * 3f));
            RoundShield(new Vector3(0.01f, 0.86f, -0.02f), Quaternion.Euler(-81f, 0f, 0f), 0.40f);
        }

        /// <summary>Yerel +Y boyunca mızrak, dibi origin'de.</summary>
        private void Spear(Vector3 origin, Quaternion rot)
        {
            Turn("Wood", origin, rot, 6, 0f, 0f, 0.019f, 0.01f, 0.017f, 1.80f);
            Turn("Bronze", origin, rot, 6, 0.028f, 1.72f, 0.030f, 1.78f, 0.018f, 1.86f);
            Turn("Iron", origin, rot, 4, 0.016f, 1.84f, 0.050f, 1.93f, 0.034f, 2.02f, 0f, 2.16f);
        }

        /// <summary>Yuvarlak kalkan, yüzü yerel +Y'ye bakar.</summary>
        private void RoundShield(Vector3 origin, Quaternion rot, float r)
        {
            Turn("Crimson", origin, rot, 16, r, 0f, r * 0.62f, 0.055f, r * 0.24f, 0.075f);
            Turn("Bronze", origin, rot, 16, r * 1.02f, -0.02f, r * 1.05f, 0.012f, r * 0.93f, 0.028f);
            Turn("Bronze", origin, rot, 16, r * 0.58f, 0.055f, r * 0.56f, 0.070f, r * 0.51f, 0.066f);
            Turn("Bronze", origin, rot, 10, r * 0.30f, 0.065f, r * 0.24f, 0.10f, r * 0.12f, 0.14f, 0f, 0.15f);
            Turn("DarkWood", origin, rot, 16, 0f, -0.02f, r * 1.02f, -0.02f);
        }

        public void ChariotWheel(Vector3 pos, Quaternion rot)
        {
            At(pos, rot);
            const int seg = 16;
            for (var i = 0; i < seg; i++)
            {
                var a = (i + 0.5f) * 360f / seg;
                var q = Quaternion.Euler(0f, 0f, -a);
                Wood("DarkWood", q * new Vector3(0f, 0.54f, 0f), new Vector3(0.225f, 0.09f, 0.09f), q);
                Metal("Iron", q * new Vector3(0f, 0.592f, 0f), new Vector3(0.242f, 0.020f, 0.10f), q);
            }
            for (var i = 0; i < 8; i++)
            {
                var q = Quaternion.Euler(0f, 0f, i * 45f);
                Wood("Wood", q * new Vector3(0f, 0.30f, 0f), new Vector3(0.055f, 0.44f, 0.045f), q);
            }
            var side = Quaternion.Euler(90f, 0f, 0f);
            Turn("DarkWood", Vector3.zero, side, 10, 0f, -0.11f, 0.08f, -0.11f, 0.11f, 0f, 0.08f, 0.11f, 0f, 0.11f);
            Turn("Bronze", Vector3.zero, side, 10, 0.09f, 0.07f, 0.095f, 0.11f, 0.05f, 0.14f, 0f, 0.14f);
            Turn("Bronze", Vector3.zero, side, 10, 0f, -0.14f, 0.05f, -0.14f, 0.095f, -0.11f, 0.09f, -0.07f);
        }

        /// <summary>Talim direği: halat sarılı kütük, çapraz kol, üstünde eski bir miğfer ve kalkan.</summary>
        public void TrainingPell(Vector3 pos, Quaternion rot)
        {
            At(pos, rot);
            On("DarkStone").AddLathe(Vector3.zero, Quaternion.identity,
                new[] { new Vector2(0.36f, 0f), new Vector2(0.33f, 0.14f), new Vector2(0.14f, 0.18f) }, 8, 1.2f);
            Turn("Wood", Vector3.zero, Quaternion.identity, 9, 0.125f, 0.12f, 0.110f, 0.90f, 0.115f, 1.55f, 0.09f, 1.60f, 0f, 1.60f);
            foreach (var y in new[] { 0.52f, 0.92f })
                for (var i = 0; i < 5; i++)
                    Turn("Rope", new Vector3(0f, y + i * 0.042f, 0f), Quaternion.Euler(3f, i * 40f, 0f), 9, 0.120f, 0f, 0.142f, 0.012f, 0.142f, 0.030f, 0.120f, 0.042f);
            Wood("DarkWood", new Vector3(0f, 1.28f, 0f), new Vector3(1.05f, 0.09f, 0.09f), Quaternion.Euler(0f, 0f, 4f));
            for (var s = -1; s <= 1; s += 2)
                Turn("Rope", new Vector3(0.44f * s, 1.28f + 0.03f * s, 0f), Quaternion.Euler(0f, 0f, 90f), 8, 0.05f, -0.06f, 0.075f, -0.05f, 0.075f, 0.05f, 0.05f, 0.06f);
            Turn("Bronze", new Vector3(0f, 1.48f, 0f), Quaternion.identity, 10, 0.19f, 0f, 0.165f, 0.02f, 0.160f, 0.16f, 0.11f, 0.26f, 0f, 0.30f);
            Metal("Crimson", new Vector3(0f, 1.80f, -0.01f), new Vector3(0.035f, 0.13f, 0.30f));
            RoundShield(new Vector3(-0.42f, 1.08f, -0.09f), Quaternion.Euler(-88f, 0f, 0f), 0.27f);
        }

        /// <summary>Duvarda halkadan sarkan zincir. Yerel -Z arenaya bakar.</summary>
        public void WallChain(Vector3 pos, Quaternion rot, int links)
        {
            At(pos, rot);
            Metal("Iron", new Vector3(0f, 0.02f, -0.02f), new Vector3(0.13f, 0.13f, 0.05f));
            for (var i = 0; i < links; i++)
            {
                var c = new Vector3(0f, -0.05f - i * 0.095f, -0.07f);
                var q = Quaternion.Euler(0f, i % 2 == 0 ? 0f : 90f, 0f);
                for (var s = -1; s <= 1; s += 2)
                {
                    Metal("Iron", c + q * new Vector3(0.028f * s, 0f, 0f), new Vector3(0.018f, 0.105f, 0.018f), q);
                    Metal("Iron", c + q * new Vector3(0f, 0.055f * s, 0f), new Vector3(0.060f, 0.018f, 0.018f), q);
                }
            }
            Turn("Iron", new Vector3(0f, -0.13f - links * 0.095f, -0.07f), Quaternion.Euler(90f, 0f, 0f), 10, 0.085f, -0.015f, 0.085f, 0.015f, 0.060f, 0.015f, 0.060f, -0.015f, 0.085f, -0.015f);
        }

        /// <summary>Duvar diplerine saçılmış taşlar. Dövüş alanının ortası boş kalır.</summary>
        public void Rubble(int count)
        {
            for (var i = 0; i < count; i++)
            {
                var angle = Rand(i, 61) * 360f;
                if (Mathf.Abs(Mathf.DeltaAngle(angle, 0f)) < 17f) continue;
                var r = Mathf.Lerp(7.25f, 5.2f, Mathf.Pow(Rand(i, 62), 2.2f));
                var s = Mathf.Lerp(0.05f, 0.20f, Mathf.Pow(Rand(i, 63), 2.5f));
                At(ColosseumBuilder.RingPoint(angle, r, s * 0.12f), Quaternion.Euler(Rand(i, 64) * 30f - 15f, Rand(i, 65) * 360f, Rand(i, 66) * 30f - 15f), s);
                On(i % 3 == 0 ? "Stone" : "DarkStone").AddLathe(Vector3.zero, Quaternion.identity,
                    new[] { new Vector2(0.75f, -0.3f), new Vector2(0.95f, 0.05f), new Vector2(0.70f, 0.50f), new Vector2(0f, 0.62f) }, 5 + i % 2, 6f);
            }
        }

        private static float Rand(int id, int salt)
        {
            unchecked
            {
                var h = (uint)id * 374761393u + (uint)salt * 668265263u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFF) / 65535f;
            }
        }
    }
}
