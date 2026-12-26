using System.Text;

namespace Gyroslash.Motion
{
    /// <summary>Telefonda hissedilen olaylar. Sıra önemi verir: aynı anda olursa büyük olan çalar.</summary>
    public enum HapticKind { None, Block, Hit, PowerHit, Parry, GuardBreak, KnockOut, PlayerHit }

    /// <summary>
    /// Titreşim deseni: sırayla süreler (ms) ve güçler (0-255, 0 = ara). Desen PC'de durur, telefon sadece çalar;
    /// hissi değiştirmek için APK derlemek gerekmez.
    ///
    /// Bazı telefonların motoru gücü ayarlayamaz, sadece açılıp kapanır. O yüzden desenler ritimle de ayrılır.
    /// Oyuncunun savurabildiği anlarda desen 300 ms'yi geçmesin: sarsıntı ivme sensörüne de gider (HapticsTests).
    /// </summary>
    public sealed class HapticPattern
    {
        public readonly int[] Ms;
        public readonly int[] Strength;

        private HapticPattern(int[] ms, int[] strength)
        {
            Ms = ms;
            Strength = strength;
        }

        public int TotalMs
        {
            get
            {
                var total = 0;
                foreach (var ms in Ms) total += ms;
                return total;
            }
        }

        // Kalkana çarpma: iki kısa tık, kılıç sekti.
        private static readonly HapticPattern Block = new HapticPattern(new[] { 30, 25, 30 }, new[] { 220, 0, 120 });
        // İsabet: tek tok vuruş.
        private static readonly HapticPattern Hit = new HapticPattern(new[] { 55 }, new[] { 210 });
        private static readonly HapticPattern PowerHit = new HapticPattern(new[] { 95 }, new[] { 255 });
        // Savuşturma: çelik çeliğe, sonra itiş.
        private static readonly HapticPattern Parry = new HapticPattern(new[] { 35, 45, 75 }, new[] { 255, 0, 255 });
        // Gard kırılması: üç çatırtı.
        private static readonly HapticPattern GuardBreak = new HapticPattern(new[] { 40, 30, 40, 30, 80 }, new[] { 255, 0, 190, 0, 255 });
        // Düşman düştü: ağır, sönen gümleme.
        private static readonly HapticPattern KnockOut = new HapticPattern(new[] { 130, 80, 80 }, new[] { 255, 150, 70 });
        // Darbe yedin: uzun sarsıntı. Kılıç zaten kilitli, savurma okunmuyor.
        private static readonly HapticPattern PlayerHit = new HapticPattern(new[] { 350, 150 }, new[] { 255, 110 });

        public static HapticPattern For(HapticKind kind)
        {
            switch (kind)
            {
                case HapticKind.Block: return Block;
                case HapticKind.Hit: return Hit;
                case HapticKind.PowerHit: return PowerHit;
                case HapticKind.Parry: return Parry;
                case HapticKind.GuardBreak: return GuardBreak;
                case HapticKind.KnockOut: return KnockOut;
                case HapticKind.PlayerHit: return PlayerHit;
                default: return null;
            }
        }

        /// <summary>Protokoldeki titreşim mesajı (docs/plan/02-PROTOKOL.md).</summary>
        public string ToJson()
        {
            var json = new StringBuilder("{\"type\":\"v\",\"ms\":[");
            json.Append(string.Join(",", Ms)).Append("],\"amp\":[");
            return json.Append(string.Join(",", Strength)).Append("]}").ToString();
        }
    }

    /// <summary>
    /// Bir karede birden çok olay gelebilir (gard kırıldı + isabet + düşman düştü). En önemlisini seçer ve
    /// süren daha önemli bir titreşimi küçük olanla kesmez. Sahneye bağlı değildir.
    /// </summary>
    public sealed class HapticQueue
    {
        private HapticKind _pending;
        private HapticKind _playing;
        private double _playingUntilMs;

        public void Add(HapticKind kind)
        {
            if (kind > _pending) _pending = kind;
        }

        /// <summary>Şimdi yollanacak desen; yoksa null.</summary>
        public HapticPattern Take(double nowMs)
        {
            var kind = _pending;
            _pending = HapticKind.None;
            if (kind == HapticKind.None || (nowMs < _playingUntilMs && kind < _playing)) return null;
            var pattern = HapticPattern.For(kind);
            _playing = kind;
            _playingUntilMs = nowMs + pattern.TotalMs;
            return pattern;
        }
    }
}
