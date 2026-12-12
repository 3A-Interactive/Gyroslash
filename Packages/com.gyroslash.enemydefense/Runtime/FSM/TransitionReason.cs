namespace EnemyDefense.FSM
{
    /// <summary>Bir state geçişinin nedeni; debug izinde her geçişle birlikte yazılır.</summary>
    public enum TransitionReason
    {
        RoundStarted,
        RoundEnded,
        DefenseCommand,
        ReactionElapsed,
        BlockWindowElapsed,
        DodgeElapsed,
        RecoveryElapsed,
        RespawnElapsed,
        AttackEnded,
        AttackCancelled,
        Blocked,
        Hit,
        Missed,
        KnockedOut
    }
}
