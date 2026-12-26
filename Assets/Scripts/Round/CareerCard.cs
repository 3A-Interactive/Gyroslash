using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace Gyroslash.Round
{
    /// <summary>Ana menüde sağ üstte: rütbe, sonrakine ne kadar kaldı, sıradaki görev ve rekor.</summary>
    public sealed class CareerCard : MonoBehaviour
    {
        private static readonly CultureInfo Culture = new CultureInfo("tr-TR");

        private Text _rank;
        private Text _glory;
        private Image _bar;
        private Text _mission;
        private Text _record;

        public static CareerCard Create(RectTransform parent)
        {
            var panel = UiKit.Panel(parent, "CareerCard", Vector2.one, new Vector2(-330f, -215f), new Vector2(560f, 350f)).rectTransform;
            var card = panel.gameObject.AddComponent<CareerCard>();
            card._rank = Line(panel, "Rank", 52, HudStyle.WitcherBrightGold, -48f, 66f);
            card._glory = Line(panel, "Glory", 27, HudStyle.WitcherMuted, -98f, 36f);

            var track = HudStyle.MakeImage(panel, "Track", HudStyle.WitcherSliderTrack, Color.white);
            track.type = Image.Type.Sliced;
            HudStyle.Place(track.rectTransform, UiKit.TopCenter, UiKit.Center, new Vector2(0f, -132f), new Vector2(500f, 18f));
            card._bar = HudStyle.MakeImage(track.rectTransform, "Fill", HudStyle.WitcherSliderFill, Color.white);
            card._bar.type = Image.Type.Filled;
            card._bar.fillMethod = Image.FillMethod.Horizontal;
            HudStyle.Area(card._bar.rectTransform, 0.006f, 0.16f, 0.994f, 0.84f);

            card._mission = Line(panel, "Mission", 32, HudStyle.WitcherBone, -214f, 100f);
            card._record = Line(panel, "Record", 27, HudStyle.WitcherMuted, -308f, 40f);
            return card;
        }

        public void Refresh()
        {
            var career = GamePreferences.Career;
            var mission = career.CurrentMission;
            _rank.text = career.RankName;
            _glory.text = career.IsMaxRank
                ? $"{Number(career.Glory)} şan, en üst rütbe"
                : $"Sonraki rütbeye {Number(career.NextRankGlory - career.Glory)} şan";
            _bar.fillAmount = career.RankProgress;
            _mission.text = $"Görev: {mission.Text}\n{career.MissionProgress(null)} / {mission.Target}  ·  +{mission.Reward} şan";
            _record.text = career.Data.bestScore > 0
                ? $"Rekor {Number(career.Data.bestScore)}  ·  En iyi raunt {career.Data.bestRound}"
                : "İlk koşun seni bekliyor";
        }

        private static string Number(int value) => value.ToString("N0", Culture);

        private static Text Line(RectTransform panel, string name, int size, Color color, float y, float height)
        {
            return UiKit.Label(panel, name, string.Empty, size, color, UiKit.TopCenter, new Vector2(0f, y), new Vector2(500f, height), TextAnchor.MiddleLeft);
        }
    }
}
