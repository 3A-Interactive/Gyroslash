using System.Collections.Generic;
using UnityEngine;

namespace Gyroslash.Town
{
    /// <summary>Haritada seçilebilen yerler.</summary>
    public enum TownPlace
    {
        Arena,
        Inn,
        Smith,
        Oracle,
        Training
    }

    /// <summary>Kasaba maketi. Kamera -Z tarafından bakar; seçilen her bina ayrı obje, geri kalanı tek kit.</summary>
    public static class TownMapBuilder
    {
        public sealed class Site
        {
            public TownPlace Place;
            public Transform Root;
            /// <summary>Haritadaki seçim alanı, binanın yerelinde.</summary>
            public Bounds Bounds;
        }

        public static readonly Vector3 InnChimney = new Vector3(-13.9f, 9.6f, 3.6f);
        public static readonly Vector3 SmithChimney = new Vector3(15.3f, 7.6f, 3.2f);
        public static readonly Vector3 ForgeGlow = new Vector3(13.2f, 1.4f, 0.6f);
        public static readonly Vector3 OracleGlow = new Vector3(-7.6f, 1.6f, -10.4f);

        /// <summary>Kasabalıların dolaştığı yol ağı; her satır kapalı bir tur.</summary>
        public static readonly Vector3[][] Walks =
        {
            new[] { new Vector3(-9f, 0f, -2.6f), new Vector3(-3.2f, 0f, -3.6f), new Vector3(0f, 0f, -5.2f), new Vector3(3.2f, 0f, -3.6f), new Vector3(9f, 0f, -2.6f), new Vector3(3.6f, 0f, 1.2f), new Vector3(-3.6f, 0f, 1.2f) },
            new[] { new Vector3(0f, 0f, 9.5f), new Vector3(-2.2f, 0f, 3.5f), new Vector3(-3.4f, 0f, -1f), new Vector3(-2.2f, 0f, -4.4f), new Vector3(2.6f, 0f, -4.4f), new Vector3(3.4f, 0f, -1f), new Vector3(2f, 0f, 3.5f) },
            new[] { new Vector3(0.8f, 0f, -17f), new Vector3(0.8f, 0f, -8f), new Vector3(-4.5f, 0f, -7.4f), new Vector3(-0.8f, 0f, -7f), new Vector3(4.6f, 0f, -7.2f), new Vector3(1.4f, 0f, -9f) },
        };

        public static List<Site> Build(Transform parent, TownPalette palette, List<Mesh> meshes)
        {
            Landscape().Build(parent, "Landscape", palette, meshes);
            Houses().Build(parent, "Houses", palette, meshes);
            Square().Build(parent, "Square", palette, meshes);
            return new List<Site>
            {
                Place(TownPlace.Arena, Arena(), new Vector3(0f, 0f, 21f), new Vector3(17.5f, 8.6f, 14f)),
                Place(TownPlace.Inn, Inn(), new Vector3(-12.5f, 0f, 2.5f), new Vector3(9.4f, 9.2f, 6f)),
                Place(TownPlace.Smith, Smith(), new Vector3(12.8f, 0f, 2.2f), new Vector3(9.2f, 6.4f, 6f)),
                Place(TownPlace.Oracle, Oracle(), new Vector3(-7.6f, 0f, -9.6f), new Vector3(5.4f, 5.4f, 5f)),
                Place(TownPlace.Training, Training(), new Vector3(8.2f, 0f, -9.6f), new Vector3(7.4f, 2.9f, 5f)),
            };

            Site Place(TownPlace place, TownKit kit, Vector3 position, Vector3 size)
            {
                var root = kit.Build(parent, place.ToString(), palette, meshes).transform;
                root.localPosition = position;
                return new Site { Place = place, Root = root, Bounds = new Bounds(new Vector3(0f, size.y * 0.5f, 0f), size) };
            }
        }

