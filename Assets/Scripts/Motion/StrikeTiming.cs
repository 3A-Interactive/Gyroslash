using UnityEngine;

namespace Gyroslash.Motion
{
    /// <summary>
    /// Hazırlık süresi her saldırıda değişir ama silah tam zamanında inmeli. Kalkış ve bekleme süreye göre uzar,
    /// savuruşun kendisi hep klipteki hızıyla oynar: uzun hazırlık vuruşu ağır çekime çevirmez.
    /// </summary>
    public static class StrikeTiming
    {
        /// <summary>Hazırlık başlayalı time saniye oldu, darbe windup'ta inecek: klibin hangi saniyesi?</summary>
        public static float ClipTime(float time, float windup, float raised, float release, float contact)
        {
            var swing = contact - release;
            if (windup <= swing) return contact - windup + time;     // kalkışa vakit yok, doğrudan savur
            if (time >= windup - swing) return contact + (time - windup);
            var prepare = windup - swing;
            var raise = Mathf.Min(raised, prepare * 0.6f);
            if (time < raise) return raised * Mathf.Clamp01(time / raise);
            return Mathf.Lerp(raised, release, (time - raise) / (prepare - raise));
        }
    }
}
