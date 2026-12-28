using System;
using UnityEngine;

namespace Gyroslash.Motion
{
    [Serializable]
    public sealed class FightSpaceSettings
    {
        [Tooltip("Düşmanın oyuncuya yaklaşıp durduğu uzaklık, metre. Kılıcın menzili buna göre ayarlı; oyuncu da daha fazla yaklaşamaz.")]
        public float standDistance = 1.6f;
        public float playerForward = 1.9f;
        public float playerBack = 1.4f;
        [Tooltip("Düşmanın etrafında dönme hızı, m/s.")]
        public float playerStrafe = 1.5f;
        public float playerAcceleration = 12f;
        [Tooltip("Düşmanın takip hızı. Oyuncunun geri çekilmesinden hızlı olmalı, yoksa kaçan oyuncuya hiç yetişemez.")]
        public float enemyWalk = 1.7f;
        [Tooltip("Oyuncu uzaktayken takip hızı.")]
        public float enemyRun = 2.6f;
        public float enemyAcceleration = 7f;
        public float enemyTurnDegrees = 260f;
        public float playerRadius = 5.7f;
        public float enemyRadius = 6.0f;
    }

    /// <summary>
    /// Dövüşte kim nerede: oyuncu düşmana kilitli yürür, düşman takip eder. Yalnızca hesap; sahneye PlayerMovement yazar.
    /// Joystick'e dokunulmazsa hiçbir şey kıpırdamaz, dövüş sabit duruştaki gibi kalır.
    /// </summary>
    public sealed class FightSpace
    {
        private const float RunFrom = 1.2f;   // durma uzaklığının bu kadar ötesinde koşar
        private const float FollowSlack = 0.03f;

        public FightSpaceSettings Settings;
        public Vector3 Center;

        public Vector3 Player { get; private set; }
        public Vector3 Enemy { get; private set; }
        /// <summary>Düşmanın baktığı yön, yatay.</summary>
        public Vector3 EnemyFacing { get; private set; } = Vector3.back;
        /// <summary>Oyuncunun hızı, bakışına göre: x sağa, y düşmana doğru (m/s).</summary>
        public Vector2 PlayerVelocity { get; private set; }
        /// <summary>Düşmanın oyuncuya doğru yürüme hızı (m/s).</summary>
        public float EnemySpeed { get; private set; }

        public float Distance => Flat(Enemy - Player).magnitude;
        /// <summary>Oyuncudan düşmana yatay yön.</summary>
        public Vector3 PlayerFacing => Direction(Enemy - Player, Vector3.forward);

        public FightSpace(FightSpaceSettings settings) => Settings = settings;

        public void Place(Vector3 player, Vector3 enemy)
        {
            Player = player;
            Enemy = enemy;
            EnemyFacing = Direction(player - enemy, Vector3.back);
            PlayerVelocity = Vector2.zero;
            EnemySpeed = 0f;
        }

        /// <param name="stick">x sağ, y ileri; en fazla 1 uzunlukta.</param>
        /// <param name="enemyHolds">Düşman olduğu yere ve yöne bağlandı mı? (vururken, sersemken, yerdeyken)</param>
        public void Step(Vector2 stick, bool enemyHolds, float dt)
        {
            if (dt <= 0f) return;
            stick = Vector2.ClampMagnitude(stick, 1f);
            var wanted = new Vector2(
                stick.x * Settings.playerStrafe,
                stick.y * (stick.y > 0f ? Settings.playerForward : Settings.playerBack));
            PlayerVelocity = Vector2.MoveTowards(PlayerVelocity, wanted, Settings.playerAcceleration * dt);

            MovePlayer(dt);
            MoveEnemy(enemyHolds, dt);
        }

