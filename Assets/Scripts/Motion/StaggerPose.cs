using UnityEngine;

namespace Gyroslash.Motion
{
    /// <summary>
    /// Sersemleyen düşmanın gövdesi. Önce küçük bir irkilme, sonra oyuncuya doğru yığılma, en sonda toparlanma.
    /// Açık gard ödül vuruşlarının anıdır: gövde kılıcın menzilinden ÇIKMAMALI, aksine yaklaşmalı.
    /// Çarpışma alanı yerinde durduğu için geri kaçan gövdede hasar sayılır ama kılıç havayı keser.
    /// </summary>
    public readonly struct StaggerPose
    {
        public const float JoltSeconds = 0.22f;
        public const float JoltBack = 0.05f;
        public const float SlumpForward = 0.04f;
        public const float SlumpLean = 11f;
        public const float RecoverSeconds = 0.5f;
        private const float SwayDegrees = 4f;

        /// <summary>Oyuncuya doğru kayma, metre.</summary>
        public readonly float Forward;
        /// <summary>Öne eğilme, derece.</summary>
        public readonly float Lean;
        /// <summary>Yana sallanma, derece.</summary>
        public readonly float Sway;
        /// <summary>Kolların açılıp düşme oranı, 0-1.</summary>
        public readonly float Open;

        private StaggerPose(float forward, float lean, float sway, float open)
        {
            Forward = forward;
            Lean = lean;
            Sway = sway;
            Open = open;
        }

        public static StaggerPose Evaluate(float elapsed, float duration)
        {
            var t = Mathf.Clamp(elapsed, 0f, duration);
            var jolt = t < JoltSeconds ? Mathf.Sin(t / JoltSeconds * Mathf.PI) : 0f;
            var slump = Smooth(t / JoltSeconds) * Smooth((duration - t) / RecoverSeconds);
            return new StaggerPose(
                SlumpForward * slump - JoltBack * jolt,
                SlumpLean * slump,
                Mathf.Sin(t * 5f) * SwayDegrees * slump,
                slump);
        }

        private static float Smooth(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }
    }
}