        private static float Rand(int id, int salt) => Mathf.Repeat(Mathf.Sin(id * 12.9898f + salt * 78.233f) * 43758.5453f, 1f);

        private static TownKit Landscape()
        {
            var kit = new TownKit();
            kit.At(0f, 0f, 0f);
            kit.Turn("Grass", 0f, -1f, 0f, 40, 95f, -2f, 60f, 0.1f, 30f, 1f, 0f, 1f);
            // Meydan ve yollar çimin bir tık üstünde.
            kit.Turn("Path", 0f, 0f, -1f, 24, 9.2f, 0f, 9f, 0.05f, 0f, 0.05f);
            kit.Turn("TrimStone", 0f, 0f, -1f, 24, 6.3f, 0.04f, 6.2f, 0.09f, 0f, 0.09f);
            kit.Box("Path", 0f, 0.02f, -20f, 3.4f, 0.06f, 24f);
            kit.Box("Path", 0f, 0.02f, 9f, 4f, 0.06f, 12f);
            kit.Box("Path", new Vector3(-10f, 0.02f, -1.6f), new Vector3(9f, 0.06f, 2.6f), Quaternion.Euler(0f, 6f, 0f));
            kit.Box("Path", new Vector3(10f, 0.02f, -1.6f), new Vector3(9f, 0.06f, 2.6f), Quaternion.Euler(0f, -6f, 0f));
            kit.Box("Path", new Vector3(-4.4f, 0.02f, -8.2f), new Vector3(6f, 0.06f, 1.8f), Quaternion.Euler(0f, 24f, 0f));
            kit.Box("Path", new Vector3(4.4f, 0.02f, -8.2f), new Vector3(6f, 0.06f, 1.8f), Quaternion.Euler(0f, -24f, 0f));

            // Uzak tepeler, kasabayı arkadan kucaklar.
            for (var i = 0; i < 15; i++)
            {
                var angle = Mathf.Lerp(-82f, 82f, i / 14f) + (Rand(i, 1) - 0.5f) * 8f;
                var far = 54f + Rand(i, 2) * 16f;
                var height = 9f + Rand(i, 3) * 11f;
                var p = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * far;
                kit.At(p.x, -1f, p.z, Rand(i, 4) * 90f);
                kit.Turn(i % 2 == 0 ? "GrassDark" : "Grass", 0f, 0f, 0f, 9, 17f, 0f, 12f, height * 0.5f, 5f, height * 0.9f, 0f, height);
            }

            // Sur ve kuleler.
            const int towers = 9;
            Vector3 Tower(int i) => Quaternion.Euler(0f, Mathf.Lerp(-100f, 100f, i / (towers - 1f)), 0f) * Vector3.forward * 36f;
            for (var i = 0; i < towers; i++)
            {
                var p = Tower(i);
                kit.At(p.x, 0f, p.z);
                kit.Turn("Stone", 0f, 0f, 0f, 10, 2f, 0f, 1.75f, 5.4f, 2.1f, 5.7f, 2.1f, 6.5f, 1.7f, 6.5f);
                kit.Turn("RoofRed", 0f, 6.3f, 0f, 10, 2.5f, 0f, 0f, 2.7f);
                if (i + 1 == towers) continue;
                var q = Tower(i + 1);
                var mid = (p + q) * 0.5f;
                kit.At(mid.x, 0f, mid.z, Quaternion.LookRotation(q - p).eulerAngles.y);
                var length = Vector3.Distance(p, q);
                kit.Box("Stone", 0f, 2f, 0f, 1.2f, 4f, length);
                for (var m = 0; m < 9; m++) kit.Box("DarkStone", 0f, 4.3f, (m + 0.5f) / 9f * length - length * 0.5f, 1.3f, 0.7f, 0.85f);
            }

            for (var i = 0; i < 90; i++)
            {
                var angle = Rand(i, 10) * 360f;
                var r = 17f + Rand(i, 11) * 34f;
                var p = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * r;
                // Yollar, arena ve kameranın önü açık kalsın.
                if (Mathf.Abs(p.x) < 4f || (p.z > 9f && Mathf.Abs(p.x) < 14f && p.z < 34f) || p.z < -13f) continue;
                if (Mathf.Abs(r - 36f) < 2.5f) continue;
                if (NearHouse(p)) continue;
                kit.At(p.x, 0f, p.z, Rand(i, 12) * 360f);
                if (i % 3 == 0) kit.Cypress(3.6f + Rand(i, 13) * 2.4f);
                else kit.Tree(2.6f + Rand(i, 13) * 1.8f);
            }
            return kit;
        }

