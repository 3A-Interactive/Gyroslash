using UnityEngine;

namespace Gyroslash.Round
{
    /// <summary>
    /// Tribündeki halk: tunikli, low-poly, oturan ve ayakta tezahürat yapan insanlar.
    /// Renkler tek bir 4x4 paletten gelir, yani her grup tek mesh ve tek materyaldir.
    /// </summary>
    public static class ArenaCrowd
    {
        private const int Tiers = 7;
        private const int FirstSkin = 10;
        private const int SkinCount = 4;
        private const int DarkHair = 14;

        /// <summary>Tribün bu kadar dilime bölünür; dalga dilim dilim yürür.</summary>
        public const int Sectors = 16;
        /// <summary>Her dilimde iki grup: yan yana oturanlar aynı anda zıplamasın.</summary>
        public const int GroupCount = Sectors * 2;

        /// <summary>Grubun tribündeki açısı: 0 = kapı (oyuncunun karşısı), saat yönünde artar.</summary>
        public static float GroupAngle(int groupIndex) => groupIndex / 2 * (360f / Sectors);

        private static bool InGroup(int id, float angle, int groupIndex)
        {
            var sector = Mathf.RoundToInt(Mathf.Repeat(angle, 360f) / (360f / Sectors)) % Sectors;
            return sector * 2 + id % 2 == groupIndex;
        }

        public static Mesh BuildGroup(int groupIndex)
        {
            var mb = new ColosseumBuilder.MeshBuilder();
            var id = 0;
            for (var tier = 0; tier < Tiers; tier++)
            {
                var r = 7.6f + tier * 1.12f + 0.50f;
                var y = 2.05f + (tier + 1) * 0.72f;
                var count = 50 + tier * 6;
                for (var j = 0; j < count; j++)
                {
                    id++;
                    var angle = (j + (tier % 2) * 0.5f + (Rand(id, 1) - 0.5f) * 0.35f) * (360f / count);
                    if (tier < 3 && Mathf.Abs(Mathf.DeltaAngle(angle, 0f)) < 25f) continue;       // kapı
                    if (tier < 5 && Mathf.Abs(Mathf.DeltaAngle(angle, 0f)) < 22f) continue;       // loca
                    if (OnStairs(angle, r)) continue;
                    if (InMenuCameraPath(angle, r)) continue;
                    if (Rand(id, 2) < 0.16f) continue;                                             // boş yerler
                    if (!InGroup(id, angle, groupIndex)) continue;

                    // Oturan sıranın kenarına oturur ki bacakları aşağı sarksın. Menü kamerasının önündekiler hep oturur.
                    var seated = Rand(id, 4) < 0.62f || (tier < 3 && angle > 170f && angle < 260f);
                    var pos = ColosseumBuilder.RingPoint(angle, seated ? r - 0.22f : r, y);
                    var rot = Quaternion.Euler(0f, angle + 180f + (Rand(id, 3) - 0.5f) * 30f, 0f);
                    AddSpectator(mb, pos, rot, id, seated);
                }
            }

            for (var k = -3; k <= 3; k++)
            {
                if (k == 0) continue;
                id++;
                if (!InGroup(id, Mathf.Atan2(k * 0.82f, 8.35f) * Mathf.Rad2Deg, groupIndex)) continue;
                AddSpectator(mb, new Vector3(k * 0.82f, 4.98f, 8.35f), Quaternion.Euler(0f, 180f - k * 5f, 0f), id, seated: false);
            }

            mb.Xform = Matrix4x4.identity;
            return mb.ToMesh($"CrowdGroup_{groupIndex}");
        }

        private static bool OnStairs(float angle, float radius)
        {
            // ColosseumBuilder.BuildTrimAndStairs: her 6. dilimin ortasında 0.92 m'lik merdiven.
            const float slice = 360f / 48f;
            var nearest = Mathf.Round((angle / slice - 0.5f) / 6f) * 6f + 0.5f;
            var sideways = Mathf.Abs(Mathf.DeltaAngle(angle, nearest * slice)) * Mathf.Deg2Rad * radius;
            return sideways < 0.75f;
        }

