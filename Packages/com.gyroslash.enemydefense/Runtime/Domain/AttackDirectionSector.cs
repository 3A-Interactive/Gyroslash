namespace EnemyDefense.Domain
{
    /// <summary>
    /// Saldırının geldiği sekiz sektör; oyuncu/kamera çerçevesindedir (ADR-0003).
    /// Sayısal değer × 45° sektörün merkez açısını verir; açı saat yönünün tersine artar.
    /// </summary>
    public enum AttackDirectionSector
    {
        East = 0,
        NorthEast = 1,
        North = 2,
        NorthWest = 3,
        West = 4,
        SouthWest = 5,
        South = 6,
        SouthEast = 7
    }
}
