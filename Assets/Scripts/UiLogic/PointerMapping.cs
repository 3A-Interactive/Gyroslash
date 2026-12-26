using UnityEngine;

namespace Gyroslash.UiLogic
{
    /// <summary>Bıçağın baktığı yönü ekrandaki bir noktaya çevirir (lazer işaretçi gibi).</summary>
    public static class PointerMapping
    {
        // Bilekten rahat ulaşılan açılar: ekranın kenarı bu kadar derece çevirince gelir.
        public const float HalfYawDegrees = 24f;
        public const float HalfPitchDegrees = 15f;

        /// <param name="viewDirection">Bıçağın yönü, kameraya göre (x sağ, y yukarı, z ileri).</param>
        /// <param name="neutralPitch">Ekranın ortası sayılan yükseklik açısı, derece.</param>
        /// <returns>Ekran noktası, 0-1 arası; dışarı taşarsa kenarda kalır.</returns>
        public static Vector2 ToViewport(Vector3 viewDirection, float neutralPitch)
        {
            var yaw = Mathf.Atan2(viewDirection.x, viewDirection.z) * Mathf.Rad2Deg;
            var pitch = PitchDegrees(viewDirection) - neutralPitch;
            return new Vector2(
                Mathf.Clamp01(0.5f + 0.5f * yaw / HalfYawDegrees),
                Mathf.Clamp01(0.5f + 0.5f * pitch / HalfPitchDegrees));
        }

        public static float PitchDegrees(Vector3 direction)
        {
            return Mathf.Asin(Mathf.Clamp(direction.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;
        }
    }
}
