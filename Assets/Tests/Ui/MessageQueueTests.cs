using Gyroslash.UiLogic;
using NUnit.Framework;

namespace Gyroslash.Tests
{
    /// <summary>Dövüşte aynı anda tek mesaj görünür.</summary>
    public class MessageQueueTests
    {
        private MessageQueue _queue;

        [SetUp]
        public void SetUp() => _queue = new MessageQueue();

        private void Result(string text) => _queue.Post(text, MessageTone.Good, MessageKind.Result);
        private void Notice(string text) => _queue.Post(text, MessageTone.Neutral, MessageKind.Notice);
        private void Urgent(string text) => _queue.Post(text, MessageTone.Bad, MessageKind.Urgent);

        [Test]
        public void Result_ReplacesOldResult()
        {
            Result("a");
            Result("b");
            Assert.AreEqual("b", _queue.Current.Text);
            _queue.Tick(5f);
            Assert.IsNull(_queue.Current, "Eski sonuç geri gelmemeli.");
        }

        [Test]
        public void Notices_WaitTheirTurn()
        {
            Notice("a");
            Notice("b");
            Assert.AreEqual("a", _queue.Current.Text);
            _queue.Tick(1.6f);
            Assert.AreEqual("b", _queue.Current.Text);
        }

        [Test]
        public void Notice_IsNotCoveredByResult()
        {
            Notice("a");
            Result("b");
            Assert.AreEqual("a", _queue.Current.Text);
            _queue.Tick(1.6f);
            Assert.IsNull(_queue.Current);
        }

        [Test]
        public void SameNotice_IsNotRepeated()
        {
            Notice("a");
            Notice("a");
            Notice("b");
            Notice("b");
            _queue.Tick(1.6f);
            Assert.AreEqual("b", _queue.Current.Text);
            _queue.Tick(1.6f);
            Assert.IsNull(_queue.Current);
        }

        [Test]
        public void StaleNotice_IsDropped()
        {
            Notice("a");
            Notice("b");
            Notice("c");
            _queue.Tick(1.6f);
            _queue.Tick(1.6f);
            Assert.IsNull(_queue.Current, "3 saniyeden çok bekleyen haber gösterilmemeli.");
        }

        [Test]
        public void Urgent_ClearsEverything()
        {
            Notice("a");
            Notice("b");
            Urgent("c");
            Assert.AreEqual("c", _queue.Current.Text);
            _queue.Tick(1.6f);
            Assert.IsNull(_queue.Current);
        }
    }
}
