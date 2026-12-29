using Gyroslash.Story;
using UnityEngine;
using UnityEngine.UI;

namespace Gyroslash.Round
{
    /// <summary>Ana menüde sağ üstte: hikâyede nerede kaldın.</summary>
    public sealed class StoryCard : MonoBehaviour
    {
        private Text _title;
        private Text _goal;
        private Text _purse;
        private Image _bar;

        public static StoryCard Create(RectTransform parent)
        {
            var panel = UiKit.Panel(parent, "StoryCard", Vector2.one, new Vector2(-330f, -190f), new Vector2(560f, 300f)).rectTransform;
            var card = panel.gameObject.AddComponent<StoryCard>();
            card._title = Line(panel, "Title", 48, HudStyle.WitcherBrightGold, -52f, 66f);

            var track = HudStyle.MakeImage(panel, "Track", HudStyle.WitcherSliderTrack, Color.white);
            track.type = Image.Type.Sliced;
            HudStyle.Place(track.rectTransform, UiKit.TopCenter, UiKit.Center, new Vector2(0f, -100f), new Vector2(500f, 18f));
            card._bar = HudStyle.MakeImage(track.rectTransform, "Fill", HudStyle.WitcherSliderFill, Color.white);
            card._bar.type = Image.Type.Filled;
            card._bar.fillMethod = Image.FillMethod.Horizontal;
            HudStyle.Area(card._bar.rectTransform, 0.006f, 0.16f, 0.994f, 0.84f);

            card._goal = Line(panel, "Goal", 32, HudStyle.WitcherBone, -168f, 92f);
            card._purse = Line(panel, "Purse", 27, HudStyle.WitcherMuted, -248f, 40f);
            return card;
        }

        public void Refresh()
        {
            var story = StorySession.Current;
            _bar.fillAmount = story.Progress;
            if (!StorySession.HasSave)
            {
                _title.text = StoryContent.TownName;
                _goal.text = "Ustan Lucan arenadan dönmedi. Kılıcı artık sende.";
                _purse.text = "Yeni hikâye seni bekliyor";
                return;
            }
            _title.text = story.IsFinished ? "Hikâye bitti" : $"{story.ChapterIndex + 1}. {story.Chapter.Title}";
            _goal.text = story.IsFinished ? "Taşova özgür. İstersen daha zor bir tura başla." : story.Chapter.Goal;
            _purse.text = $"{story.Day}. gün  ·  {story.Gold} altın  ·  {story.Seals}/4 mühür";
        }

        private static Text Line(RectTransform panel, string name, int size, Color color, float y, float height)
        {
            return UiKit.Label(panel, name, string.Empty, size, color, UiKit.TopCenter, new Vector2(0f, y), new Vector2(500f, height), TextAnchor.MiddleLeft);
        }
    }
}
