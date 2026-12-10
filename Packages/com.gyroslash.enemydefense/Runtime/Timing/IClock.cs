namespace EnemyDefense.Timing
{
    /// <summary>
    /// FSM'in tek zaman kaynağı (ADR-0009). Değer milisaniye cinsindendir ve geriye gitmez.
    /// Unity'de animasyonlarla aynı oyun zamanına, testlerde sahte saate bağlanır.
    /// </summary>
    public interface IClock
    {
        long NowMs { get; }
    }
}
