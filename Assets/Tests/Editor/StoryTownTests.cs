using Gyroslash.Story;
using NUnit.Framework;

namespace Gyroslash.Tests
{
    /// <summary>Kasabadaki mini oyunların kasaya etkisi.</summary>
    public class StoryTownTests
    {
        private static StoryGame NewGame(int gold)
        {
            var game = new StoryGame(new StoryData());
            game.Data.gold = gold;
            return game;
        }

        [Test]
        public void Wrestle_PaysOrTakesTheStake_OncePerDay()
        {
            var game = NewGame(100);
            var stake = game.WrestleStake;
            Assert.IsTrue(game.CanWrestle);
            Assert.AreEqual(stake, game.FinishWrestle(true));
            Assert.AreEqual(100 + stake, game.Gold);
            Assert.IsFalse(game.CanWrestle);
            Assert.AreEqual(0, game.FinishWrestle(true));
            Assert.AreEqual(100 + stake, game.Gold);

            game.Data.day++;
            Assert.AreEqual(-stake, game.FinishWrestle(false));
            Assert.AreEqual(100, game.Gold);
        }

        [Test]
        public void Places_OpenOneByOne()
        {
            var game = NewGame(0);
            Assert.IsFalse(game.SmithOpen);
            Assert.IsFalse(game.OracleOpen);
            game.Data.fightsWon = 1;
            Assert.IsTrue(game.SmithOpen);
            Assert.IsFalse(game.OracleOpen);
            game.Data.fightsWon = 2;
            Assert.IsTrue(game.OracleOpen);

            var defeated = NewGame(0);
            defeated.Data.deaths = 1;
            Assert.IsTrue(defeated.SmithOpen, "Ölen oyuncu güçlenebilmeli.");
        }

        [Test]
        public void Wrestle_NeedsTheStake()
        {
            var game = NewGame(0);
            Assert.IsFalse(game.CanWrestle);
            Assert.AreEqual(0, game.FinishWrestle(false));
            Assert.AreEqual(0, game.Gold);
        }

        [Test]
        public void Forge_RefundsPartOfThePrice()
        {
            var game = NewGame(500);
            var price = game.PriceOf(game.NextGear(GearSlot.Sword).Value.Price);
            var refund = game.UpgradeForged(GearSlot.Sword, 20);
            Assert.AreEqual(price * 20 / 100, refund);
            Assert.AreEqual(500 - price + refund, game.Gold);
        }

        [Test]
        public void Forge_DoesNotLetYouBuyWhatYouCannotAfford()
        {
            var game = NewGame(0);
            game.Data.gold = game.PriceOf(game.NextGear(GearSlot.Sword).Value.Price) - 1;
            var before = game.Gold;
            var gear = game.Gear(GearSlot.Sword).Name;
            Assert.AreEqual(0, game.UpgradeForged(GearSlot.Sword, 100));
            Assert.AreEqual(before, game.Gold);
            Assert.AreEqual(gear, game.Gear(GearSlot.Sword).Name);
        }
    }
}
