using System.Collections.Generic;
using UnityEngine;

namespace Gyroslash.Town
{
    /// <summary>
    /// Han, demirci ve kâhinin içi. Her oda kendi yerelinde: arka duvar +Z'de, kamera -Z'den bakar.
    /// Sağ taraf arayüz panelinin altında kalır, önemli şeyler solda ve ortada durur.
    /// </summary>
    public static class TownInteriorBuilder
    {
        public sealed class Room
        {
            public Transform Root;
            /// <summary>Konuşurken kıpırdayan ev sahibi.</summary>
            public Transform Host;
            /// <summary>Yalnızca demircide: çekiç tutan kol, omuzdan döner.</summary>
            public Transform HammerArm;
            public readonly List<Transform> Guests = new List<Transform>();
        }

        public static Room Inn(Transform parent, TownPalette palette, List<Mesh> meshes)
        {
            var kit = new TownKit { WoodTile = 1.1f, StoneTile = 2.2f };
            Shell(kit, "Plaster", 13f, 9f, 4.2f);
            kit.At(0f, 0f, 0f);
            for (var i = -2; i <= 2; i++)
            {
                kit.Box("DarkWood", i * 3f, 2.1f, 4.4f, 0.24f, 4.2f, 0.2f);
                kit.Box("DarkWood", i * 3f, 4.05f, 0f, 0.26f, 0.3f, 9f);
            }
            kit.Box("DarkWood", 0f, 1.1f, 4.42f, 13f, 0.2f, 0.18f);

            // Şömine
            kit.Box("Stone", -4.7f, 1.05f, 3.9f, 2.9f, 2.1f, 1f);
            kit.Box("Stone", -4.7f, 3.1f, 4.05f, 1.9f, 2.2f, 0.8f);
            kit.Box("DarkWood", -4.7f, 2.12f, 3.75f, 3.2f, 0.18f, 1.2f);
            kit.Box("Arch", -4.7f, 0.85f, 3.39f, 1.7f, 1.4f, 0.06f);
            kit.Turn("Fire", -4.7f, 0.25f, 3.2f, 7, 0.45f, 0f, 0.32f, 0.3f, 0.12f, 0.62f, 0f, 0.8f);
            kit.Turn("Fire", -4.95f, 0.25f, 3.12f, 6, 0.22f, 0f, 0.14f, 0.26f, 0f, 0.48f);
            for (var i = 0; i < 3; i++)
                kit.Box("DarkWood", new Vector3(-4.7f, 0.18f + i * 0.07f, 3.15f), new Vector3(1.1f, 0.14f, 0.14f), Quaternion.Euler(0f, i * 50f - 50f, 0f));
            kit.Turn("Gold", new Vector3(-4.7f, 2.95f, 3.62f), Quaternion.Euler(-90f, 0f, 0f), 14, 0.5f, 0f, 0.42f, 0.05f, 0f, 0.09f);
            for (var s = -1; s <= 1; s += 2)
                kit.Box("Iron", new Vector3(-4.7f, 2.95f, 3.6f + s * 0.02f), new Vector3(0.09f, 1.7f, 0.03f), Quaternion.Euler(0f, 0f, s * 45f));

            // Tezgâh ve arkasındaki fıçılar
            kit.Box("Wood", 0.1f, 0.55f, 2.1f, 4.6f, 1.1f, 0.7f);
            kit.Box("DarkWood", 0.1f, 1.14f, 2.05f, 4.9f, 0.1f, 0.95f);
            for (var i = 0; i < 6; i++) kit.Box("DarkWood", -2.1f + i * 0.88f, 0.55f, 1.73f, 0.1f, 1.1f, 0.06f);
            for (var i = 0; i < 4; i++) kit.Cask(-1.75f + i * 1.2f, 0.62f, 4f, 0.52f);
            kit.Box("DarkWood", 0.05f, 1.75f, 4.15f, 5f, 0.09f, 0.5f);
            kit.Box("DarkWood", 0.05f, 2.55f, 4.15f, 5f, 0.09f, 0.5f);
            for (var i = 0; i < 12; i++)
            {
                var x = -2.2f + i * 0.41f;
                if (i % 3 == 0) kit.Mug(x, 1.8f, 4.1f, 1.3f);
                else kit.Turn(i % 3 == 1 ? "Glass" : "Red", x, 1.8f, 4.1f, 7, 0.09f, 0f, 0.09f, 0.26f, 0.035f, 0.36f, 0.035f, 0.5f);
                if (i % 2 == 0) kit.Turn("Bronze", x + 0.1f, 2.6f, 4.1f, 8, 0.05f, 0f, 0.15f, 0.12f, 0.13f, 0.3f, 0.07f, 0.36f);
            }
            kit.Mug(-0.95f, 1.19f, 1.95f, 1.15f);
            kit.Mug(1.5f, 1.19f, 2.05f, 1.15f);
            kit.Candle(-1.7f, 1.19f, 2.1f);
            kit.Candle(2.1f, 1.19f, 2.05f);

            // Merdiven: yukarıda odalar
            for (var i = 0; i < 9; i++)
                kit.Box("Wood", 5.2f, 0.18f + i * 0.36f, 0.4f + i * 0.42f, 1.7f, 0.14f, 0.5f);
            kit.Beam("DarkWood", new Vector3(4.3f, 0.95f, 0.2f), new Vector3(4.3f, 4.2f, 4f), 0.13f);
            for (var i = 0; i < 5; i++) kit.Box("DarkWood", 4.3f, 0.62f + i * 0.72f, 0.4f + i * 0.84f, 0.08f, 0.95f, 0.08f);

            // Masalar
            kit.At(-3.5f, 0f, -0.1f, 14f);
            TableSet(kit);
            kit.At(1.9f, 0f, -1.3f, -10f);
            TableSet(kit);
            Chandelier(kit, -1.6f, 3.1f, 0.4f);

            var room = Finish(kit, parent, "InnRoom", palette, meshes);
            room.Host = Person(room.Root, "Innkeeper", palette, meshes, new Vector3(-0.45f, 0.26f, 2.75f), 0f, 1.06f,
                new TownPerson { Tunic = "Red", Apron = "Linen", Hair = "HairRed", LongHair = true, Wide = true });
            // Sağ yarıyı panel örtüyor; tıklanabilsinler diye müşteriler tezgâhın solunda ve ortasında.
            room.Guests.Add(Person(room.Root, "Guest_0", palette, meshes, new Vector3(-1.75f, 0f, 1.35f), -50f, 1f,
                new TownPerson { Tunic = "Blue", Beard = true, Hair = "HairGrey" }));
            room.Guests.Add(Person(room.Root, "Guest_1", palette, meshes, new Vector3(-2.35f, -0.3f, 0.25f), 80f, 1f,
                new TownPerson { Tunic = "GrassDark", Skin = "SkinDark" }));
            room.Guests.Add(Person(room.Root, "Guest_2", palette, meshes, new Vector3(0.8f, 0f, 1.35f), 55f, 1.02f,
                new TownPerson { Tunic = "Purple", Hood = true }));
            return room;
        }

