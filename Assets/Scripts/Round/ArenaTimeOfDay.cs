using UnityEngine;

namespace Gyroslash.Round
{
    /// <summary>
    /// Arenanın saati. Raunt ilerledikçe öğleden geceye döner; gece meşaleler öne çıkar.
    /// Düşman her saatte okunur kalmalı: arkadan vuran kontur ışığı karanlık arttıkça güçlenir.
    /// </summary>
    public struct ArenaTimeOfDay
    {
        public Color sun;
        public float sunIntensity;
        public Vector3 sunAngles;
        public Color ambientSky;
        public Color ambientEquator;
        public Color ambientGround;
        public Color fog;
        public float fogDensity;
        public Color skyTint;
        public Color rim;
        public float rimIntensity;
        public float fire;
        public float bloom;

        public static readonly ArenaTimeOfDay Noon = new ArenaTimeOfDay
        {
            sun = new Color(1f, 0.91f, 0.79f), sunIntensity = 1.55f, sunAngles = new Vector3(56f, -40f, 0f),
            ambientSky = new Color(0.44f, 0.52f, 0.62f), ambientEquator = new Color(0.46f, 0.38f, 0.30f), ambientGround = new Color(0.36f, 0.27f, 0.18f),
            fog = new Color(0.80f, 0.68f, 0.54f), fogDensity = 0.0075f, skyTint = Color.white,
            rim = new Color(0.55f, 0.72f, 1.0f), rimIntensity = 3.2f, fire = 1f, bloom = 0.35f
        };

        public static readonly ArenaTimeOfDay Golden = new ArenaTimeOfDay
        {
            sun = new Color(1f, 0.70f, 0.42f), sunIntensity = 1.65f, sunAngles = new Vector3(50f, -46f, 0f),
            ambientSky = new Color(0.46f, 0.42f, 0.46f), ambientEquator = new Color(0.50f, 0.34f, 0.24f), ambientGround = new Color(0.36f, 0.23f, 0.14f),
            fog = new Color(0.92f, 0.60f, 0.36f), fogDensity = 0.011f, skyTint = new Color(1.05f, 0.78f, 0.56f),
            rim = new Color(1f, 0.72f, 0.45f), rimIntensity = 3.8f, fire = 1.1f, bloom = 0.45f
        };

        public static readonly ArenaTimeOfDay Dusk = new ArenaTimeOfDay
        {
            sun = new Color(0.95f, 0.46f, 0.36f), sunIntensity = 1.05f, sunAngles = new Vector3(48f, -48f, 0f),
            ambientSky = new Color(0.32f, 0.27f, 0.42f), ambientEquator = new Color(0.40f, 0.24f, 0.26f), ambientGround = new Color(0.24f, 0.15f, 0.13f),
            fog = new Color(0.56f, 0.30f, 0.32f), fogDensity = 0.014f, skyTint = new Color(0.74f, 0.42f, 0.46f),
            rim = new Color(1f, 0.55f, 0.42f), rimIntensity = 4.4f, fire = 1.2f, bloom = 0.50f
        };

        public static readonly ArenaTimeOfDay Night = new ArenaTimeOfDay
        {
            sun = new Color(0.56f, 0.68f, 1f), sunIntensity = 0.75f, sunAngles = new Vector3(56f, -40f, 0f),
            ambientSky = new Color(0.17f, 0.21f, 0.34f), ambientEquator = new Color(0.22f, 0.18f, 0.22f), ambientGround = new Color(0.16f, 0.11f, 0.09f),
            fog = new Color(0.11f, 0.12f, 0.21f), fogDensity = 0.016f, skyTint = new Color(0.12f, 0.15f, 0.28f),
            rim = new Color(0.50f, 0.68f, 1f), rimIntensity = 5.0f, fire = 1.45f, bloom = 0.60f
        };

        /// <summary>Altı rauntta bir gün döner. Boss hep kızıl alacakaranlıkta çıkar.</summary>
        public static ArenaTimeOfDay ForRound(int round, bool boss)
        {
            if (round < 1) return Noon;
            if (boss) return Dusk;
            switch ((round - 1) % 6)
            {
                case 0: return Noon;
                case 1: return Golden;
                default: return Night;
            }
        }

        public static ArenaTimeOfDay Lerp(in ArenaTimeOfDay a, in ArenaTimeOfDay b, float t)
        {
            return new ArenaTimeOfDay
            {
                sun = Color.Lerp(a.sun, b.sun, t),
                sunIntensity = Mathf.Lerp(a.sunIntensity, b.sunIntensity, t),
                sunAngles = Vector3.Lerp(a.sunAngles, b.sunAngles, t),
                ambientSky = Color.Lerp(a.ambientSky, b.ambientSky, t),
                ambientEquator = Color.Lerp(a.ambientEquator, b.ambientEquator, t),
                ambientGround = Color.Lerp(a.ambientGround, b.ambientGround, t),
                fog = Color.Lerp(a.fog, b.fog, t),
                fogDensity = Mathf.Lerp(a.fogDensity, b.fogDensity, t),
                skyTint = Color.Lerp(a.skyTint, b.skyTint, t),
                rim = Color.Lerp(a.rim, b.rim, t),
                rimIntensity = Mathf.Lerp(a.rimIntensity, b.rimIntensity, t),
                fire = Mathf.Lerp(a.fire, b.fire, t),
                bloom = Mathf.Lerp(a.bloom, b.bloom, t)
            };
        }
    }
}
