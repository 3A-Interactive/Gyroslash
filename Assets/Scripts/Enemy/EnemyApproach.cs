using Gyroslash.Combat;
using Gyroslash.Round;
using UnityEngine;

namespace Gyroslash.Enemy
{
    /// <summary>
    /// Yeni düşman birkaç metre öteden yürüyerek gelir ve sahnedeki yerinde durur; kılıcın menzili o yere göre ayarlıdır.
    /// Dövüşün ilk düşmanı kamera arenaya inerken yürür, dövüş başlayınca yerindedir. Oyuncu yürümez. Yalnızca kök nesneyi taşır, adımları görüntü tarafı atar.
    /// </summary>
    public sealed class EnemyApproach : MonoBehaviour
    {
        private const float StartDistance = 3f;
        private const float WalkSpeed = 1.7f;

        private RoundManager _round;
        private EnemyCombatTelegraph _telegraph;
        private Transform _enemy;
        private Vector3 _home;
        private Vector3 _away;
        private float _left;

        /// <summary>Düşman yerinde, vurabilir ve vurulabilir.</summary>
        public bool InPlace => _left <= 0f;

        public static EnemyApproach Ensure(GameObject host)
        {
            var existing = FindAnyObjectByType<EnemyApproach>();
            return existing != null ? existing : host.AddComponent<EnemyApproach>();
        }

        private void Awake()
        {
            _round = FindAnyObjectByType<RoundManager>();
            _telegraph = FindAnyObjectByType<EnemyCombatTelegraph>();
            var target = FindAnyObjectByType<SwordTarget>();
            if (target == null || _telegraph == null)
            {
                enabled = false;
                return;
            }
            _enemy = target.transform;
            _home = _enemy.position;
            _away = Vector3.ProjectOnPlane(-_enemy.forward, Vector3.up).normalized;
            _telegraph.EnemyChanged += OnEnemyChanged;
        }

        private void OnDestroy()
        {
            if (_telegraph != null) _telegraph.EnemyChanged -= OnEnemyChanged;
        }

        private void OnEnemyChanged(EnemyDefense.Combatants.EnemyProfile profile)
        {
            _left = StartDistance;
            Place();
        }

        private void Update()
        {
            if (InPlace) return;
            _left = Mathf.Max(0f, _left - WalkSpeed * Time.deltaTime);
            Place();
        }

        private void Place() => _enemy.position = _home + _away * _left;
    }
}
