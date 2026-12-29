using System.Collections.Generic;
using EnemyDefense.Combatants;
using Gyroslash.Round;
using UnityEngine;

namespace Gyroslash.Enemy
{
    /// <summary>Sahneye hangi düşmanın çıkacağını ve boyunu EnemyVisual'a söyler. Tipi EnemyCombatTelegraph bilir.</summary>
    [DefaultExecutionOrder(310)]
    public sealed class EnemyLook : MonoBehaviour
    {
        private const float BossScale = 1.12f;
        private static readonly Color Worn = new Color(1f, 0.22f, 0.10f);

        public EnemyVisual enemyVisual;

        private readonly List<Material> _guardMaterials = new List<Material>();
        private readonly HashSet<Material> _owned = new HashSet<Material>();
        private EnemyCombatTelegraph _telegraph;
        private float _shownGuard = -1f;

        public static EnemyLook Ensure(GameObject host)
        {
            var existing = FindAnyObjectByType<EnemyLook>();
            return existing != null ? existing : host.AddComponent<EnemyLook>();
        }

        private void Awake()
        {
            if (enemyVisual == null) enemyVisual = FindAnyObjectByType<EnemyVisual>();
            _telegraph = FindAnyObjectByType<EnemyCombatTelegraph>();
            if (enemyVisual == null || _telegraph == null)
            {
                enabled = false;
                return;
            }
            _telegraph.EnemyChanged += OnEnemyChanged;
        }

        private void OnDestroy()
        {
            if (_telegraph != null) _telegraph.EnemyChanged -= OnEnemyChanged;
            foreach (var material in _owned)
                if (material != null) Destroy(material);
        }

        private void OnEnemyChanged(EnemyProfile profile)
        {
            enemyVisual.Show(_telegraph.Kind, _telegraph.BossRound, _telegraph.BossRound ? BossScale : 1f);
            _guardMaterials.Clear();
            _shownGuard = -1f;
            if (enemyVisual.shield == null) return;
            foreach (var r in enemyVisual.shield.GetComponentsInChildren<Renderer>())
            {
                _guardMaterials.Add(r.material);    // renderer kopyayı bir kez üretir, sonra hep onu verir
                _owned.Add(r.material);
            }
        }

        /// <summary>Gard yarının altına inince kalkan kızarmaya başlar: göstergeye bakmadan da anlaşılsın.</summary>
        private void LateUpdate()
        {
            var guard = _telegraph.Guard.IsBroken ? 0f : _telegraph.Guard.Fraction;
            if (Mathf.Abs(guard - _shownGuard) < 0.01f) return;
            _shownGuard = guard;
            var color = Color.Lerp(Color.white, Worn, Mathf.Clamp01(1f - guard * 2f) * 0.85f);
            foreach (var material in _guardMaterials) material.SetColor("_BaseColor", color);
        }
    }
}
