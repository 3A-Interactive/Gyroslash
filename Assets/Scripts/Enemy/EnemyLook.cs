using System.Collections.Generic;
using EnemyDefense.Combatants;
using Gyroslash.Round;
using UnityEngine;

namespace Gyroslash.Enemy
{
    /// <summary>Düşmanın tipine göre görünümü: zırh parçaları, kalkan, boy. Tipi EnemyCombatTelegraph söyler.</summary>
    [DefaultExecutionOrder(310)]
    public sealed class EnemyLook : MonoBehaviour
    {
        private const float BossScale = 1.12f;
        // Sıra: savaşçı, gladyatör, mızrakçı, hançerci, balyozcu.
        private static readonly int[] ArmorOf = { 1, 2, 3, 1, 3 };
        private static readonly float[] ScaleOf = { 1f, 1.03f, 1.04f, 0.95f, 1.12f };
        private static readonly bool[] HasShield = { true, true, false, false, false };

        public EnemyVisual enemyVisual;

        private readonly List<Material> _shieldMaterials = new List<Material>();
        private EnemyCombatTelegraph _telegraph;
        private Vector3 _bodyScale = Vector3.one;
        private Vector3 _shieldScale = Vector3.one;
        private Color _tint = Color.white;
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
            if (enemyVisual.animator != null) _bodyScale = enemyVisual.animator.transform.localScale;
            if (enemyVisual.shield != null)
            {
                _shieldScale = enemyVisual.shield.localScale;
                foreach (var r in enemyVisual.shield.GetComponentsInChildren<Renderer>(true))
                    if (r.material != null) _shieldMaterials.Add(r.material);
            }
            _telegraph.EnemyChanged += OnEnemyChanged;
        }

        private void OnDestroy()
        {
            if (_telegraph != null) _telegraph.EnemyChanged -= OnEnemyChanged;
            foreach (var material in _shieldMaterials)
                if (material != null) Destroy(material);
        }

        private void OnEnemyChanged(EnemyProfile profile)
        {
            var index = Mathf.Clamp(_telegraph.Kind, 1, ArmorOf.Length) - 1;
            var boss = _telegraph.BossRound;
            var armor = boss ? 3 : ArmorOf[index];
            var scale = ScaleOf[index] * (boss ? BossScale : 1f);

            if (enemyVisual.animator != null)
            {
                enemyVisual.animator.transform.localScale = _bodyScale * scale;
                foreach (var part in enemyVisual.animator.GetComponentsInChildren<Transform>(true))
                {
                    var n = part.name;
                    if (n.StartsWith("A1_") || n.StartsWith("A2_") || n.StartsWith("A3_"))
                        part.gameObject.SetActive(n[1] - '0' == armor);
                    else if (n == "Beard")
                        part.gameObject.SetActive(armor != 2); // kapalı miğferin içinde kalmasın
                }
            }
            ShowShield(HasShield[index], boss, armor);
        }

        private void ShowShield(bool visible, bool boss, int armor)
        {
            var shield = enemyVisual.shield;
            if (shield == null) return;
            shield.gameObject.SetActive(visible);
            // Savaşçı tahta, gladyatör mavi, patron kırmızı-krem kalkan taşır.
            var wanted = boss ? 1 : armor == 1 ? 0 : armor;
            for (var i = 0; i < 4; i++)
            {
                var variant = shield.Find($"ShieldVariant_{i}");
                if (variant != null) variant.gameObject.SetActive(i == wanted);
            }
            shield.localScale = _shieldScale * (boss ? 1.15f : armor == 1 ? 1f : 1.08f);
            _tint = boss ? new Color(1f, 0.86f, 0.52f) : armor == 1 ? Color.white : new Color(0.82f, 0.87f, 0.95f);
            _shownGuard = -1f;
        }

        /// <summary>Gard yarının altına inince kalkan kızarmaya başlar: göstergeye bakmadan da anlaşılsın.</summary>
        private void LateUpdate()
        {
            var guard = _telegraph.Guard.IsBroken ? 0f : _telegraph.Guard.Fraction;
            if (Mathf.Abs(guard - _shownGuard) < 0.01f) return;
            _shownGuard = guard;
            var color = Color.Lerp(_tint, new Color(1f, 0.22f, 0.10f), Mathf.Clamp01(1f - guard * 2f) * 0.85f);
            foreach (var material in _shieldMaterials)
            {
                if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
                if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            }
        }
    }
}
