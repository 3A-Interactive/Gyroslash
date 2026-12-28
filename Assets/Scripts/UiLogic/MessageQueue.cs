using System.Collections.Generic;

namespace Gyroslash.UiLogic
{
    public enum MessageKind
    {
        /// <summary>Vuruşun sonucu: o an anlamlı, geç gelirse yanıltır. Sıraya girmez.</summary>
        Result,
        /// <summary>Haber: sırasını bekler, çok beklerse düşer.</summary>
        Notice,
        /// <summary>Hemen görülmeli: ekrandakini de sıradakileri de siler.</summary>
        Urgent
    }

    public enum MessageTone
    {
        Neutral,
        Good,
        Bad,
        Guard
    }

    public sealed class FightMessage
    {
        public FightMessage(string text, MessageTone tone, MessageKind kind)
        {
            Text = text;
            Tone = tone;
            Kind = kind;
        }

        public string Text { get; }
        public MessageTone Tone { get; }
        public MessageKind Kind { get; }
        public float Life => Kind == MessageKind.Result ? 0.8f : 1.5f;
        internal float Waited;
    }

    /// <summary>Dövüşte ekranda aynı anda tek mesaj durur. Hangisinin, ne zaman görüneceği burada.</summary>
    public sealed class MessageQueue
    {
        /// <summary>Bundan uzun bekleyen haber artık eskimiştir.</summary>
        public const float MaxWait = 3f;

        private readonly List<FightMessage> _waiting = new List<FightMessage>();

        /// <summary>Ekrandaki mesaj; yoksa null.</summary>
        public FightMessage Current { get; private set; }
        public float Age { get; private set; }

        public void Clear()
        {
            Current = null;
            _waiting.Clear();
        }

        public void Post(string text, MessageTone tone, MessageKind kind)
        {
            var message = new FightMessage(text, tone, kind);
            if (kind == MessageKind.Urgent)
            {
                _waiting.Clear();
                Show(message);
                return;
            }
            var free = Current == null || Current.Kind == MessageKind.Result;
            if (free) Show(message);
            else if (kind == MessageKind.Notice && Current.Text != text && !_waiting.Exists(m => m.Text == text)) _waiting.Add(message);
        }

        public void Tick(float dt)
        {
            foreach (var message in _waiting) message.Waited += dt;
            if (Current != null)
            {
                Age += dt;
                if (Age < Current.Life) return;
                Current = null;
            }
            _waiting.RemoveAll(m => m.Waited > MaxWait);
            if (_waiting.Count == 0) return;
            var next = _waiting[0];
            _waiting.RemoveAt(0);
            Show(next);
        }

        private void Show(FightMessage message)
        {
            Current = message;
            Age = 0f;
        }
    }
}
