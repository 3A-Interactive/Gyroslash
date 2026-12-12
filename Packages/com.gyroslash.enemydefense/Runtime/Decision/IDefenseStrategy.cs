using EnemyDefense.Domain;

namespace EnemyDefense.Decision
{
    /// <summary>
    /// Bir saldırıya hangi savunmanın ve hangi zamanlamanın verileceğini seçer (ADR-0002).
    /// Temel ve adaptif stratejiler aynı FSM ile çalışır.
    /// </summary>
    public interface IDefenseStrategy
    {
        DefenseCommand Decide(AttackEvent attack);
    }
}