        public static Room Smith(Transform parent, TownPalette palette, List<Mesh> meshes)
        {
            var kit = new TownKit { WoodTile = 1.1f, StoneTile = 2.2f };
            Shell(kit, "Stone", 13f, 9f, 4.2f);
            kit.At(0f, 0f, 0f);
            for (var i = -2; i <= 2; i++) kit.Box("DarkWood", i * 3f, 4.05f, 0f, 0.26f, 0.3f, 9f);

            // Ocak
            kit.Box("DarkStone", -4.2f, 0.55f, 3.1f, 3f, 1.1f, 2f);
            kit.Box("DarkStone", -5.5f, 1.7f, 3.4f, 0.4f, 1.3f, 1.4f);
            kit.Box("DarkStone", -2.9f, 1.7f, 3.4f, 0.4f, 1.3f, 1.4f);
            kit.Turn("DarkStone", new Vector3(-4.2f, 2.3f, 3.5f), Quaternion.Euler(0f, 45f, 0f), 4, 2.05f, 0f, 2.05f, 0.25f, 0.9f, 1.4f, 0.8f, 2.4f);
            kit.Turn("Coal", -4.2f, 1.05f, 2.9f, 9, 1f, 0f, 0.8f, 0.16f, 0f, 0.22f);
            kit.Turn("Fire", -4.2f, 1.15f, 2.95f, 7, 0.6f, 0f, 0.42f, 0.3f, 0.15f, 0.65f, 0f, 0.85f);
            kit.Turn("Fire", -3.75f, 1.13f, 2.75f, 6, 0.3f, 0f, 0.18f, 0.25f, 0f, 0.5f);
            // Körük
            kit.Box("Leather", new Vector3(-6f, 0.95f, 1.7f), new Vector3(0.7f, 0.55f, 1.2f), Quaternion.Euler(-8f, 20f, 0f));
            kit.Box("Wood", new Vector3(-6f, 1.27f, 1.7f), new Vector3(0.8f, 0.07f, 1.4f), Quaternion.Euler(-14f, 20f, 0f));
            kit.Box("Wood", new Vector3(-6f, 0.65f, 1.7f), new Vector3(0.8f, 0.07f, 1.4f), Quaternion.Euler(0f, 20f, 0f));

            // Örs, üstünde kızgın demir
            kit.Turn("DarkWood", -1.45f, 0f, 0.35f, 9, 0.42f, 0f, 0.37f, 0.55f, 0f, 0.55f);
            kit.Turn("Iron", -1.45f, 0f, 0.35f, 9, 0.40f, 0.36f, 0.42f, 0.38f, 0.42f, 0.46f, 0.38f, 0.48f);
            TownMapBuilder.Anvil(kit, -1.45f, 0.55f, 0.35f, 1.25f);
            kit.Box("HotIron", new Vector3(-1.35f, 1.06f, 0.33f), new Vector3(0.95f, 0.045f, 0.1f), Quaternion.Euler(0f, 8f, 0f));

            // Su fıçısı ve alet tezgâhı
            kit.Barrel(-3.1f, 0f, 0.4f, 1.05f);
            kit.Turn("Water", -3.1f, 0.88f, 0.4f, 10, 0.26f, 0.06f, 0f, 0.07f);
            kit.Table(2.4f, 3.2f, 3f, 1.1f, 0.95f);
            kit.Box("Iron", new Vector3(1.6f, 1.05f, 3f), new Vector3(0.5f, 0.05f, 0.09f), Quaternion.Euler(0f, 30f, 0f));
            kit.Box("Wood", new Vector3(2.5f, 1.05f, 2.9f), new Vector3(0.5f, 0.05f, 0.05f), Quaternion.Euler(0f, -20f, 0f));
            kit.Box("Iron", new Vector3(2.26f, 1.08f, 2.81f), new Vector3(0.12f, 0.13f, 0.24f), Quaternion.Euler(0f, -20f, 0f));
            kit.Candle(3.4f, 1f, 3.2f);

            // Duvarda kılıçlar ve kalkanlar
            kit.Box("DarkWood", 0.8f, 2.7f, 4.4f, 5.6f, 0.14f, 0.16f);
            for (var i = 0; i < 6; i++) Sword(kit, -1.4f + i * 0.75f, 2.65f, 4.25f, 1.1f + 0.12f * (i % 3), i % 2 == 0);
            for (var i = 0; i < 2; i++)
            {
                var front = Quaternion.Euler(-90f, 0f, 0f);
                var at = new Vector3(3.6f + i * 1.35f, 2.5f, 4.35f);
                kit.Turn(i == 0 ? "Red" : "Blue", at, front, 14, 0.52f, 0f, 0.36f, 0.09f, 0.16f, 0.13f);
                kit.Turn("Bronze", at, front, 14, 0.56f, -0.02f, 0.58f, 0.03f, 0.5f, 0.05f);
                kit.Turn("Bronze", at, front, 9, 0.18f, 0.1f, 0.12f, 0.2f, 0f, 0.22f);
            }
            // Zırh askısı
            kit.At(4.4f, 0f, 1.6f, -18f);
            kit.Turn("DarkWood", 0f, 0f, 0f, 8, 0.32f, 0f, 0.3f, 0.08f, 0.06f, 0.1f, 0.06f, 1.6f);
            kit.Turn("Iron", 0f, 0.85f, 0f, 9, 0.26f, 0f, 0.24f, 0.25f, 0.34f, 0.62f, 0.2f, 0.76f, 0.1f, 0.78f);
            kit.Turn("Bronze", 0f, 1.68f, 0f, 9, 0.17f, 0f, 0.17f, 0.18f, 0.1f, 0.3f, 0f, 0.33f);
            kit.Box("Red", 0f, 2.05f, 0.02f, 0.05f, 0.16f, 0.36f);
            for (var s = -1; s <= 1; s += 2) kit.Turn("Bronze", new Vector3(s * 0.33f, 1.42f, 0f), Quaternion.Euler(0f, 0f, -s * 25f), 8, 0.17f, 0f, 0.14f, 0.1f, 0f, 0.16f);

            var room = Finish(kit, parent, "SmithRoom", palette, meshes);
            var look = new TownPerson { Tunic = "Leather", Trousers = "RoofSlateDark", Apron = "DarkWood", Skin = "SkinDark", LongHair = true, Wide = true, Arms = false };
            room.Host = Person(room.Root, "Smith", palette, meshes, new Vector3(-1.5f, 0f, 1.2f), 0f, 1.12f, look);
            var left = new TownKit();
            left.At(0f, 0f, 0f);
            left.Beam(look.Skin, new Vector3(-0.29f, 1.32f, 0f), new Vector3(-0.42f, 1.06f, -0.12f), 0.16f);
            left.Beam(look.Skin, new Vector3(-0.42f, 1.06f, -0.12f), new Vector3(-0.2f, 0.98f, -0.55f), 0.12f);
            left.Beam("Iron", new Vector3(-0.2f, 0.98f, -0.55f), new Vector3(-0.1f, 0.96f, -0.8f), 0.05f);
            left.Build(room.Host, "LeftArm", palette, meshes);

            var pivot = new GameObject("HammerArm").transform;
            pivot.SetParent(room.Host, false);
            pivot.localPosition = new Vector3(0.31f, 1.32f, 0f);
            var arm = new TownKit();
            arm.At(0f, 0f, 0f);
            arm.Beam(look.Skin, Vector3.zero, new Vector3(0.05f, -0.16f, -0.26f), 0.16f);
            arm.Beam(look.Skin, new Vector3(0.05f, -0.16f, -0.26f), new Vector3(-0.08f, -0.2f, -0.55f), 0.12f);
            arm.Beam("Wood", new Vector3(-0.06f, -0.2f, -0.5f), new Vector3(-0.17f, -0.2f, -0.92f), 0.045f);
            arm.Box("Iron", new Vector3(-0.17f, -0.22f, -0.9f), new Vector3(0.14f, 0.3f, 0.14f), Quaternion.identity);
            arm.Build(pivot, "Arm", palette, meshes);
            room.HammerArm = pivot;
            return room;
        }

