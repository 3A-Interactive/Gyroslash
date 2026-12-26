using UnityEngine;

namespace Gyroslash.Motion
{
    /// <summary>Müzik katmanlarının ses düzeyleri (0-1).</summary>
    public struct MusicMix
    {
        public float menu;
        public float calm;
        public float drive;
        public float peak;
        public float tension;
    }

    /// <summary>
    /// Dövüşün ne kadar kızıştığı (0-1) ve bunun müziğe, kılıcın alevine çevrilmesi.
    /// Vuruş ısıtır, zaman ve yenen darbe soğutur. Kombo sürdükçe belli bir seviyenin altına inmez.
    /// </summary>
    public sealed class FightHeat
    {
        private const float CoolPerSecond = 0.07f;
        private const int FirstFlameCombo = 4;
        private const int FullFlameCombo = 8;

        public float Value { get; private set; }

        public void Reset() => Value = 0f;
        public void Add(float amount) => Value = Mathf.Clamp01(Value + amount);

        public void Step(float dt, int combo)
        {
            var floor = Mathf.Clamp01(combo * 0.1f) * 0.8f;
            Value = Mathf.Max(floor, Mathf.MoveTowards(Value, 0f, CoolPerSecond * dt));
        }

        /// <summary>Kılıcın alevi: 4. komboda tutuşur, 8. komboda tam yanar.</summary>
        public static float Flame(int combo)
        {
            if (combo < FirstFlameCombo) return 0f;
            return Mathf.Lerp(0.35f, 1f, Mathf.InverseLerp(FirstFlameCombo, FullFlameCombo, combo));
        }

        /// <param name="lastSeconds">0 = süre bol, 1 = son saniyeler</param>
        public static MusicMix Mix(bool fighting, float heat, float lastSeconds)
        {
            if (!fighting) return new MusicMix { menu = 1f };
            return new MusicMix
            {
                calm = 1f,
                drive = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.12f, 0.40f, heat)),
                peak = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.50f, 0.80f, heat)),
                tension = Mathf.Clamp01(lastSeconds)
            };
        }
    }
}
