using System.Collections.Generic;
using UnityEngine;
using MeshBuilder = Gyroslash.Round.ColosseumBuilder.MeshBuilder;

namespace Gyroslash.Town
{
    /// <summary>
    /// Kasabanın low-poly parçaları: ev, ağaç, insan, masa... Bir kit bir binadır; aynı materyaldeki parçalar tek
    /// mesh'te toplanır. Bütün parçalar yerelde -Z'ye (kameraya) bakar.
    /// </summary>
    public sealed class TownKit
    {
        private readonly Dictionary<string, MeshBuilder> _byMaterial = new Dictionary<string, MeshBuilder>();
        private Matrix4x4 _place = Matrix4x4.identity;

        /// <summary>Doku bir tekrarda kaç metre; harita uzaktan görüldüğü için içeriden büyük tutulur.</summary>
        public float WoodTile = 1.6f;
        public float StoneTile = 3.2f;

        public GameObject Build(Transform parent, string name, TownPalette palette, List<Mesh> created, bool castShadows = true)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            foreach (var batch in _byMaterial)
            {
                var mesh = batch.Value.ToMesh($"{name}_{batch.Key}");
                created.Add(mesh);
                var go = new GameObject(batch.Key);
                go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = palette.Get(batch.Key);
                renderer.shadowCastingMode = castShadows
                    ? UnityEngine.Rendering.ShadowCastingMode.On
                    : UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return root;
        }

        public TownKit At(float x, float y, float z, float yaw = 0f, float scale = 1f)
        {
            _place = Matrix4x4.TRS(new Vector3(x, y, z), Quaternion.Euler(0f, yaw, 0f), Vector3.one * scale);
            return this;
        }

        private MeshBuilder On(string material)
        {
            if (!_byMaterial.TryGetValue(material, out var mb)) _byMaterial[material] = mb = new MeshBuilder();
            mb.Xform = _place;
            return mb;
        }

        private float TileOf(string material) => material.Contains("Wood") ? WoodTile : StoneTile;

        public void Box(string material, float x, float y, float z, float w, float h, float d) =>
            On(material).AddBlock(new Vector3(x, y, z), new Vector3(w, h, d), Quaternion.identity, TileOf(material));

        public void Box(string material, Vector3 center, Vector3 size, Quaternion rotation) =>
            On(material).AddBlock(center, size, rotation, TileOf(material));

        public void Beam(string material, Vector3 from, Vector3 to, float width)
        {
            var d = to - from;
            Box(material, (from + to) * 0.5f, new Vector3(width, d.magnitude, width), Quaternion.FromToRotation(Vector3.up, d));
        }

        /// <param name="radiusHeight">Aşağıdan yukarı yarıçap, yükseklik çiftleri.</param>
        public void Turn(string material, float x, float y, float z, int sides, params float[] radiusHeight) =>
            Turn(material, new Vector3(x, y, z), Quaternion.identity, sides, radiusHeight);

        public void Turn(string material, Vector3 origin, Quaternion rotation, int sides, params float[] radiusHeight)
        {
            var profile = new Vector2[radiusHeight.Length / 2];
            for (var i = 0; i < profile.Length; i++)
                profile[i] = new Vector2(radiusHeight[i * 2], radiusHeight[i * 2 + 1]);
            On(material).AddLathe(origin, rotation, profile, sides, TileOf(material));
        }

        /// <summary>-Z'ye bakan üçgen (çatı alınlığı).</summary>
        private void GableEnd(string material, float x0, float x1, float y, float top, float z, bool front)
        {
            var a = new Vector3(front ? x0 : x1, y, z);
            var b = new Vector3((x0 + x1) * 0.5f, top, z);
            var c = new Vector3(front ? x1 : x0, y, z);
            var uv = new Vector2(0f, 0f);
            On(material).AddQuad(a, b, b, c, uv, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(1f, 0f));
        }

