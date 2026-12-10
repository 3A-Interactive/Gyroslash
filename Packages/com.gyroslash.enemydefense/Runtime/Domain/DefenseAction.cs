namespace EnemyDefense.Domain
{
    /// <summary>
    /// Düşmanın seçtiği savunma türü; düşmanın kendi gövdesi çerçevesindedir (ADR-0003).
    /// <see cref="GuardLeft"/>, düşmanın sol tarafıyla korunmasıdır.
    /// </summary>
    public enum DefenseAction
    {
        GuardLeft,
        GuardRight,
        GuardUp,
        Dodge
    }
}