        // x, z, en, derinlik, yükseklik, yön
        private static readonly float[][] HouseList =
        {
            new[] { -20.5f, 9f, 5f, 4.4f, 2.6f, 24f }, new[] { -14.5f, 12.5f, 5.4f, 4.6f, 4.4f, 12f }, new[] { -23f, 1f, 4.6f, 4.2f, 2.6f, 42f },
            new[] { -20f, -6.5f, 5f, 4.4f, 2.8f, 38f }, new[] { -15.4f, 20f, 4.8f, 4.4f, 2.6f, 8f }, new[] { -24f, 17f, 5.2f, 4.6f, 4.2f, 26f },
            new[] { 20.8f, 9f, 5f, 4.4f, 4.2f, -24f }, new[] { 14.6f, 12.8f, 5f, 4.6f, 2.8f, -10f }, new[] { 23.4f, 0.5f, 4.6f, 4.2f, 2.6f, -44f },
            new[] { 19.6f, -7f, 5f, 4.4f, 2.6f, -36f }, new[] { 15.8f, 20.4f, 4.8f, 4.4f, 4.2f, -8f }, new[] { 24.6f, 17f, 5.2f, 4.6f, 2.8f, -28f },
            new[] { -7.4f, 10.2f, 4.2f, 3.8f, 2.4f, 6f }, new[] { 7.6f, 10.4f, 4.2f, 3.8f, 2.4f, -6f },
        };

        private static bool NearHouse(Vector3 p)
        {
            foreach (var h in HouseList)
                if (new Vector2(p.x - h[0], p.z - h[1]).magnitude < 4.6f) return true;
            return Mathf.Abs(p.x) < 19f && p.z > -13.5f && p.z < 7f;
        }

        private static TownKit Houses()
        {
            var kit = new TownKit();
            var roofs = new[] { "RoofRed", "RoofBrown", "RoofSlate" };
            for (var i = 0; i < HouseList.Length; i++)
            {
                var h = HouseList[i];
                kit.At(h[0], 0f, h[1], h[5]).House(h[2], h[3], h[4], i % 4 == 1 ? "PlasterWarm" : "Plaster", roofs[i * 2 % 3], i % 3 == 0, i);
            }
            return kit;
        }

