using System.Collections.Generic;
using UnityEngine;

namespace Gyroslash.Town
{
    /// <summary>
    /// Kasabanın materyalleri. Dokulu olanlar arenanınkiler (Resources/Arena); düz renkler onların çalışma anındaki
    /// kopyası, yani yeni asset ve yeni shader varyantı yok.
    /// </summary>
    public sealed class TownPalette
    {
        private static readonly Dictionary<string, Color> Flat = new Dictionary<string, Color>
        {
            { "Grass", new Color(0.33f, 0.43f, 0.19f) },
            { "GrassDark", new Color(0.24f, 0.34f, 0.16f) },
            { "Path", new Color(0.62f, 0.51f, 0.36f) },
            { "Plaster", new Color(0.86f, 0.78f, 0.63f) },
            { "PlasterWarm", new Color(0.80f, 0.62f, 0.42f) },
            { "Marble", new Color(0.80f, 0.74f, 0.64f) },
            { "Arch", new Color(0.13f, 0.09f, 0.07f) },
            { "RoofRed", new Color(0.62f, 0.23f, 0.13f) },
            { "RoofRedDark", new Color(0.50f, 0.18f, 0.11f) },
            { "RoofBrown", new Color(0.42f, 0.27f, 0.17f) },
            { "RoofBrownDark", new Color(0.34f, 0.21f, 0.13f) },
            { "RoofSlate", new Color(0.27f, 0.32f, 0.38f) },
            { "RoofSlateDark", new Color(0.21f, 0.25f, 0.31f) },
            { "Leaf", new Color(0.27f, 0.42f, 0.16f) },
            { "LeafDark", new Color(0.15f, 0.29f, 0.14f) },
            { "Purple", new Color(0.36f, 0.17f, 0.42f) },
            { "Gold", new Color(0.88f, 0.64f, 0.22f) },
            { "Red", new Color(0.66f, 0.13f, 0.10f) },
            { "Blue", new Color(0.18f, 0.33f, 0.52f) },
            { "Linen", new Color(0.85f, 0.79f, 0.67f) },
            { "Leather", new Color(0.33f, 0.19f, 0.11f) },
            { "Skin", new Color(0.80f, 0.56f, 0.41f) },
            { "SkinDark", new Color(0.52f, 0.33f, 0.22f) },
            { "Hair", new Color(0.13f, 0.08f, 0.06f) },
            { "HairGrey", new Color(0.62f, 0.60f, 0.57f) },
            { "HairRed", new Color(0.48f, 0.20f, 0.09f) },
            { "Water", new Color(0.20f, 0.45f, 0.55f) },
            { "Straw", new Color(0.78f, 0.62f, 0.30f) },
            { "Ale", new Color(0.80f, 0.48f, 0.12f) },
            { "Glass", new Color(0.24f, 0.42f, 0.30f) },
            { "Paper", new Color(0.88f, 0.80f, 0.62f) },
        };

        // Kendi ışığı olan yüzeyler; pencere gece yanar, gündüz söner (TownStage ayarlar).
        private static readonly Dictionary<string, Color> Glowing = new Dictionary<string, Color>
        {
            { "Window", new Color(1.25f, 0.66f, 0.20f) },
            { "Fire", new Color(1.75f, 0.60f, 0.09f) },
            { "Candle", new Color(1.9f, 1.15f, 0.36f) },
            { "Crystal", new Color(0.50f, 0.26f, 1.15f) },
            { "HotIron", new Color(1.9f, 0.48f, 0.05f) },
        };

        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

        private readonly Dictionary<string, Material> _materials = new Dictionary<string, Material>();
        private readonly List<Material> _created = new List<Material>();

        public Material Get(string name)
        {
            if (_materials.TryGetValue(name, out var material)) return material;
            if (Flat.TryGetValue(name, out var color))
            {
                material = Copy("Hills");
                if (material != null) material.SetColor(BaseColor, color);
            }
            else if (Glowing.TryGetValue(name, out var glow))
            {
                material = Copy("Coal");
                if (material != null)
                {
                    material.SetColor(BaseColor, new Color(0.16f, 0.14f, 0.13f));
                    material.SetColor(EmissionColor, glow);
                }
            }
            else
            {
                material = Load(name);
            }
            _materials[name] = material;
            return material;
        }

        /// <param name="level">0: sönük, 1: tam yanan.</param>
        public void SetGlow(string name, float level)
        {
            var material = Get(name);
            if (material != null) material.SetColor(EmissionColor, Glowing[name] * level);
        }

        /// <summary>Kasabaya özel, sonradan değiştirilebilen kopya; asset'in kendisi değişmez.</summary>
        public Material Copy(string arenaMaterial)
        {
            var source = Load(arenaMaterial);
            if (source == null) return null;
            var copy = new Material(source);
            _created.Add(copy);
            return copy;
        }

        public void Dispose()
        {
            foreach (var material in _created)
                if (material != null) Object.Destroy(material);
            _created.Clear();
            _materials.Clear();
        }

        private static Material Load(string name)
        {
            var material = Resources.Load<Material>("Arena/" + name);
            if (material == null) Debug.LogError($"[TownPalette] Resources/Arena/{name}.mat yok");
            return material;
        }
    }
}
