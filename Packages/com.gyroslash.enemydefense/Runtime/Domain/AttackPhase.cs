namespace EnemyDefense.Domain
{
    /// <summary>
    /// Bir saldırının yaşam döngüsü evresi (ADR-0008). AI'ın her evrede ne yaptığı
    /// ADR-0009'da tanımlıdır.
    /// </summary>
    public enum AttackPhase
    {
        Started,
        Active,
        Ended,
        Cancelled
    }
}