        private static TownKit Square()
        {
            var kit = new TownKit();
            kit.At(0f, 0.08f, -1f);
            kit.Turn("Stone", 0f, 0f, 0f, 8, 1.9f, 0f, 1.9f, 0.7f, 1.6f, 0.7f, 1.6f, 0.35f);
            kit.Turn("Water", 0f, 0.5f, 0f, 8, 1.62f, 0f, 0f, 0.01f);
            kit.Turn("TrimStone", 0f, 0f, 0f, 8, 0.5f, 0f, 0.28f, 0.8f, 0.24f, 1.7f, 0.85f, 1.95f, 0.85f, 2.1f, 0.6f, 2.1f);
            kit.Turn("Water", 0f, 2.04f, 0f, 8, 0.62f, 0f, 0f, 0.01f);
            // Şampiyon heykeli: kılıcını göğe kaldırmış.
            kit.At(0f, 2.1f, -1f, 0f, 0.95f);
            kit.Person(new TownPerson { Tunic = "Bronze", Trousers = "Bronze", Skin = "Bronze", Hair = "Bronze", Arms = false });
            kit.Beam("Bronze", new Vector3(0.24f, 1.32f, 0f), new Vector3(0.44f, 1.85f, 0f), 0.13f);
            kit.Box("Bronze", new Vector3(0.44f, 2.4f, 0f), new Vector3(0.09f, 1.1f, 0.05f), Quaternion.identity);
            kit.Box("Bronze", 0.44f, 1.92f, 0f, 0.34f, 0.07f, 0.09f);

            Stall(kit, -4.6f, 2.6f, 18f, "Red");
            Stall(kit, 4.6f, 2.6f, -18f, "Blue");
            for (var i = 0; i < 6; i++)
            {
                var a = (i * 60f + 30f) * Mathf.Deg2Rad;
                kit.At(Mathf.Sin(a) * 6.6f, 0f, Mathf.Cos(a) * 6.6f - 1f);
                kit.Turn("Iron", 0f, 0f, 0f, 6, 0.14f, 0f, 0.06f, 0.2f, 0.05f, 2.3f);
                kit.Turn("Window", 0f, 2.3f, 0f, 6, 0.12f, 0f, 0.2f, 0.34f);
                kit.Turn("Iron", 0f, 2.62f, 0f, 6, 0.28f, 0f, 0f, 0.24f);
            }
            return kit;
        }

        private static void Stall(TownKit kit, float x, float z, float yaw, string cloth)
        {
            kit.At(x, 0f, z, yaw);
            kit.Box("Wood", 0f, 0.5f, -0.3f, 2.4f, 0.9f, 0.9f);
            for (var sx = -1; sx <= 1; sx += 2)
            for (var sz = -1; sz <= 1; sz += 2)
                kit.Box("DarkWood", sx * 1.2f, sz < 0 ? 1.1f : 1.3f, sz * 0.85f, 0.11f, sz < 0 ? 2.2f : 2.6f, 0.11f);
            for (var i = 0; i < 6; i++)
                kit.Box(i % 2 == 0 ? cloth : "Linen", new Vector3(-1.25f + i * 0.5f, 2.42f, 0f), new Vector3(0.5f, 0.07f, 2.3f), Quaternion.Euler(-13f, 0f, 0f));
            for (var i = 0; i < 9; i++)
                kit.Turn(i % 3 == 0 ? "Red" : i % 3 == 1 ? "Gold" : "Leaf", -0.95f + i % 5 * 0.46f, 0.95f, -0.5f + i / 5 * 0.36f, 6, 0f, 0f, 0.15f, 0.1f, 0.12f, 0.24f, 0f, 0.28f);
            kit.Barrel(1.75f, 0f, -0.2f, 0.9f);
        }

