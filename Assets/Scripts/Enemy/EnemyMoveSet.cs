using System;
using UnityEngine;

namespace Gyroslash.Enemy
{
    /// <summary>
    /// Bir düşman tipinin bütün hareketleri. Her tip kendi setini kullanır: baltalı savurur, mızraklı saplar.
    /// Klipler olduğu yerde oynar; kökü oyun taşır.
    /// </summary>
    [CreateAssetMenu(menuName = "Gyroslash/Düşman Hareketleri")]
    public sealed class EnemyMoveSet : ScriptableObject
    {
        [Serializable]
        public sealed class Strike
        {
            [Tooltip("Darbenin geldiği taraf, oyuncunun ekranında: 0 sağ, 90 üst, 180 sol, 270 alt.")]
            public float side;
            public AnimationClip clip;
            [Tooltip("Silahın kalkışı bu saniyede biter; buradan sonrası gerilip beklemedir.")]
            public float raised = 0.4f;
            [Tooltip("Asıl savuruş bu saniyede başlar.")]
            public float release = 0.8f;
            [Tooltip("Silah bu saniyede oyuncuya ulaşır.")]
            public float contact = 1f;
        }

        public AnimationClip idle;
        public AnimationClip walk;
        [Tooltip("Yürüme klibinin adımlarına uyan hız, metre/saniye.")]
        public float walkSpeed = 1.2f;
        [Header("Savunma")]
        public AnimationClip guardLeft;
        public AnimationClip guardRight;
        public AnimationClip guardUp;
        public AnimationClip dodge;
        [Header("Darbe yeme")]
        public AnimationClip stagger;
        public AnimationClip daze;
        public AnimationClip knockOut;
        [Tooltip("Yığılma klibinde dizlerin yere değdiği saniye; zaten diz üstündeyse buradan başlar.")]
        public float knockOutKnees = 0.5f;
        [Header("Saldırı")]
        public Strike[] strikes = Array.Empty<Strike>();

        /// <summary>İstenen yöne en yakın vuruş. Hiç yoksa -1.</summary>
        public int StrikeFor(float side)
        {
            var best = -1;
            var bestGap = float.MaxValue;
            for (var i = 0; i < strikes.Length; i++)
            {
                var gap = Mathf.Abs(Mathf.DeltaAngle(strikes[i].side, side));
                if (gap >= bestGap) continue;
                best = i;
                bestGap = gap;
            }
            return best;
        }
    }
}
