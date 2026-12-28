using EnemyDefense.Domain;
using Gyroslash.Motion;
using Gyroslash.Phone;
using UnityEngine;

namespace Gyroslash.Round
{
    /// <summary>
    /// Dövüş sonuçlarını telefonun titreşim motoruna yollar. Karar vermez, RoundManager'ı dinler.
    /// Mesaj kaybolursa sadece o titreşim olmaz. Fare modunda ya da ayardan kapalıyken hiçbir şey yollanmaz.
    /// </summary>
    public sealed class PhoneHaptics : MonoBehaviour
    {
        private readonly HapticQueue _queue = new HapticQueue();
        private RoundManager _round;
        private PhoneReceiver _receiver;

        public static PhoneHaptics Ensure(GameObject host)
        {
            var existing = FindAnyObjectByType<PhoneHaptics>();
            if (existing != null) return existing;
            return host != null ? host.AddComponent<PhoneHaptics>() : null;
        }

        private void Start()
        {
            _receiver = FindAnyObjectByType<PhoneReceiver>();
            _round = FindAnyObjectByType<RoundManager>();
            if (_round == null) return;
            _round.SpecialHitTriggered += OnSpecialHit;
            _round.ResultApplied += OnResult;
            _round.ParryResolved += OnParry;
            _round.PlayerStruck += OnStruck;
        }

        private void OnDestroy()
        {
            if (_round == null) return;
            _round.SpecialHitTriggered -= OnSpecialHit;
            _round.ResultApplied -= OnResult;
            _round.ParryResolved -= OnParry;
            _round.PlayerStruck -= OnStruck;
        }

        private void OnSpecialHit(bool isPower, bool isGuardBreak) =>
            _queue.Add(isGuardBreak ? HapticKind.GuardBreak : HapticKind.PowerHit);

        private void OnResult(CombatResult result, int points, bool defeated)
        {
            if (defeated) _queue.Add(HapticKind.KnockOut);
            else if (result.Outcome == CombatOutcome.Hit) _queue.Add(HapticKind.Hit);
            else if (result.Outcome == CombatOutcome.Blocked) _queue.Add(HapticKind.Block);
        }

        private void OnParry(bool success, int points, bool defeated) =>
            _queue.Add(!success ? HapticKind.PlayerHit : defeated ? HapticKind.KnockOut : HapticKind.Parry);

        private void OnStruck(StrikeReport report)
        {
            if (report.Result == StrikeResult.Blocked) _queue.Add(HapticKind.Block);
            else if (report.Result == StrikeResult.GuardBroken) _queue.Add(HapticKind.GuardBreak);
        }

        // Karenin bütün olayları toplandıktan sonra, aynı kare içinde.
        private void LateUpdate()
        {
            var pattern = _queue.Take(Time.realtimeSinceStartupAsDouble * 1000.0);
            if (pattern != null && _receiver != null && GamePreferences.PhoneVibrationEnabled)
                _receiver.SendToPhone(pattern.ToJson());
        }
    }
}