        public static Room Oracle(Transform parent, TownPalette palette, List<Mesh> meshes)
        {
            var kit = new TownKit { WoodTile = 1.1f, StoneTile = 2.2f };
            kit.At(0f, 0f, 0f);
            kit.Box("DarkWood", 0f, -0.05f, 0f, 14f, 0.1f, 11f);
            for (var i = 0; i < 26; i++)
            {
                var a = Quaternion.Euler(0f, -100f + i * 8f, 0f);
                // Kumaş kıvrımları: panolar sırayla içeri dışarı durur.
                kit.Box(i % 4 == 0 ? "Gold" : "Purple", a * new Vector3(0f, 0f, 5f + (i % 2) * 0.16f) + Vector3.up * 2f, new Vector3(0.78f, 4.4f, 0.1f), a);
            }
            kit.Turn("Purple", 0f, 0f, 0f, 14, 0f, 6.4f, 6.4f, 3.9f);
            kit.Turn("Red", 0f, 0f, 0f, 16, 3.2f, 0f, 3.1f, 0.03f, 0f, 0.03f);
            kit.Turn("Gold", 0f, 0.01f, 0f, 16, 2.7f, 0.02f, 2.65f, 0.035f, 2.45f, 0.035f, 2.4f, 0.02f);

            kit.Turn("Purple", -1.3f, 0f, 0.2f, 12, 1.15f, 0f, 0.98f, 0.5f, 0.95f, 0.82f, 0f, 0.83f);
            kit.Turn("Gold", -1.3f, 0.78f, 0.2f, 12, 0.96f, 0f, 1f, 0.02f, 1f, 0.06f, 0.94f, 0.07f);
            kit.Turn("Bronze", -1.3f, 0.84f, 0.1f, 9, 0.22f, 0f, 0.13f, 0.07f, 0.17f, 0.12f);
            kit.Turn("Crystal", -1.3f, 0.92f, 0.1f, 12, 0f, 0f, 0.17f, 0.05f, 0.25f, 0.19f, 0.25f, 0.29f, 0.16f, 0.44f, 0f, 0.5f);
            for (var i = 0; i < 4; i++)
                kit.Box(i % 2 == 0 ? "Paper" : "Red", new Vector3(-0.85f + i * 0.13f, 0.85f, -0.25f - i * 0.03f), new Vector3(0.17f, 0.012f, 0.27f), Quaternion.Euler(0f, -14f + i * 13f, 0f));
            kit.Candle(-2f, 0.84f, 0.1f);
            kit.Candle(-1.95f, 0.84f, -0.2f);
            foreach (var x in new[] { -4.2f, -3.6f, 1.8f, 2.6f })
            {
                kit.Turn("Iron", x, 0f, 2.6f, 7, 0.22f, 0f, 0.05f, 0.12f, 0.04f, 1.4f, 0.14f, 1.46f);
                kit.Candle(x, 1.45f, 2.6f);
            }
            for (var i = 0; i < 7; i++)
            {
                var x = -4f + i * 1.1f;
                var h = 3.1f + (i % 3) * 0.3f;
                kit.Beam("Rope", new Vector3(x, h, 1.6f), new Vector3(x, 4.8f, 1.6f), 0.02f);
                kit.Turn("Gold", x, h - 0.28f, 1.6f, 5, 0f, 0f, 0.1f, 0.14f, 0f, 0.28f);
            }
            var room = Finish(kit, parent, "OracleRoom", palette, meshes);
            room.Host = Person(room.Root, "Oracle", palette, meshes, new Vector3(-1.3f, -0.12f, 1.35f), 0f, 1.05f,
                new TownPerson { Tunic = "Purple", Trousers = "Purple", Hood = true, Hair = "HairGrey" });
            return room;
        }