        /// <summary>Kiremit sıralı beşik çatı. Mahyası X boyunca uzanır, eğimi kameraya bakar.</summary>
        public void GableRoof(string tiles, float w, float d, float y, float rise, float overhang = 0.45f)
        {
            const int rows = 6;
            var half = d * 0.5f + overhang;
            var drop = rise * overhang / (d * 0.5f);
            var slope = Mathf.Atan2(rise + drop, half) * Mathf.Rad2Deg;
            var length = Mathf.Sqrt(half * half + (rise + drop) * (rise + drop)) / rows;
            for (var side = -1; side <= 1; side += 2)
            for (var i = 0; i < rows; i++)
            {
                var t = (i + 0.5f) / rows;
                var center = new Vector3(0f, y - drop + (rise + drop) * t + 0.08f, side * half * (1f - t));
                Box(i % 2 == 0 ? tiles : tiles + "Dark", center, new Vector3(w + overhang * 1.6f, 0.13f, length * 1.18f),
                    Quaternion.Euler(side * (slope - 5f), 0f, 0f));
            }
            Box(tiles + "Dark", 0f, y + rise + 0.12f, 0f, w + overhang * 1.8f, 0.24f, 0.34f);
        }

        /// <summary>Mahyası Z boyunca uzanan, alınlığı kameraya bakan çatı.</summary>
        public void FrontGable(string tiles, string wall, float w, float d, float y, float rise, float overhang = 0.4f)
        {
            var saved = _place;
            GableEnd(wall, -w * 0.5f, w * 0.5f, y, y + rise, -d * 0.5f, true);
            GableEnd(wall, -w * 0.5f, w * 0.5f, y, y + rise, d * 0.5f, false);
            _place = saved * Matrix4x4.Rotate(Quaternion.Euler(0f, 90f, 0f));
            GableRoof(tiles, d, w, y, rise, overhang);
            _place = saved;
        }

        public void FrontGableAt(string tiles, string wall, float w, float d, float y, float rise, Vector3 offset)
        {
            var saved = _place;
            _place = saved * Matrix4x4.Translate(offset);
            FrontGable(tiles, wall, w, d, y, rise);
            _place = saved;
        }

        public void SideGables(string wall, float w, float d, float y, float rise)
        {
            var saved = _place;
            _place = saved * Matrix4x4.Rotate(Quaternion.Euler(0f, 90f, 0f));
            GableEnd(wall, -d * 0.5f, d * 0.5f, y, y + rise, -w * 0.5f, true);
            GableEnd(wall, -d * 0.5f, d * 0.5f, y, y + rise, w * 0.5f, false);
            _place = saved;
        }

        public void Window(float x, float y, float z, float w = 0.8f, float h = 1f, bool shutters = true)
        {
            Box("Window", x, y, z, w, h, 0.08f);
            Box("DarkWood", x, y + h * 0.5f, z - 0.03f, w + 0.22f, 0.13f, 0.16f);
            Box("DarkWood", x, y - h * 0.5f, z - 0.05f, w + 0.28f, 0.13f, 0.24f);
            Box("DarkWood", x, y, z - 0.05f, 0.07f, h, 0.06f);
            Box("DarkWood", x, y, z - 0.05f, w, 0.07f, 0.06f);
            if (!shutters) return;
            for (var s = -1; s <= 1; s += 2)
                Box("Wood", x + s * (w * 0.5f + 0.20f), y, z - 0.05f, 0.34f, h, 0.08f);
        }

        public void Door(float x, float y, float z, float w = 1.1f, float h = 2f)
        {
            Box("DarkWood", x, y + h * 0.5f, z, w + 0.3f, h + 0.15f, 0.12f);
            Box("Wood", x, y + h * 0.5f - 0.04f, z - 0.07f, w, h - 0.08f, 0.08f);
            for (var i = 0; i < 2; i++) Box("Iron", x, y + 0.5f + i * h * 0.5f, z - 0.12f, w * 0.9f, 0.09f, 0.04f);
            Box("Bronze", x + w * 0.34f, y + h * 0.48f, z - 0.15f, 0.1f, 0.1f, 0.1f);
        }