        private static TownKit Arena()
        {
            var kit = new TownKit { StoneTile = 4f };
            kit.At(0f, 0f, 0f);
            const float r = 8.2f;
            kit.Turn("Marble", 0f, 0f, 0f, 32, r + 0.7f, 0f, r + 0.7f, 0.4f, r, 0.4f, r, 2.7f, r + 0.25f, 2.75f, r + 0.25f, 3.0f, r - 0.1f, 3.0f, r - 0.1f, 5.2f, r + 0.15f, 5.25f, r + 0.15f, 5.5f, r - 0.2f, 5.5f, r - 0.2f, 7.0f, r + 0.1f, 7.1f, r + 0.1f, 7.5f, r - 0.9f, 7.5f, 4.6f, 1.6f, 4.6f, 0.3f, 0f, 0.3f);
            for (var tier = 0; tier < 3; tier++)
            for (var i = 0; i < 28; i++)
            {
                var angle = (i + 0.5f) * 360f / 28f;
                var rot = Quaternion.Euler(0f, angle, 0f);
                var h = tier == 2 ? 0.75f : 1.45f;
                var y = tier == 0 ? 1.25f : tier == 1 ? 4.0f : 6.2f;
                var radius = tier == 0 ? r : tier == 1 ? r - 0.1f : r - 0.2f;
                if (tier == 0 && Mathf.Abs(Mathf.DeltaAngle(angle, 180f)) < 14f) continue;
                kit.Box("Arch", rot * new Vector3(0f, 0f, radius - 0.02f) + Vector3.up * y, new Vector3(0.95f, h, 0.12f), rot);
                if (tier == 2) continue;
                kit.Turn("Arch", rot * new Vector3(0f, 0f, radius - 0.08f) + Vector3.up * (y + h * 0.5f), rot * Quaternion.Euler(90f, 0f, 0f), 10, 0.475f, 0f, 0.475f, 0.12f, 0f, 0.12f);
                var side = Quaternion.Euler(0f, i * 360f / 28f, 0f);
                kit.Box("TrimStone", side * new Vector3(0f, 0f, radius + 0.06f) + Vector3.up * (y + 0.1f), new Vector3(0.26f, 2.2f, 0.2f), side);
            }
            // Büyük kapı, kasabaya bakar.
            kit.Box("TrimStone", 0f, 2.1f, -r - 0.25f, 4.6f, 4.2f, 1.2f);
            kit.FrontGableAt("RoofRed", "TrimStone", 5f, 1.4f, 4.2f, 1.2f, new Vector3(0f, 0f, -r - 0.25f));
            kit.Box("Arch", 0f, 1.35f, -r - 0.88f, 2.1f, 2.5f, 0.06f);
            kit.Turn("Arch", new Vector3(0f, 2.6f, -r - 0.86f), Quaternion.Euler(-90f, 0f, 0f), 12, 1.05f, 0f, 1.05f, 0.05f, 0f, 0.05f);
            for (var i = -3; i <= 3; i++) kit.Box("Iron", i * 0.3f, 1.9f, -r - 0.95f, 0.07f, 2.6f, 0.06f);
            for (var s = -1; s <= 1; s += 2)
            {
                kit.Box("Red", s * 1.72f, 2.4f, -r - 0.9f, 0.7f, 2.4f, 0.05f);
                kit.Box("Gold", s * 1.72f, 2.5f, -r - 0.94f, 0.3f, 0.3f, 0.04f);
                kit.Turn("Iron", s * 2.7f, 0f, -r - 1.5f, 6, 0.3f, 0f, 0.09f, 0.2f, 0.09f, 1.1f, 0.36f, 1.35f, 0.36f, 1.45f);
                kit.Turn("Fire", s * 2.7f, 1.4f, -r - 1.5f, 6, 0.3f, 0f, 0.24f, 0.3f, 0f, 0.8f);
            }
            for (var i = 0; i < 12; i++)
            {
                var p = Quaternion.Euler(0f, i * 30f + 15f, 0f) * new Vector3(0f, 0f, r - 0.4f);
                kit.Turn("DarkWood", p.x, 7.4f, p.z, 5, 0.06f, 0f, 0.05f, 2f);
                kit.Box(i % 2 == 0 ? "Red" : "Gold", p.x + 0.55f, 9f, p.z, 1.1f, 0.6f, 0.04f);
            }
            return kit;
        }