        private static Room Finish(TownKit kit, Transform parent, string name, TownPalette palette, List<Mesh> meshes) =>
            new Room { Root = kit.Build(parent, name, palette, meshes).transform };

        private static Transform Person(Transform parent, string name, TownPalette palette, List<Mesh> meshes, Vector3 at, float yaw, float scale, TownPerson look)
        {
            var kit = new TownKit();
            kit.At(0f, 0f, 0f);
            kit.Person(look);
            var person = kit.Build(parent, name, palette, meshes).transform;
            person.localPosition = at;
            person.localRotation = Quaternion.Euler(0f, yaw, 0f);
            person.localScale = Vector3.one * scale;
            return person;
        }

        private static void Shell(TownKit kit, string wall, float w, float d, float h)
        {
            kit.At(0f, 0f, 0f);
            for (var i = 0; i < 14; i++) // döşeme tahtaları
                kit.Box(i % 2 == 0 ? "Wood" : "DarkWood", -w * 0.5f + (i + 0.5f) * w / 14f, -0.06f, 0f, w / 14f - 0.02f, 0.1f, d + 3f);
            kit.Box(wall, 0f, h * 0.5f, d * 0.5f + 0.1f, w, h, 0.2f);
            for (var s = -1; s <= 1; s += 2) kit.Box(wall, s * (w * 0.5f + 0.1f), h * 0.5f, 0f, 0.2f, h, d + 3f);
            kit.Box("DarkWood", 0f, h + 0.1f, 0f, w, 0.2f, d + 3f);
        }

