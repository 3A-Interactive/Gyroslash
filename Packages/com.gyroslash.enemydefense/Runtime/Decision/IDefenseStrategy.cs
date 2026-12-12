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

    /// <summary>
    /// Savunulmayan (meşgulken gelen ya da güveni düşük) saldırıları öğrenen strateji. Yalnızca
    /// hafızaya yazar; karar vermez. Decide çağrılan saldırı için çağrılmaz (çift kayıt olmaz).
    /// </summary>
    public interface IAttackObserver
    {
        void Observe(AttackEvent attack);
    }

    /// <summary>
    /// Dövüş sonucunu (ör. alınan Hit'leri) öğrenen strateji. Aynı saldırı için en fazla bir kez çağrılır.
    /// </summary>
    public interface ICombatOutcomeObserver
    {
        void ObserveOutcome(AttackDirectionSector sector, CombatOutcome outcome);
    }
}
