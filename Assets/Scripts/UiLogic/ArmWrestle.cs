using UnityEngine;

namespace Gyroslash.UiLogic
{
    /// <summary>
    /// Handaki bilek güreşi. Rakip ara ara yüklenir: o sırada itmek yorar ve az işe yarar. Doğru oyun, yüklenirken
    /// dinlenip gevşeyince bastırmak. Ekranı ve girdiyi bilmez.
    /// </summary>
    public sealed class ArmWrestle
    {
        private const float CalmSeconds = 2f;
        private const float SurgeSeconds = 1.3f;
        private const float WarnSeconds = 0.45f;
        private const float RecoveredStamina = 0.4f;

        private readonly float _strength;
        private float _time;

        /// <param name="strength">Rakibin gücü; 1 normal.</param>
        public ArmWrestle(float strength) => _strength = strength;

        /// <summary>-1: rakip kazandı, 0: başlangıç, 1: oyuncu kazandı.</summary>
        public float Position { get; private set; }
        public float Stamina { get; private set; } = 1f;
        /// <summary>Nefesi biten oyuncu biraz toparlanana kadar itemez.</summary>
        public bool Exhausted { get; private set; }
        public bool Finished => Mathf.Abs(Position) >= 1f;
        public bool Won => Position >= 1f;
        public bool Surging => Phase >= CalmSeconds;
        /// <summary>Yüklenmeden hemen önce; ekran uyarsın.</summary>
        public bool AboutToSurge => !Surging && Phase >= CalmSeconds - WarnSeconds;

        private float Phase => Mathf.Repeat(_time, CalmSeconds + SurgeSeconds);

        /// <param name="push">Oyuncunun itişi, 0-1.</param>
        public void Step(float push, float dt)
        {
            if (Finished) return;
            _time += dt;
            push = Exhausted ? 0f : Mathf.Clamp01(push);

            var cost = Surging ? 0.75f : 0.36f;
            Stamina = Mathf.Clamp01(Stamina + (0.42f * (1f - push) - cost * push) * dt);
            if (Stamina <= 0f) Exhausted = true;
            else if (Stamina >= RecoveredStamina) Exhausted = false;

            var mine = push * (Surging ? 0.14f : 0.50f);
            var theirs = (Surging ? 0.24f : 0.13f) * _strength;
            Position = Mathf.Clamp(Position + (mine - theirs) * dt, -1f, 1f);
        }
    }
}