        private static void TableSet(TownKit kit)
        {
            kit.Table(0f, 0f, 1.5f, 1f);
            kit.Mug(-0.35f, 0.83f, 0.12f, 1.15f);
            kit.Mug(0.42f, 0.83f, 0.05f, 1.15f);
            kit.Candle(0.02f, 0.83f, 0.2f);
            kit.Turn("Bronze", 0.05f, 0.83f, -0.2f, 9, 0.1f, 0f, 0.21f, 0.04f, 0.17f, 0.04f);
            kit.Turn("PlasterWarm", 0.05f, 0.86f, -0.2f, 7, 0.13f, 0f, 0.12f, 0.08f, 0f, 0.12f);
        }

        private static void Chandelier(TownKit kit, float x, float y, float z)
        {
            kit.At(x, y, z);
            kit.Beam("Iron", new Vector3(0f, 0f, 0f), new Vector3(0f, 1f, 0f), 0.04f);
            for (var i = 0; i < 8; i++)
            {
                var a = Quaternion.Euler(0f, i * 45f, 0f);
                kit.Box("DarkWood", a * new Vector3(0f, 0f, 0.75f), new Vector3(0.66f, 0.1f, 0.12f), a);
                if (i % 2 != 0) continue;
                kit.Beam("Iron", a * new Vector3(0f, 0.04f, 0.75f), new Vector3(0f, 0.6f, 0f), 0.03f);
                var p = a * new Vector3(0f, 0.05f, 0.75f);
                kit.Candle(p.x, p.y, p.z);
            }
        }

        private static void Sword(TownKit kit, float x, float y, float z, float length, bool gold)
        {
            kit.Box("Iron", x, y - 0.12f - length * 0.5f, z, 0.1f, length, 0.03f);
            kit.Turn("Iron", new Vector3(x, y - 0.12f - length, z), Quaternion.Euler(180f, 0f, 0f), 4, 0.06f, 0f, 0f, 0.13f);
            kit.Box(gold ? "Gold" : "Bronze", x, y - 0.1f, z, 0.36f, 0.07f, 0.07f);
            kit.Box("Leather", x, y + 0.06f, z, 0.055f, 0.26f, 0.055f);
            kit.Box(gold ? "Gold" : "Bronze", x, y + 0.22f, z, 0.1f, 0.09f, 0.09f);
        }
    }
}