        private static TownKit Inn()
        {
            var kit = new TownKit();
            kit.At(0f, 0f, 0f);
            kit.Box("Stone", 0f, 1.35f, 0f, 8.2f, 2.7f, 5.4f);
            kit.At(0f, 0f, -0.15f);
            kit.TimberWall("PlasterWarm", 8.6f, 5.9f, 2.7f, 2.5f, 6);
            kit.GableRoof("RoofRed", 8.6f, 5.9f, 5.2f, 2.9f, 0.6f);
            kit.SideGables("PlasterWarm", 8.6f, 5.9f, 5.2f, 2.9f);
            kit.At(0f, 0f, 0f);
            for (var i = -1; i <= 1; i++) kit.Window(i * 2.6f, 4f, -3.14f, 0.9f, 1.05f);
            kit.Window(-2.7f, 1.55f, -2.74f, 1.3f, 1.1f, false);
            kit.Window(2.9f, 1.55f, -2.74f, 1.1f, 1.1f, false);
            kit.Door(0.3f, 0f, -2.78f, 1.4f, 2.15f);
            // Çatı pencereleri.
            for (var s = -1; s <= 1; s += 2)
            {
                kit.Box("PlasterWarm", s * 2.1f, 6.35f, -2.1f, 1.3f, 1.3f, 1.4f);
                kit.Window(s * 2.1f, 6.35f, -2.83f, 0.6f, 0.7f, false);
                kit.At(s * 2.1f, 0f, -2.0f);
                kit.FrontGable("RoofRed", "PlasterWarm", 1.3f, 1.6f, 7f, 0.75f, 0.2f);
                kit.At(0f, 0f, 0f);
            }
            kit.Chimney(-1.4f, 5.6f, 1.1f, 3.6f, 1f);
            // Tabela: kocaman bir bira kupası.
            kit.Box("DarkWood", 4.4f, 3.1f, -3.4f, 0.14f, 0.14f, 1.9f);
            kit.Box("Iron", 4.4f, 2.85f, -3.9f, 0.05f, 0.4f, 0.05f);
            kit.Box("DarkWood", 4.4f, 2.05f, -4f, 1.7f, 1.5f, 0.12f);
            kit.Box("Wood", 4.4f, 2.05f, -4.05f, 1.5f, 1.3f, 0.08f);
            kit.Box("Gold", 4.3f, 1.9f, -4.12f, 0.6f, 0.7f, 0.1f);
            kit.Box("Linen", 4.3f, 2.33f, -4.13f, 0.7f, 0.2f, 0.12f);
            kit.Box("Gold", 4.72f, 1.92f, -4.12f, 0.12f, 0.42f, 0.08f);
            kit.Barrel(-3.9f, 0f, -3.3f);
            kit.Barrel(-3.2f, 0f, -3.5f);
            kit.Cask(-3.5f, 1.2f, -3.4f, 0.35f);
            kit.Table(1.9f, -4.5f, 1.7f, 0.9f);
            kit.Stool(1.3f, -5.3f);
            kit.Stool(2.5f, -5.3f);
            kit.Mug(1.6f, 0.82f, -4.5f, 1.4f);
            kit.Mug(2.3f, 0.82f, -4.4f, 1.4f);
            return kit;
        }

