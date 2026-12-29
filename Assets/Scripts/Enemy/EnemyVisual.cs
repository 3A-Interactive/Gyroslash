using System;
using EnemyDefense.Domain;
using EnemyDefense.FSM;
using Gyroslash.Combat;
using Gyroslash.Motion;
using UnityEngine;

namespace Gyroslash.Enemy
{
    /// <summary>
    /// Düşmanın görseli: hangi model sahnede, o an hangi hareketi yapıyor. Karar VERMEZ.
    /// Saldırı, sendeleme ve düşmeyi EnemyPose her karede buradan ister (Attack, Stagger, Daze, KnockOut); istenmediği
    /// karede düşman kendiliğinden bekler, yürür ya da Atakan'ın FSM'i ne diyorsa onu yapar (gard, kaçınma).
    ///
    /// Yönler düşmanın KENDİ gövdesine göre (DefenseMapping öyle): düşmanın solu, oyuncunun ekranında sağdır.
    /// </summary>
    [DefaultExecutionOrder(340)] // EnemyPose isteğini aynı karede vermiş olsun
    public class EnemyVisual : MonoBehaviour
    {
        private const float DodgeDistance = 0.35f;
        private const float WalkingSpeed = 0.15f;
        private const float HintTime = 0.045f;      // gard klibinin kalkış ortası

        public EnemyDefenseLink defense;

        /// <summary>Yeni model sahneye çıktı.</summary>
        public event Action<EnemyModel> ModelChanged;

        public EnemyModel Model { get; private set; }
        public Animator animator => Model != null ? Model.animator : null;
        /// <summary>Savuruşu karşılayan şey: kalkan, kalkansızda silah.</summary>
        public Transform shield => Model != null ? Model.guard : null;

        private EnemyModel[] _models;
        private EnemyMotion _motion;
        private AnimationClip _clip;
        private float _clipTime, _fade;
        private bool _asked;
        private float _idleTime, _walkTime, _dodge, _dodgeSide = 1f;
        private float _heldSince = -1f;
        private AnimationClip _held;
        private Vector3 _lastRoot;
        private (EnemyModel model, bool boss, float scale) _look;
        private bool _down;
        private Vector3[] _homes, _scales;

        private void Awake() => Prepare();

        private void Prepare()
        {
            if (_models != null) return;
            _models = GetComponentsInChildren<EnemyModel>(true);
            _homes = new Vector3[_models.Length];
            _scales = new Vector3[_models.Length];
            for (var i = 0; i < _models.Length; i++)
            {
                _homes[i] = _models[i].transform.localPosition;
                _scales[i] = _models[i].transform.localScale;
                _models[i].gameObject.SetActive(false);
            }
            if (_models.Length > 0) Show(_models[0].kind, false, 1f);
        }

        private void Start()
        {
            if (!SceneRef.Require(this, defense, nameof(defense))) return;
            defense.CombatResolved += OnResult;
            _lastRoot = transform.position;
        }

        private void OnDestroy()
        {
            if (defense != null) defense.CombatResolved -= OnResult;
            _motion?.Dispose();
        }

        /// <summary>Bu tipin modelini aç, ötekileri kapat.</summary>
        public void Show(int kind, bool boss, float scale)
        {
            Prepare();
            var next = Array.Find(_models, m => m.kind == kind);
            if (next == null) next = _models.Length > 0 ? _models[0] : null;
            if (next == null) return;
            // Aynı düşman ikinci kez istenirse duruşu sıçramasın; yalnızca yere serilmişse baştan kalkar.
            var look = (next, boss, scale);
            if (look.Equals(_look) && !_down) return;
            _look = look;
            _down = false;
            var index = Array.IndexOf(_models, next);
            next.transform.localScale = _scales[index] * scale;
            foreach (var part in next.bossOnly)
                if (part != null) part.SetActive(boss);
            foreach (var part in next.normalOnly)
                if (part != null) part.SetActive(!boss);
            if (next != Model)
            {
                _motion?.Dispose();
                if (Model != null) Model.gameObject.SetActive(false);
                Model = next;
                Model.gameObject.SetActive(true);
                _motion = new EnemyMotion(Model);
            }
            _motion.Reset();
            _held = null;
            _dodge = 0f;
            ModelChanged?.Invoke(Model);
        }

        /// <summary>
        /// Saldırı, her karede: hazırlık başlayalı time saniye oldu, silah time == windup olduğunda oyuncuya ulaşır.
        /// </summary>
        public void Attack(float side, float time, float windup)
        {
            if (Model == null) return;
            var index = Model.moves.StrikeFor(side);
            if (index < 0) return;
            var strike = Model.moves.strikes[index];
            Ask(strike.clip, StrikeTiming.ClipTime(time, windup, strike.raised, strike.release, strike.contact), 0.12f);
        }

        /// <summary>Dengesi bozuldu, gardı açık. Süre bitince toparlanmış olur.</summary>
        public void Stagger(float time, float duration)
        {
            if (Model == null || Model.moves.stagger == null) return;
            var clip = Model.moves.stagger;
            Ask(clip, clip.length * Mathf.Clamp01(time / Mathf.Max(0.01f, duration)), 0.08f);
        }

