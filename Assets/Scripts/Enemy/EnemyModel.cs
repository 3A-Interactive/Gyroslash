using UnityEngine;

namespace Gyroslash.Enemy
{
    /// <summary>Tek bir düşman modeli: iskeleti, hareketleri ve silahı. EnemyVisual sahnedekilerden birini açar.</summary>
    public sealed class EnemyModel : MonoBehaviour
    {
        [Tooltip("1 Savaşçı, 2 Gladyatör, 3 Mızrakçı, 4 Hançerci, 5 Balyozcu.")]
        public int kind = 1;
        public Animator animator;
        public EnemyMoveSet moves;
        [Tooltip("Oyuncunun savuruşunu karşılayan şey: kalkan, yoksa silahın gövdesi. Kıvılcım burada çıkar.")]
        public Transform guard;
        [Tooltip("Silahın vuran ucu; saldırı parıltısı burada yanar.")]
        public Transform weaponTip;
        [Tooltip("Yalnızca patronda görünen parçalar.")]
        public GameObject[] bossOnly = System.Array.Empty<GameObject>();
        [Tooltip("Patronda gizlenen parçalar.")]
        public GameObject[] normalOnly = System.Array.Empty<GameObject>();
    }
}