        private static TownKit Smith()
        {
            var kit = new TownKit();
            kit.At(-1.6f, 0f, 0.4f);
            kit.Box("Stone", 0f, 1.6f, 0f, 4.8f, 3.2f, 4.8f);
            kit.FrontGable("RoofSlate", "Plaster", 4.8f, 4.8f, 3.2f, 2.2f, 0.5f);
            kit.Door(-0.9f, 0f, -2.46f, 1.1f, 2f);
            kit.Window(1.1f, 1.7f, -2.44f, 0.9f, 0.9f);
            kit.Window(0f, 4f, -2.44f, 0.7f, 0.7f, false);
            // Önü açık ocak sundurması.
            kit.At(2.7f, 0f, 0.4f);
            kit.Box("DarkStone", 0f, 1.5f, 1.9f, 4f, 3f, 0.7f);
            for (var s = -1; s <= 1; s += 2) kit.Box("DarkWood", s * 1.85f, 1.35f, -2.1f, 0.24f, 2.7f, 0.24f);
            kit.Box("DarkWood", 0f, 2.7f, -2.1f, 4.2f, 0.22f, 0.26f);
            for (var i = 0; i < 5; i++)
                kit.Box(i % 2 == 0 ? "RoofSlate" : "RoofSlateDark", new Vector3(0f, 2.95f + i * 0.2f, -2.1f + i * 0.98f), new Vector3(4.5f, 0.13f, 1.15f), Quaternion.Euler(-8f, 0f, 0f));
            kit.Chimney(0.2f, 0f, 1.5f, 7f, 1.4f);
            kit.Box("DarkStone", 0.2f, 0.55f, 0.5f, 2f, 1.1f, 1.5f);
            kit.Turn("Fire", 0.2f, 1.05f, 0.4f, 7, 0.7f, 0f, 0.5f, 0.22f, 0f, 0.5f);
            kit.Turn("DarkWood", -0.9f, 0f, -1.3f, 8, 0.4f, 0f, 0.36f, 0.65f, 0f, 0.65f);
            Anvil(kit, -0.9f, 0.65f, -1.3f, 1.3f);
            // Tabela: çapraz kılıç ve örs yerine kocaman bir kılıç.
            kit.Box("DarkWood", -4.5f, 3f, -2.9f, 0.14f, 0.14f, 1.9f);
            kit.Box("DarkWood", -4.5f, 2f, -3.6f, 1.6f, 1.5f, 0.12f);
            kit.Box("Wood", -4.5f, 2f, -3.65f, 1.4f, 1.3f, 0.08f);
            for (var s = -1; s <= 1; s += 2)
            {
                kit.Box("Iron", new Vector3(-4.5f, 2.05f, -3.72f - s * 0.02f), new Vector3(0.13f, 1.15f, 0.04f), Quaternion.Euler(0f, 0f, s * 42f));
                kit.Box("Gold", new Vector3(-4.5f + s * 0.26f, 1.76f, -3.74f - s * 0.02f), new Vector3(0.36f, 0.08f, 0.06f), Quaternion.Euler(0f, 0f, s * 42f));
            }
            kit.Barrel(1.7f, 0f, -2.9f, 0.9f);
            for (var i = 0; i < 3; i++) kit.Beam("Iron", new Vector3(1.6f + i * 0.09f, 0.3f, -2.9f), new Vector3(1.5f + i * 0.2f, 1.7f, -2.8f), 0.05f);
            return kit;
        }

        public static void Anvil(TownKit kit, float x, float y, float z, float s)
        {
            kit.Box("Iron", x, y + 0.05f * s, z, 0.42f * s, 0.1f * s, 0.26f * s);
            kit.Box("Iron", x, y + 0.16f * s, z, 0.2f * s, 0.16f * s, 0.16f * s);
            kit.Box("Iron", x, y + 0.31f * s, z, 0.56f * s, 0.15f * s, 0.24f * s);
            kit.Turn("Iron", new Vector3(x + 0.27f * s, y + 0.32f * s, z), Quaternion.Euler(0f, 0f, -90f), 6, 0.1f * s, 0f, 0.07f * s, 0.18f * s, 0f, 0.32f * s);
        }