        /// <summary>Yenildi ama düşmedi: diz üstünde, son darbeleri yiyor.</summary>
        public void Daze(float time)
        {
            if (Model != null) Ask(Model.moves.daze, time, 0.25f);
        }

        /// <summary>Yere yığılma. fromKnees: Daze'den geliyor, önce ayağa kalkmasın.</summary>
        public void KnockOut(float time, bool fromKnees)
        {
            _down = true;
            if (Model != null) Ask(Model.moves.knockOut, time + (fromKnees ? Model.moves.knockOutKnees : 0f), 0.12f);
        }

        /// <summary>Darbe yedi. angle: oyuncunun kılıcının ekranda gittiği yön (0 sağ, 90 yukarı), power 0-1.</summary>
        public void React(float angle, float power)
        {
            var radians = angle * Mathf.Deg2Rad;
            // Dikey kesiş geriye, yatay kesiş kılıcın gittiği yana savurur.
            _motion?.Flinch(-transform.right * Mathf.Cos(radians) - transform.forward * 0.7f, power);
        }

        private void Ask(AnimationClip clip, float time, float fade)
        {
            if (clip == null) return;
            _asked = true;
            _clip = clip;
            _clipTime = time;
            _fade = fade;
        }

        private void OnResult(CombatResult result)
        {
            var attack = defense.detector != null ? defense.detector.LastEvent : null;
            if (attack == null) return;
            if (result.Outcome == CombatOutcome.Hit) React(attack.SwingAngle, attack.Speed);
            else if (result.Outcome == CombatOutcome.Blocked) React(attack.SwingAngle, 0f);
        }

        private void LateUpdate()
        {
            if (Model == null) return;
            var dt = Time.deltaTime;
            var moved = Vector3.ProjectOnPlane(transform.position - _lastRoot, Vector3.up).magnitude;
            _lastRoot = transform.position;
            if (moved > 0.5f) moved = 0f;       // yerine ışınlandı, adım sayma
            var speed = dt > 0f ? moved / dt : 0f;

            var state = defense != null && defense.Fsm != null ? defense.Fsm.CurrentState : DefenseState.Observing;
            var dodging = !_asked && state == DefenseState.Dodging;
            if (dodging && _dodge < 0.01f) _dodgeSide = UnityEngine.Random.value < 0.5f ? -1f : 1f;
            // Kaçınma bitince vurulabilir, o yüzden gövde de çabuk dönsün.
            _dodge = Mathf.MoveTowards(_dodge, dodging ? 1f : 0f, (dodging ? 12f : 9f) * dt);

            if (!_asked) ChooseOwn(state, speed, moved, dt);
            else _held = null;
            _asked = false;

            var eased = _dodge * _dodge * (3f - 2f * _dodge);
            Model.transform.localPosition = _homes[Array.IndexOf(_models, Model)] +
                                            new Vector3(_dodgeSide, 0f, -1f) * (DodgeDistance * eased);
            _motion.Show(_clip, _clipTime, _fade);
            _motion.Apply(dt);
        }

        private AnimationClip GuardClip(DefenseAction action) =>
            action == DefenseAction.GuardLeft ? Model.moves.guardLeft
            : action == DefenseAction.GuardRight ? Model.moves.guardRight : Model.moves.guardUp;

        private void ChooseOwn(DefenseState state, float speed, float moved, float dt)
        {
            var moves = Model.moves;
            var command = defense != null && defense.Fsm != null ? defense.Fsm.ActiveCommand : null;
            AnimationClip hold = null;
            if (state == DefenseState.Dodging) hold = moves.dodge;
            else if (command != null && command.Action != DefenseAction.Dodge &&
                     (state == DefenseState.Reacting || state == DefenseState.Guarding))
                hold = GuardClip(command.Action);

            if (hold != null)
            {
                if (_held != hold) _heldSince = Time.time;
                _held = hold;
                _clip = hold;
                _clipTime = Time.time - _heldSince;
                _fade = 0.05f;      // savuruş yoldayken kalkmalı
                return;
            }
            _held = null;

            if (speed > WalkingSpeed && moves.walk != null)
            {
                _walkTime += moved / Mathf.Max(0.1f, moves.walkSpeed);
                _clip = moves.walk;
                _clipTime = _walkTime;
                _fade = 0.2f;
                return;
            }
            // Nereyi koruyacağını sezdiren küçük hareket: kalkan o yana yarı kalkar.
            var expected = state == DefenseState.Observing && defense != null && defense.AdaptiveStrategy != null
                ? defense.AdaptiveStrategy.AnticipatedAction : null;
            if (expected.HasValue && expected.Value != DefenseAction.Dodge)
            {
                _clip = GuardClip(expected.Value);
                _clipTime = HintTime;
                _fade = 0.18f;
                if (_clip != null) return;
            }

            _idleTime += dt;
            _clip = moves.idle;
            _clipTime = _idleTime;
            _fade = 0.22f;
        }
    }
}
