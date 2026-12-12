using Gyroslash.Combat;
using UnityEngine;

namespace Gyroslash.Phone
{
    /// <summary>
    /// Ekranın sol üstünde telefon bağlantısını gösterir: bağlı mı, kaç Hz, kayıp, gecikme, açılar.
    /// Gecikme sorunlarını anında görürsün; sunumda da havalı durur. F1 ile aç/kapa.
    /// OnGUI kullanır, sahnede Canvas gerekmez.
    /// </summary>
    public class PhoneDebugHud : MonoBehaviour
    {
        public PhoneReceiver receiver;
        public SwordController sword;
        public bool visible = true;

        [Tooltip("Boşsa sahnede otomatik bulunur. F2 ile açılıp kapanır (sunumda yedek giriş).")]
        public FakePhone fakePhone;

        [Tooltip("Boşsa sahnede otomatik bulunur.")]
        public AttackDetector detector;

        [Tooltip("Boşsa sahnede otomatik bulunur.")]
        public EnemyDefenseLink defense;

        private GUIStyle _style;

        private void Start()
        {
            if (fakePhone == null)
                fakePhone = FindAnyObjectByType<FakePhone>(FindObjectsInactive.Include);
            if (detector == null)
                detector = FindAnyObjectByType<AttackDetector>();
            if (defense == null)
                defense = FindAnyObjectByType<EnemyDefenseLink>();
        }

        private void Update()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.f1Key.wasPressedThisFrame)
                visible = !visible;

            if (kb != null && kb.f2Key.wasPressedThisFrame)
            {
                if (fakePhone == null)
                    fakePhone = FindAnyObjectByType<FakePhone>(FindObjectsInactive.Include);
                if (fakePhone != null)
                    fakePhone.enabled = !fakePhone.enabled;
            }
        }

        private void OnGUI()
        {
            if (!visible || receiver == null)
                return;

            if (_style == null)
            {
                _style = new GUIStyle(GUI.skin.box)
                {
                    alignment = TextAnchor.UpperLeft,
                    fontSize = 14,
                    richText = true,
                    padding = new RectOffset(10, 10, 8, 8),
                };
            }

            var status = receiver.IsConnected ? "<color=#5f5>BAĞLI</color>" : "<color=#f55>BAĞLI DEĞİL</color>";
            var age = double.IsInfinity(receiver.LastPacketAgeMs) ? "-" : $"{receiver.LastPacketAgeMs:0} ms";
            var text =
                $"Telefon: {status}  ({receiver.DeviceName})\n" +
                $"Paket: {receiver.PacketsPerSecond} Hz   Kayıp: %{receiver.LossPercent:0.0}\n" +
                $"Son paket: {age} önce\n";

            if (sword != null)
            {
                var e = sword.SwordRotation.eulerAngles;
                var w = sword.AngularVelocity.magnitude;
                text += $"Kılıç: pitch {Wrap(e.x):0}°  yaw {Wrap(e.y):0}°  roll {Wrap(e.z):0}°\n" +
                        $"Açısal hız: {w:0.0} rad/s\n";
            }
            if (detector != null)
            {
                var state = detector.IsAttacking ? $"<color=#fd5>SALDIRI #{detector.CurrentAttackId}</color>" : "bekliyor";
                text += $"Uç hızı: {detector.CurrentTipSpeed:0.0}   {state}\n";
                var e = detector.LastEvent;
                if (e != null)
                    text += $"Son: #{e.AttackId} {e.Phase}  geliş {e.IncomingAngle:0}°  hız {e.Speed:0.00}  güven {e.Confidence:0.00}\n";
            }
            if (defense != null && defense.Fsm != null)
            {
                var r = defense.LastResult;
                text += $"Düşman: {defense.Fsm.CurrentState}   Son sonuç: {(r != null ? $"#{r.AttackId} {r.Outcome}" : "-")}\n";
                if (defense.AdaptiveStrategy != null)
                {
                    var ai = defense.AdaptiveStrategy;
                    var beklenen = ai.AnticipatedSector.HasValue ? $"{ai.AnticipatedSector.Value} ({ai.AnticipatedAction})" : "yok";
                    var kilit = ai.LockedSector.HasValue ? $"<color=#f66>KİLİTLİ: {ai.LockedSector.Value}</color>" : "yok";
                    text += $"AI Tahmin: {beklenen}   Kilit: {kilit}   Hazırlıklı: {(ai.LastWasPrepared ? "EVET" : "hayır")}\n";
                }
            }

            var fakeOn = fakePhone != null && fakePhone.enabled;
            text += $"FakePhone (fare): {(fakeOn ? "AÇIK" : "kapalı")}\n";
            text += "R: ortala   Sol tık: savur   F1: gizle   F2: FakePhone aç/kapa";

            var lines = text.Split('\n').Length;
            GUI.Box(new Rect(10, 10, 540, 18 * lines + 20), text, _style);
        }

        private static float Wrap(float deg) => deg > 180f ? deg - 360f : deg;
    }
}