        /// <summary>Ahşap karkaslı duvar: köşe dikmeleri, kuşak ve çaprazlar.</summary>
        public void TimberWall(string plaster, float w, float d, float y, float h, int bays)
        {
            Box(plaster, 0f, y + h * 0.5f, 0f, w, h, d);
            for (var z = -1; z <= 1; z += 2)
            {
                var face = z * (d * 0.5f + 0.03f);
                for (var i = 0; i <= bays; i++)
                    Box("DarkWood", -w * 0.5f + w * i / bays, y + h * 0.5f, face, 0.2f, h, 0.14f);
                Box("DarkWood", 0f, y + 0.09f, face, w + 0.2f, 0.18f, 0.16f);
                Box("DarkWood", 0f, y + h - 0.09f, face, w + 0.2f, 0.18f, 0.16f);
            }
            for (var x = -1; x <= 1; x += 2)
            {
                var face = x * (w * 0.5f + 0.03f);
                Box("DarkWood", face, y + h * 0.5f, 0f, 0.14f, h, 0.2f);
                Box("DarkWood", face, y + h - 0.09f, 0f, 0.16f, 0.18f, d);
                Beam("DarkWood", new Vector3(face, y + 0.1f, -d * 0.45f), new Vector3(face, y + h - 0.1f, -0.1f), 0.13f);
            }
        }

        public void Chimney(float x, float y, float z, float h, float w = 0.8f)
        {
            Box("Stone", x, y + h * 0.5f, z, w, h, w);
            Box("DarkStone", x, y + h, z, w + 0.22f, 0.22f, w + 0.22f);
            Box("Arch", x, y + h + 0.12f, z, w * 0.6f, 0.06f, w * 0.6f);
        }

        /// <summary>Kasabayı dolduran sıradan ev.</summary>
        public void House(float w, float d, float h, string plaster, string roof, bool frontGable, int seed)
        {
            Box("Stone", 0f, 0.25f, 0f, w + 0.2f, 0.5f, d + 0.2f);
            TimberWall(plaster, w, d, 0.5f, h, Mathf.Max(2, Mathf.RoundToInt(w / 1.6f)));
            var rise = 1.5f + (seed % 3) * 0.25f;
            if (frontGable)
            {
                FrontGable(roof, plaster, w, d, h + 0.5f, rise);
            }
            else
            {
                GableRoof(roof, w, d, h + 0.5f, rise);
                SideGables(plaster, w, d, h + 0.5f, rise);
            }
            var doorSide = seed % 2 == 0 ? -1f : 1f;
            Door(doorSide * w * 0.26f, 0.3f, -d * 0.5f - 0.04f, 0.9f, 1.7f);
            Window(-doorSide * w * 0.24f, 1.6f, -d * 0.5f - 0.03f, 0.7f, 0.8f);
            if (h > 3.4f)
                for (var s = -1; s <= 1; s += 2) Window(s * w * 0.25f, 3.3f, -d * 0.5f - 0.03f, 0.65f, 0.75f);
            if (seed % 3 != 1) Chimney(-doorSide * w * 0.28f, h + 0.5f, d * 0.15f, rise + 0.7f, 0.6f);
        }

        public void Cypress(float h)
        {
            Turn("DarkWood", 0f, 0f, 0f, 5, 0.14f, 0f, 0.11f, 0.6f);
            Turn("LeafDark", 0f, 0.4f, 0f, 7, 0f, 0f, h * 0.13f, h * 0.12f, h * 0.15f, h * 0.35f, h * 0.09f, h * 0.75f, 0f, h);
        }

        public void Tree(float h)
        {
            Turn("DarkWood", 0f, 0f, 0f, 6, 0.20f, 0f, 0.14f, h * 0.5f);
            Turn("Leaf", 0f, h * 0.32f, 0f, 7, 0f, 0f, h * 0.27f, h * 0.10f, h * 0.34f, h * 0.32f, h * 0.20f, h * 0.56f, 0f, h * 0.66f);
            Turn("LeafDark", h * 0.20f, h * 0.36f, -h * 0.08f, 6, 0f, 0f, h * 0.18f, h * 0.09f, h * 0.19f, h * 0.24f, 0f, h * 0.38f);
        }

