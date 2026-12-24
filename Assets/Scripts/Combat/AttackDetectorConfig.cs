using UnityEngine;

namespace Gyroslash.Combat
{
    /// <summary>
    /// AttackDetector'ın bütün eşikleri. Kodda sabit sayı olmasın diye ScriptableObject (plans 01-MIMARI).
    /// Oluşturmak için: Project penceresi → sağ tık → Create → Gyroslash → Attack Detector Config.
    /// Asset verilmezse AttackDetector bu varsayılanlarla çalışır.
    ///
    /// Hız birimi: bıçak ucunun hızı, "bıçak boyu / saniye". Bıçak birim uzunlukta sayıldığı için
    /// pratikte rad/s ile aynı şey (5 rad/s ≈ saniyede ~290° savurma).
    /// </summary>
    [CreateAssetMenu(menuName = "Gyroslash/Attack Detector Config", fileName = "AttackDetectorConfig")]
    public class AttackDetectorConfig : ScriptableObject
    {
        [Header("Eşikler (rad/s)")]
        [Tooltip("Uç hızı bunu geçince saldırı BAŞLAR (Started).")]
        public float startSpeed = 3.2f;

        [Tooltip("Uç hızı bunun altına düşünce saldırı BİTER. startSpeed'den küçük olmalı (histerezis: eşikte titreyip aç-kapa yapmasın).")]
        public float endSpeed = 2.2f;

        [Tooltip("Kolu bileği çevirmeden savurmak da saldırı sayılsın: elin hızı (m/s) × bu = uç hızı. 0 = sadece dönüş sayılır.")]
        public float handSpeedWeight = 2.5f;

        [Tooltip("Bu hız ve üstü speed = 1 sayılır. Normalizasyon için.")]
        public float fullSpeed = 12f;

        [Header("Süreler (ms)")]
        [Tooltip("Bundan kısa süren saldırı Ended değil Cancelled olur (el titremesi, yanlış alarm).")]
        public int minDurationMs = 80;

        [Tooltip("Saldırı bittikten sonra bu kadar süre yeni saldırı başlamaz (kılıcın geri sekmesi yeni saldırı sayılmasın).")]
        public int cooldownMs = 150;

        [Tooltip("Saldırı sürerken kaç ms'de bir Active olayı yollansın.")]
        public int activeIntervalMs = 50;

        [Tooltip("Bundan uzun süren saldırı zorla Ended olur (oyuncu kılıcı durmadan çeviriyorsa).")]
        public int maxDurationMs = 1500;

        [Tooltip("Saldırı Ended olduktan sonra bu kadar ms içinde gelen temas hâlâ o saldırıya sayılır.")]
        public int contactGraceMs = 150;
    }
}
