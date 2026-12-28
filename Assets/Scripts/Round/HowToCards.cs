using UnityEngine;
using UnityEngine.UI;

namespace Gyroslash.Round
{
    /// <summary>Oyunun dört kuralı, uzaktan okunacak büyüklükte kartlar halinde.</summary>
    public static class HowToCards
    {
        private const float CardWidth = 640f;
        private const float CardHeight = 270f;

        public static RectTransform Create(RectTransform parent, System.Action back)
        {
            var root = HudStyle.MakeRect(parent, "HowToCards");
            HudStyle.Stretch(root);
            UiKit.Label(root, "Title", "Nasıl Oynanır", 68, HudStyle.WitcherBrightGold, UiKit.Center, new Vector2(0f, 400f), new Vector2(1000f, 90f));

            AddCard(root, 0, "Geniş savur", "Telefonu kılıç gibi savur. Ne kadar sert ve genişse o kadar çok can götürür.", 0f, HudStyle.Cream);
            AddCard(root, 1, "Yönü değiştir", "Hep aynı yerden vurursan düşman alışır ve bloklar. Farklı yönlerden vur.", 90f, HudStyle.Sapphire);
            AddCard(root, 2, "Blokla, savuştur, kaç", "Ok, vuruşun geldiği yön. Kılıcı orada tut: blok. Tam inerken oraya savur: savuşturma. Ya da joystick'le geri kaç.", 0f, HudStyle.Gold);
            AddCard(root, 3, "Hayatta kal", "Blok ve boşa savuruş gardını yorar, kırılırsa kritik yersin. Yaralar uyuyana kadar kalır; ölürsen son uykuna dönersin.", 270f, HudStyle.Ruby);

            UiKit.Button(root, "Back", UiKit.Center, new Vector2(0f, -400f), 240f, "Geri", 32, back);
            return root;
        }

        private static void AddCard(RectTransform root, int index, string title, string body, float arrowAngle, Color tint)
        {
            var x = (index % 2 == 0 ? -0.5f : 0.5f) * (CardWidth + 36f);
            var y = 185f - index / 2 * (CardHeight + 32f);
            var card = UiKit.Panel(root, $"Card_{index}", UiKit.Center, new Vector2(x, y), new Vector2(CardWidth, CardHeight)).rectTransform;

            var icon = HudStyle.MakeRect(card, "Icon");
            HudStyle.Place(icon, new Vector2(0f, 0.5f), UiKit.Center, new Vector2(98f, 0f), new Vector2(140f, 140f));
            icon.localRotation = Quaternion.Euler(0f, 0f, arrowAngle);
            var line = HudStyle.MakeImage(icon, "Line", HudStyle.SlashLine, tint);
            HudStyle.Place(line.rectTransform, UiKit.Center, UiKit.Center, Vector2.zero, new Vector2(140f, 26f));
            var tip = HudStyle.MakeImage(icon, "Tip", HudStyle.SlashArrow, tint);
            HudStyle.Place(tip.rectTransform, UiKit.Center, UiKit.Center, new Vector2(52f, 0f), new Vector2(54f, 54f));

            var left = new Vector2(0f, 0.5f);
            UiKit.Label(card, "Title", title, 42, HudStyle.WitcherBrightGold, left, new Vector2(405f, 82f), new Vector2(430f, 56f), TextAnchor.MiddleLeft);
            UiKit.Label(card, "Body", body, 30, HudStyle.WitcherBone, left, new Vector2(405f, -28f), new Vector2(430f, 156f), TextAnchor.UpperLeft);
        }
    }
}