        /// <summary>Menü kamerası (ArenaCameraDirector.ComputeOrbitPose) üst sıraların içinden geçiyor, orada kimse durmasın.</summary>
        private static bool InMenuCameraPath(float angle, float radius)
        {
            return radius > 9.6f && radius < 14.6f && angle > 184f && angle < 246f;
        }

        private static void AddSpectator(ColosseumBuilder.MeshBuilder mb, Vector3 pos, Quaternion rot, int seed, bool seated)
        {
            var scale = 0.92f + 0.16f * Rand(seed, 5);
            mb.Xform = Matrix4x4.TRS(pos, rot, Vector3.one * scale);

            var tunic = Swatch(seed % 11 == 0 ? 7 : Mathf.FloorToInt(Rand(seed, 6) * 9.99f));
            var sash = Swatch(Mathf.FloorToInt(Rand(seed, 7) * 9.99f));
            var skin = Swatch(FirstSkin + Mathf.FloorToInt(Rand(seed, 8) * (SkinCount - 0.01f)));
            var hair = Swatch(Rand(seed, 9) < 0.55f ? DarkHair : Rand(seed, 9) < 0.85f ? DarkHair + 1 : 1);
            var id = Quaternion.identity;

            // Gövde: hip = kalça yüksekliği, geri kalan her şey ona göre.
            var hip = seated ? 0.10f : 0.82f;
            if (seated)
            {
                mb.AddBox(new Vector3(0f, 0.12f, 0.20f), new Vector3(0.40f, 0.20f, 0.48f), id, tunic);            // kucak
                for (var s = -1; s <= 1; s += 2) // dizden aşağısı: kısa etek, baldır, sandalet
                {
                    var knee = Quaternion.Euler(-6f - 8f * Rand(seed, 20 + s), 0f, 4f * s);
                    var top = new Vector3(0.105f * s, 0.16f, 0.40f);
                    mb.AddBox(top + knee * new Vector3(0f, -0.13f, 0f), new Vector3(0.17f, 0.30f, 0.13f), knee, tunic);
                    mb.AddBox(top + knee * new Vector3(0f, -0.42f, 0f), new Vector3(0.085f, 0.32f, 0.09f), knee, skin);
                    mb.AddBox(top + knee * new Vector3(0f, -0.59f, 0.04f), new Vector3(0.09f, 0.05f, 0.19f), knee, Swatch(9));
                }
            }
            else
            {
                mb.AddLathe(Vector3.zero, id, new[] { new Vector2(0.25f, 0.24f), new Vector2(0.19f, hip) }, 7, 1f, tunic);
                mb.AddBox(new Vector3(-0.09f, 0.13f, 0f), new Vector3(0.10f, 0.26f, 0.12f), id, skin);
                mb.AddBox(new Vector3(0.09f, 0.13f, 0f), new Vector3(0.10f, 0.26f, 0.12f), id, skin);
            }

            var lean = Quaternion.Euler((Rand(seed, 10) - 0.2f) * 14f, 0f, (Rand(seed, 11) - 0.5f) * 10f);
            var torso = new Vector3(0f, hip, 0f);
            mb.AddLathe(torso, lean, new[]
            {
                new Vector2(0.18f, 0f), new Vector2(0.175f, 0.12f), new Vector2(0.225f, 0.40f), new Vector2(0.17f, 0.50f), new Vector2(0.06f, 0.54f)
            }, 7, 1f, tunic);
            mb.AddLathe(torso, lean, new[] { new Vector2(0.19f, 0.03f), new Vector2(0.19f, 0.10f) }, 7, 1f, sash);
            if (Rand(seed, 12) < 0.6f) // omuzdan çapraz inen toga kuşağı
                mb.AddBox(torso + lean * new Vector3(0.01f, 0.29f, 0.02f), new Vector3(0.13f, 0.58f, 0.42f), lean * Quaternion.Euler(0f, 0f, 36f), sash);

            // Kafa.
            var headPos = torso + lean * new Vector3(0f, 0.51f, 0f);
            var headRot = lean * Quaternion.Euler((Rand(seed, 13) - 0.3f) * 14f, (Rand(seed, 14) - 0.5f) * 40f, 0f);
            mb.AddLathe(headPos, headRot, new[]
            {
                new Vector2(0.055f, 0f), new Vector2(0.055f, 0.07f), new Vector2(0.095f, 0.10f), new Vector2(0.115f, 0.20f), new Vector2(0.105f, 0.28f), new Vector2(0.05f, 0.33f)
            }, 7, 1f, skin);
            mb.AddBox(headPos + headRot * new Vector3(0f, 0.185f, 0.118f), new Vector3(0.030f, 0.055f, 0.035f), headRot, skin);
            mb.AddBox(headPos + headRot * new Vector3(-0.042f, 0.215f, 0.103f), new Vector3(0.026f, 0.020f, 0.02f), headRot, Swatch(DarkHair));
            mb.AddBox(headPos + headRot * new Vector3(0.042f, 0.215f, 0.103f), new Vector3(0.026f, 0.020f, 0.02f), headRot, Swatch(DarkHair));

            var style = Rand(seed, 15);
            if (style < 0.88f) // kısa saç: kafanın üstünü ve arkasını kaplar
                mb.AddLathe(headPos + headRot * new Vector3(0f, 0f, -0.018f), headRot * Quaternion.Euler(-12f, 0f, 0f), new[]
                {
                    new Vector2(0.122f, 0.225f), new Vector2(0.128f, 0.28f), new Vector2(0.085f, 0.345f), new Vector2(0f, 0.365f)
                }, 7, 1f, hair);
            if (style < 0.30f) // uzun saç
                mb.AddBox(headPos + headRot * new Vector3(0f, 0.13f, -0.09f), new Vector3(0.20f, 0.28f, 0.09f), headRot, hair);
            else if (style < 0.62f) // sakal
                mb.AddBox(headPos + headRot * new Vector3(0f, 0.105f, 0.045f), new Vector3(0.175f, 0.085f, 0.125f), headRot, hair);

            // Kollar: dirsek ve el noktaları poza göre.
            var cheer = Rand(seed, 16);
            for (var side = -1; side <= 1; side += 2)
            {
                var shoulder = torso + lean * new Vector3(0.21f * side, 0.42f, 0f);
                Vector3 elbow, hand;
                var up = cheer < 0.26f || (cheer < 0.52f && side == (seed % 2 == 0 ? 1 : -1));
                if (up)
                {
                    elbow = shoulder + new Vector3(0.12f * side, 0.20f, 0.08f);
                    hand = elbow + new Vector3((Rand(seed, 17 + side) - 0.35f) * 0.16f * side, 0.27f, 0.05f);
                }
                else if (cheer > 0.80f) // alkış
                {
                    elbow = shoulder + new Vector3(0.07f * side, -0.21f, 0.14f);
                    hand = new Vector3(torso.x + 0.03f * side, elbow.y + 0.14f, elbow.z + 0.19f);
                }
                else
                {
                    elbow = shoulder + new Vector3(0.07f * side, -0.26f, 0.02f);
                    hand = seated ? new Vector3(0.12f * side, hip + 0.13f, 0.30f) : elbow + new Vector3(-0.02f * side, -0.24f, 0.08f);
                }
                Limb(mb, shoulder, elbow, 0.105f, tunic);
                Limb(mb, elbow, hand, 0.068f, skin);
                mb.AddBox(hand, Vector3.one * 0.085f, id, skin);
            }
        }

        private static void Limb(ColosseumBuilder.MeshBuilder mb, Vector3 from, Vector3 to, float width, Rect uv)
        {
            var d = to - from;
            mb.AddBox((from + to) * 0.5f, new Vector3(width, d.magnitude + width * 0.4f, width), Quaternion.FromToRotation(Vector3.up, d), uv);
        }

        private static Rect Swatch(int index)
        {
            return new Rect((index % 4) * 0.25f + 0.1f, (index / 4) * 0.25f + 0.1f, 0.05f, 0.05f);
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
