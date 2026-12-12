namespace EnemyDefense.Decision
{
    /// <summary>Koordinatörün bir saldırı olayıyla ne yaptığı; debug izine yazılır.</summary>
    public enum AttackEventResult
    {
        /// <summary>Savunma başladı.</summary>
        DefenseStarted,

        /// <summary>Düşman meşgul; saldırı izleniyor fakat savunulmayacak (ADR-0009).</summary>
        IgnoredWhileBusy,

        /// <summary>Güven eşiğin altında; saldırı izleniyor fakat savunma yok.</summary>
        TrackedLowConfidence,

        /// <summary>Açık saldırıya ait güncelleme alındı.</summary>
        Updated,

        /// <summary>Saldırı kapandı (Ended veya Cancelled).</summary>
        Closed,

        IgnoredOutsideRound,
        IgnoredDuplicate,
        IgnoredUnknownAttack
    }
}