        public void Barrel(float x, float y, float z, float s = 1f)
        {
            Turn("Wood", x, y, z, 10, 0.27f * s, 0f, 0.35f * s, 0.45f * s, 0.27f * s, 0.9f * s, 0f, 0.88f * s);
            foreach (var h in new[] { 0.14f, 0.7f })
                Turn("Iron", x, y, z, 10, 0.30f * s, h * s, 0.335f * s, (h + 0.02f) * s, 0.335f * s, (h + 0.08f) * s, 0.29f * s, (h + 0.1f) * s);
        }

        /// <summary>Yatık fıçı, kapağı -Z'ye bakar.</summary>
        public void Cask(float x, float y, float z, float r)
        {
            var lay = Quaternion.Euler(90f, 0f, 0f);
            Turn("Wood", new Vector3(x, y, z - r), lay, 12, 0f, 0.05f, r * 0.8f, 0.05f, r * 0.8f, 0f, r * 0.84f, 0f, r, r, r * 0.84f, r * 2f);
            foreach (var t in new[] { 0.12f, 0.55f, 1.35f })
                Turn("Iron", new Vector3(x, y, z - r), lay, 12, r * 0.86f, r * t, r * 1.01f, r * (t + 0.02f), r * 1.01f, r * (t + 0.12f), r * 0.86f, r * (t + 0.14f));
            Box("Bronze", x, y - r * 0.55f, z - r * 1.12f, r * 0.14f, r * 0.14f, r * 0.3f);
        }

        public void Mug(float x, float y, float z, float s = 1f)
        {
            Turn("Wood", x, y, z, 8, 0.085f * s, 0f, 0.095f * s, 0.2f * s, 0.075f * s, 0.2f * s);
            Turn("Linen", x, y, z, 8, 0.08f * s, 0.19f * s, 0.06f * s, 0.235f * s, 0f, 0.24f * s);
            Box("DarkWood", x + 0.13f * s, y + 0.11f * s, z, 0.035f * s, 0.13f * s, 0.035f * s);
        }

        public void Candle(float x, float y, float z)
        {
            Turn("Iron", x, y, z, 7, 0.09f, 0f, 0.09f, 0.02f, 0.03f, 0.03f);
            Turn("Linen", x, y, z, 6, 0.032f, 0.02f, 0.03f, 0.17f, 0f, 0.175f);
            Turn("Candle", x, y + 0.18f, z, 5, 0f, 0f, 0.02f, 0.03f, 0f, 0.085f);
        }

        /// <summary>Ayakta duran kasabalı. Boyu yaklaşık 1.75 m, yüzü -Z'ye bakar.</summary>
        public void Person(TownPerson p)
        {
            var w = p.Wide ? 1.22f : 1f;
            for (var s = -1; s <= 1; s += 2)
            {
                Box("Leather", 0.11f * s * w, 0.06f, -0.04f, 0.15f, 0.12f, 0.27f);
                Box(p.Trousers, 0.11f * s * w, 0.42f, 0f, 0.16f * w, 0.66f, 0.18f);
            }
            Turn(p.Tunic, 0f, 0.62f, 0f, 8, 0.27f * w, 0f, 0.21f * w, 0.32f, 0.26f * w, 0.66f, 0.17f, 0.80f, 0.07f, 0.84f);
            Turn("Leather", 0f, 0.90f, 0f, 8, 0.222f * w, 0f, 0.235f * w, 0.02f, 0.235f * w, 0.08f, 0.222f * w, 0.1f);
            if (p.Apron != null)
            {
                Box(p.Apron, new Vector3(0f, 1.12f, -0.225f * w), new Vector3(0.30f * w, 0.40f, 0.04f), Quaternion.Euler(-4f, 0f, 0f));
                Box(p.Apron, new Vector3(0f, 0.72f, -0.255f * w), new Vector3(0.38f * w, 0.46f, 0.04f), Quaternion.Euler(6f, 0f, 0f));
            }
            if (p.Arms)
            {
                Arm(p, -1, new Vector3(-0.38f * w, 1.05f, -0.03f), new Vector3(-0.30f * w, 0.90f, -0.27f));
                Arm(p, 1, new Vector3(0.38f * w, 1.05f, -0.03f), new Vector3(0.30f * w, 0.90f, -0.27f));
            }
            Head(p, 1.45f);
        }

