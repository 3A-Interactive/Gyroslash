using System;
using EnemyDefense.Domain;
using Gyroslash.Combat;
using Gyroslash.Phone;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Gyroslash.Round
{
    public enum QteKind
    {
        /// <summary>Düşmanın saldırısı; süresini EnemyCombatTelegraph yönetir.</summary>
        Attack,
        /// <summary>Canı biten düşmana ardı ardına kesikler.</summary>
        Finisher,
        /// <summary>Canı biten oyuncunun son şansı.</summary>
        LastStand
    }

    /// <summary>
    /// Ekrandaki "şu yöne kes" komutu. Aynı anda tek ok açıktır; savuruşu o oka göre değerlendirir ve sonucu duyurur.
    /// Kurallar Qte.cs'te. Ok ya da ok dizisi sürerken kılıcın teması sayılmaz: başka yöne savurmak "isabet" olmasın.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public sealed class QteRunner : MonoBehaviour
    {
        // Kare takılırsa ok görünmeden kaçmasın.
        private const float LongestStep = 0.1f;

        private readonly QteJudge _judge = new QteJudge();
        private QteSequence _sequence;
        private AttackDetector _detector;
        private EnemyDefenseLink _defense;
        private PhoneReceiver _receiver;
        private float _attackProgress;

        public bool IsOpen => _judge.IsOpen;
        public QteKind Kind { get; private set; }
        /// <summary>Kesilecek yön: 0 sağa, 90 yukarı, 180 sola.</summary>
        public float Angle => _judge.Angle;
        public string Label { get; private set; } = string.Empty;
        /// <summary>Okun geçen süresi, 0-1.</summary>
        public float Progress => _sequence != null ? _sequence.Progress : _attackProgress;
        /// <summary>Bitiriş ya da son şans sürüyor; oklar arasındaki boşlukta da true.</summary>
        public bool IsSequenceRunning => _sequence != null;
        /// <summary>Kaçıncı ok, 1'den başlar.</summary>
        public int Number { get; private set; }
        /// <summary>Dizideki ok sayısı; tek okta 1.</summary>
        public int Count { get; private set; } = 1;
        public bool UsesMouse => _receiver == null || !_receiver.HasRealPhone;

        public event Action Opened;
        /// <summary>Ok tuttu: tür, savuruşun yönü, savuruşun numarası.</summary>
        public event Action<QteKind, float, long> Cut;
        /// <summary>Ok açıkken yanlış yöne savruldu, ok yandı. Dizide hemen ardından Missed de gelir.</summary>
        public event Action<QteKind> WrongWay;
        /// <summary>Dizideki bir ok kaçtı.</summary>
        public event Action<QteKind> Missed;
        /// <summary>Dizi bitti: tür, tutan ok, hepsi tuttu mu.</summary>
        public event Action<QteKind, int, bool> SequenceEnded;

        public static QteRunner Ensure(GameObject host)
        {
            var existing = FindAnyObjectByType<QteRunner>();
            return existing != null ? existing : host.AddComponent<QteRunner>();
        }

        private void Start()
        {
            _receiver = FindAnyObjectByType<PhoneReceiver>();
            _defense = FindAnyObjectByType<EnemyDefenseLink>();
            _detector = FindAnyObjectByType<AttackDetector>();
            if (_detector != null) _detector.AttackEmitted += OnSwing;
        }

        private void OnDestroy()
        {
            if (_detector != null) _detector.AttackEmitted -= OnSwing;
        }

        /// <summary>Düşman saldırıyor: oku açar. Dizinin kaçıncı vuruşu olduğu ekranda görünür.</summary>
        public void OpenAttack(int direction, int number, int count)
        {
            if (_sequence != null) return;
            Kind = QteKind.Attack;
            _attackProgress = 0f;
            Show(direction, number, count);
        }

        public void SetAttackProgress(float progress) => _attackProgress = Mathf.Clamp01(progress);

        public void CloseAttack()
        {
            if (_sequence == null) _judge.Close();
            IgnoreContacts();
        }

        public void BeginFinisher(bool boss, float timeScale) =>
            Begin(QteKind.Finisher, QtePlan.Finisher(boss, timeScale, UsesMouse, Roll));

        /// <param name="earlier">Bu dövüşte daha önce kaç kez ayağa kalktı.</param>
        public void BeginLastStand(int earlier, float timeScale) =>
            Begin(QteKind.LastStand, QtePlan.LastStand(earlier, timeScale, UsesMouse, Roll));

        public void StopAll()
        {
            _sequence = null;
            _judge.Close();
            IgnoreContacts();
        }

        private void Begin(QteKind kind, QteSequence sequence)
        {
            _judge.Close();
            Kind = kind;
            Number = 0;
            Count = sequence.Count;
            _sequence = sequence;
            IgnoreContacts();
        }

        private void Update()
        {
            if (_sequence == null) return;
            switch (_sequence.Step(Mathf.Min(Time.deltaTime, LongestStep)))
            {
                case QteStep.Opened:
                    Show(_sequence.Direction, _sequence.Index + 1, _sequence.Count);
                    break;
                case QteStep.Missed:
                    _judge.Close();
                    Missed?.Invoke(Kind);
                    break;
                case QteStep.Ended:
                    var ended = _sequence;
                    StopAll();
                    SequenceEnded?.Invoke(Kind, ended.Hits, ended.AllHit);
                    break;
            }
        }

        private void Show(int direction, int number, int count)
        {
            Number = number;
            Count = count;
            Label = QteDirections.LabelOf(direction);
            _judge.Open(QteDirections.AngleOf(direction), Time.time);
            IgnoreContacts();
            Opened?.Invoke();
        }

        private void OnSwing(AttackEvent e)
        {
            if (e.Phase == AttackPhase.Cancelled)
            {
                _judge.OnCancelled(e.AttackId);
                return;
            }
            switch (_judge.OnSwing(e.AttackId, e.SwingAngle, e.Speed, e.Confidence, Time.time, e.Phase == AttackPhase.Ended))
            {
                case QteVerdict.None:
                    return;
                case QteVerdict.Wrong:
                    var inSequence = _sequence != null;
                    _sequence?.Miss();
                    IgnoreContacts();
                    WrongWay?.Invoke(Kind);
                    if (inSequence) Missed?.Invoke(Kind);
                    return;
            }
            _sequence?.Cut();
            IgnoreContacts();
            Cut?.Invoke(Kind, e.SwingAngle, e.AttackId);
        }

        private void IgnoreContacts()
        {
            if (_defense != null) _defense.IgnoreContacts = _judge.IsOpen || _sequence != null;
        }

        private static float Roll() => Random.Range(0f, 0.9999f);
    }
}
