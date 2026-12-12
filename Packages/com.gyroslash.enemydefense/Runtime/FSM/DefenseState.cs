namespace EnemyDefense.FSM
{
    /// <summary>
    /// Düşman savunmasının durumları (ADR-0002). <see cref="Inactive"/> dışındakiler
    /// tur aktifken geçerlidir.
    /// </summary>
    public enum DefenseState
    {
        Inactive,
        Observing,
        Reacting,
        Guarding,
        Dodging,
        Recovering,
        KnockedOut
    }
}
