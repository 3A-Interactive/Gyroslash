using System;
using Gyroslash.Round;

namespace Gyroslash.Story
{
    /// <summary>Hikâye dövüşünü dövüş sisteminin anladığı plana ve değerlere çevirir. Zorluk eğrisi burada.</summary>
    public static class StoryPlan
    {
        private const float BossHealth = 1.75f;

        public static RoundPlan For(StoryGame game, FightDefinition fight, RoundSettings settings)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            var scale = game.EnemyScale(fight);
            var health = (int)Math.Round(settings.enemyMaxHealth * scale * (fight.IsBoss ? BossHealth : 1f));
            var pressure = Math.Min(1f, 0.18f * game.ChapterIndex + 0.2f * game.Data.cycle + (fight.IsBoss ? 0.15f : 0f));
            // Raunt numarası bölümdür: günün saati bölümle değişir.
            return new RoundPlan(game.ChapterIndex + 1, fight.Enemies.Count, fight.IsBoss, health, fight.TimeLimit, pressure,
                fight.Title, fight.EnemyName, fight.Enemies, scale, fight.Phases);
        }

        public static PlayerCombatStats StatsOf(FighterStats fighter) => new PlayerCombatStats
        {
            maxHealth = fighter.MaxHealth,
            startHealth = fighter.StartHealth,
            promptTime = 1f + fighter.PromptTimePercent / 100f,
            damage = fighter.Damage,
            cutBonusDamage = fighter.CutBonusDamage,
        };
    }
}