        private static TownKit Oracle()
        {
            var kit = new TownKit();
            kit.At(0f, 0f, 0f);
            for (var i = 0; i < 12; i++)
            {
                var a = Quaternion.Euler(0f, i * 30f + 15f, 0f);
                if (i == 5 || i == 6) continue; // kapı aralığı -Z'de
                kit.Box(i % 2 == 0 ? "Purple" : "Gold", a * new Vector3(0f, 1.1f, 2.05f), new Vector3(1.12f, 2.2f, 0.08f), a);
            }
            kit.Turn("Purple", 0f, 2.2f, 0f, 12, 2.55f, -0.1f, 2.5f, 0.12f, 1.3f, 1.1f, 0.35f, 2.4f, 0.12f, 2.9f);
            kit.Turn("Gold", 0f, 2.2f, 0f, 12, 2.5f, -0.28f, 2.6f, -0.25f, 2.6f, -0.05f, 2.5f, 0f);
            kit.Turn("Gold", 0f, 5f, 0f, 8, 0.05f, 0f, 0.05f, 0.35f, 0.2f, 0.5f, 0.05f, 0.72f, 0f, 0.95f);
            kit.Box("Arch", 0f, 1f, 1.6f, 2.2f, 2f, 0.05f);
            kit.Turn("Purple", 0f, 0f, -0.6f, 10, 0.7f, 0f, 0.55f, 0.75f, 0f, 0.77f);
            kit.Turn("Gold", 0f, 0.76f, -0.6f, 8, 0.22f, 0f, 0.16f, 0.1f, 0f, 0.1f);
            kit.Turn("Crystal", 0f, 0.82f, -0.6f, 10, 0f, 0f, 0.26f, 0.12f, 0.33f, 0.32f, 0.24f, 0.54f, 0f, 0.63f);
            for (var s = -1; s <= 1; s += 2)
            {
                kit.Turn("Iron", s * 1.9f, 0f, -2.2f, 6, 0.18f, 0f, 0.05f, 0.15f, 0.05f, 1.5f);
                kit.Turn("Candle", s * 1.9f, 1.5f, -2.2f, 6, 0.09f, 0f, 0.14f, 0.12f, 0f, 0.4f);
            }
            kit.Box("Red", 0f, 0.08f, -2.4f, 1.5f, 0.05f, 2f);
            return kit;
        }

        private static TownKit Training()
        {
            var kit = new TownKit();
            kit.At(0f, 0f, 0f);
            kit.Turn("Sand", 0f, 0f, 0f, 12, 3.5f, 0f, 3.4f, 0.08f, 0f, 0.08f);
            for (var i = 0; i < 12; i++)
            {
                if (i == 5 || i == 6) continue;
                var a = Quaternion.Euler(0f, i * 30f + 15f, 0f);
                var side = Quaternion.Euler(0f, i * 30f, 0f) * new Vector3(0f, 0f, 3.6f);
                kit.Box("DarkWood", side.x, 0.55f, side.z, 0.17f, 1.1f, 0.17f);
                for (var k = 0; k < 2; k++) kit.Box("Wood", a * new Vector3(0f, 0.45f + k * 0.42f, 3.5f), new Vector3(1.85f, 0.13f, 0.09f), a);
            }
            for (var i = 0; i < 3; i++)
            {
                var x = (i - 1) * 2f;
                var z = i == 1 ? 1.4f : 0.3f;
                kit.Box("DarkWood", x, 0.9f, z, 0.16f, 1.8f, 0.16f);
                kit.Turn("Straw", x, 0.8f, z, 8, 0.2f, 0f, 0.32f, 0.2f, 0.34f, 0.7f, 0.18f, 0.9f, 0f, 0.92f);
                kit.Turn("Straw", x, 1.75f, z, 8, 0f, 0f, 0.2f, 0.08f, 0.22f, 0.3f, 0f, 0.42f);
                kit.Box("DarkWood", x, 1.5f, z, 1.35f, 0.11f, 0.11f);
                kit.Turn("Red", new Vector3(x, 1.25f, z - 0.35f), Quaternion.Euler(-90f, 0f, 0f), 10, 0.2f, 0f, 0.16f, 0.03f, 0f, 0.03f);
            }
            kit.Box("DarkWood", 2.6f, 0.7f, -1.6f, 0.1f, 1.4f, 0.1f);
            kit.Box("DarkWood", 1.4f, 0.7f, -1.6f, 0.1f, 1.4f, 0.1f);
            kit.Box("Wood", 2f, 1.1f, -1.6f, 1.4f, 0.1f, 0.1f);
            for (var i = 0; i < 3; i++) kit.Box("Iron", new Vector3(1.65f + i * 0.35f, 0.75f, -1.72f), new Vector3(0.07f, 1.3f, 0.04f), Quaternion.Euler(9f, 0f, 0f));
            return kit;
        }
    }
}