        private void MovePlayer(float dt)
        {
            if (PlayerVelocity == Vector2.zero) return;
            var before = Player;
            var distance = Mathf.Max(0.01f, Distance);
            // Yana yürümek düşmanın etrafında yay çizer: mesafe değişmez.
            var turn = Quaternion.AngleAxis(-PlayerVelocity.x * dt / distance * Mathf.Rad2Deg, Vector3.up);
            var away = turn * -PlayerFacing;
            // Zaten yakınsa (düşman üstüne geldiyse) geri itme, sadece daha fazla yaklaştırma.
            var nearest = Mathf.Min(distance, Settings.standDistance);
            var radius = Mathf.Max(nearest, distance - PlayerVelocity.y * dt);
            var target = Flat(Enemy) + away * radius;
            Player = Within(new Vector3(target.x, Player.y, target.z), Settings.playerRadius);

            // Duvar oyuncuyu düşmanın içine itmesin.
            if (Distance < nearest - 0.001f)
            {
                Player = before;
                PlayerVelocity = Vector2.zero;
            }
        }

        private void MoveEnemy(bool holds, float dt)
        {
            if (holds)
            {
                EnemySpeed = 0f;
                return;
            }

            var toPlayer = Direction(Player - Enemy, EnemyFacing);
            EnemyFacing = Vector3.RotateTowards(EnemyFacing, toPlayer, Settings.enemyTurnDegrees * Mathf.Deg2Rad * dt, 0f);

            var gap = Distance - Settings.standDistance;
            var wanted = gap <= (EnemySpeed > 0f ? 0.001f : FollowSlack)
                ? 0f
                : Mathf.Lerp(Settings.enemyWalk, Settings.enemyRun, gap / RunFrom);
            EnemySpeed = wanted <= 0f ? 0f : Mathf.MoveTowards(EnemySpeed, wanted, Settings.enemyAcceleration * dt);
            if (EnemySpeed <= 0f) return;
            Enemy = Within(Enemy + toPlayer * Mathf.Min(EnemySpeed * dt, gap), Settings.enemyRadius);
        }

        private Vector3 Within(Vector3 point, float radius)
        {
            var offset = Flat(point - Center);
            if (offset.sqrMagnitude <= radius * radius) return point;
            offset = offset.normalized * radius;
            return new Vector3(Center.x + offset.x, point.y, Center.z + offset.z);
        }

        /// <summary>Oyuncu düşmanın önündeki bu yayın ve uzaklığın içinde mi?</summary>
        public bool EnemyReaches(float reach, float halfArcDegrees) =>
            Distance <= reach && Vector3.Angle(EnemyFacing, Direction(Player - Enemy, EnemyFacing)) <= halfArcDegrees;

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        private static Vector3 Direction(Vector3 v, Vector3 fallback)
        {
            v = Flat(v);
            return v.sqrMagnitude > 1e-6f ? v.normalized : fallback;
        }
    }

    /// <summary>Kimin vuruşu nereye kadar ulaşır. Uzaklıklar oyuncu ile düşmanın merkezleri arasında, metre.</summary>
    public static class StrikeReach
    {
        public const float Light = 1.90f;
        /// <summary>Ağır vuruşta düşman daha uzağa atılır: kaçmak için daha erken çekilmek gerekir.</summary>
        public const float Heavy = 2.05f;
        /// <summary>Savurma modunda hazır savuruşun düşmana değdiği en uzak mesafe; bıçağın ucu gövdeye ancak yetişir.</summary>
        public const float PlayerSwing = 1.85f;

        private const float ChopArc = 14f;
        private const float SweepArc = 50f;

        /// <summary>Tepeden inen vuruş dardır, yana adım atan kurtulur; yandan gelen geniş süpürür, ondan geri çekilerek kaçılır.</summary>
        /// <param name="side">Vuruşun geldiği taraf, ekranda: 0 sağ, 90 üst, 180 sol.</param>
        public static float HalfArc(float side) =>
            Mathf.Lerp(ChopArc, SweepArc, Mathf.Abs(Mathf.Cos(side * Mathf.Deg2Rad)));

        public static float Of(bool heavy) => heavy ? Heavy : Light;
    }
}