        private void Arm(TownPerson p, int side, Vector3 elbow, Vector3 hand)
        {
            var shoulder = new Vector3(0.24f * side * (p.Wide ? 1.22f : 1f), 1.32f, 0f);
            Beam(p.Tunic, shoulder, elbow, 0.14f);
            Beam(p.Skin, elbow, hand, 0.10f);
            Box(p.Skin, hand.x, hand.y, hand.z, 0.11f, 0.11f, 0.11f);
        }

        private void Head(TownPerson p, float y)
        {
            Turn(p.Skin, 0f, y - 0.06f, 0f, 7, 0.07f, 0f, 0.07f, 0.10f);
            Turn(p.Skin, 0f, y + 0.02f, 0f, 8, 0.07f, 0f, 0.125f, 0.05f, 0.135f, 0.18f, 0.10f, 0.28f, 0f, 0.31f);
            Box(p.Skin, 0f, y + 0.15f, -0.14f, 0.035f, 0.07f, 0.05f);
            for (var s = -1; s <= 1; s += 2)
            {
                Box("Arch", 0.05f * s, y + 0.19f, -0.125f, 0.028f, 0.03f, 0.02f);
                Box(p.Hair, 0.05f * s, y + 0.225f, -0.127f, 0.055f, 0.016f, 0.022f);
            }
            if (p.Hood)
            {
                Turn(p.Tunic, new Vector3(0f, y - 0.02f, 0.045f), Quaternion.Euler(8f, 0f, 0f), 8, 0.21f, 0f, 0.19f, 0.10f, 0.17f, 0.24f, 0.09f, 0.36f, 0f, 0.42f);
                return;
            }
            if (!p.Bald)
                Turn(p.Hair, new Vector3(0f, y + 0.10f, 0.025f), Quaternion.Euler(14f, 0f, 0f), 8, 0.135f, 0f, 0.15f, 0.12f, 0.11f, 0.22f, 0f, 0.25f);
            if (p.LongHair)
            {
                Turn(p.Hair, new Vector3(0f, y - 0.10f, 0.07f), Quaternion.identity, 8, 0.10f, 0f, 0.15f, 0.08f, 0.15f, 0.26f, 0.10f, 0.34f);
                Turn(p.Hair, new Vector3(0f, y + 0.24f, 0.13f), Quaternion.identity, 7, 0f, 0f, 0.075f, 0.05f, 0.075f, 0.10f, 0f, 0.15f);
            }
            if (p.Beard)
                Turn(p.Hair, new Vector3(0f, y - 0.10f, -0.065f), Quaternion.identity, 7, 0f, 0f, 0.075f, 0.08f, 0.105f, 0.19f, 0.09f, 0.205f);
        }

        public void Table(float x, float z, float w, float d, float h = 0.78f)
        {
            Box("Wood", x, h, z, w, 0.09f, d);
            for (var sx = -1; sx <= 1; sx += 2)
            for (var sz = -1; sz <= 1; sz += 2)
                Box("DarkWood", x + sx * (w * 0.5f - 0.12f), h * 0.5f, z + sz * (d * 0.5f - 0.12f), 0.1f, h, 0.1f);
        }

        public void Stool(float x, float z)
        {
            Turn("Wood", x, 0.42f, z, 8, 0.19f, 0f, 0.20f, 0.05f, 0f, 0.06f);
            for (var i = 0; i < 3; i++)
            {
                var a = i * 120f * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                Beam("DarkWood", new Vector3(x, 0f, z) + dir * 0.2f, new Vector3(x, 0.43f, z) + dir * 0.1f, 0.05f);
            }
        }
    }

    public sealed class TownPerson
    {
        public string Tunic = "Linen";
        public string Trousers = "Leather";
        public string Skin = "Skin";
        public string Hair = "Hair";
        public string Apron;
        public bool Beard;
        public bool LongHair;
        public bool Bald;
        public bool Hood;
        public bool Wide;
        /// <summary>false: kollar ayrı obje olarak kurulacak (demirci çekiç sallar).</summary>
        public bool Arms = true;
    }
}
