using System;
using System.Collections.Generic;
using Gyroslash.Round;
using UnityEngine;
using UnityEngine.UI;

namespace Gyroslash.Town
{
    /// <summary>
    /// Sağdaki mekân paneli: başlık, konuşma ve satırlar. Satır objeleri hep aynı kalır, sadece içleri değişir; yoksa
    /// telefon imleci düğmenin üstünde dururken içerik yenilenince ikinci kez basardı.
    /// </summary>
    public sealed class TownPanel : MonoBehaviour
    {
        public struct Row
        {
            public string Title;
            public string Detail;
            /// <summary>Boşsa düğme çıkmaz, yerine Note yazılır.</summary>
            public string Button;
            public string Note;
            public Color? Accent;
            public Action Clicked;
        }

        private sealed class RowView
        {
            public GameObject Root;
            public Image Accent;
            public Text Title;
            public Text Detail;
            public Text Note;
            public MenuButton Button;
            public Action Clicked;
        }

        public const int RowsPerPage = 5;
        private const float RowHeight = 104f;
        private const float RowStep = 116f;

        private readonly List<RowView> _views = new List<RowView>();
        private readonly List<Row> _rows = new List<Row>();
        private Text _title;
        private Text _speech;
        private MenuButton _next;
        private MenuButton _back;
        private Action _onBack;
        private int _page;

        public bool IsOpen => gameObject.activeSelf;

        public static TownPanel Create(RectTransform canvas)
        {
            var background = UiKit.Panel(canvas, "TownPanel", new Vector2(1f, 0.5f), new Vector2(-420f, -45f), new Vector2(760f, 900f));
            background.raycastTarget = true;
            var panel = background.gameObject.AddComponent<TownPanel>();
            var rect = background.rectTransform;
            panel._title = UiKit.Label(rect, "Title", string.Empty, 50, HudStyle.WitcherBrightGold, UiKit.TopCenter, new Vector2(0f, -52f), new Vector2(690f, 64f));
            panel._speech = UiKit.Label(rect, "Speech", string.Empty, 29, HudStyle.WitcherBone, UiKit.TopCenter, new Vector2(0f, -145f), new Vector2(680f, 108f));
            for (var i = 0; i < RowsPerPage; i++) panel._views.Add(BuildRow(rect, i));
            var bottom = new Vector2(0.5f, 0f);
            panel._next = UiKit.Button(rect, "Next", bottom, new Vector2(-128f, 56f), 240f, "Diğerleri", 28, panel.NextPage);
            panel._back = UiKit.Button(rect, "Back", bottom, new Vector2(128f, 56f), 240f, "Geri", 28, () => panel._onBack?.Invoke());
            panel.gameObject.SetActive(false);
            return panel;
        }

        private static RowView BuildRow(RectTransform parent, int index)
        {
            var view = new RowView();
            var background = HudStyle.MakeImage(parent, $"Row_{index}", null, new Color(1f, 0.93f, 0.78f, 0.07f));
            HudStyle.Place(background.rectTransform, UiKit.TopCenter, UiKit.Center, new Vector2(0f, -268f - index * RowStep), new Vector2(690f, RowHeight));
            view.Root = background.gameObject;
            var left = new Vector2(0f, 0.5f);
            view.Accent = HudStyle.MakeImage(background.rectTransform, "Accent", null, HudStyle.WitcherBronze);
            HudStyle.Place(view.Accent.rectTransform, left, left, Vector2.zero, new Vector2(6f, RowHeight));
            view.Title = UiKit.Label(background.rectTransform, "Title", string.Empty, 31, HudStyle.WitcherBrightGold, left, new Vector2(244f, 26f), new Vector2(436f, 42f), TextAnchor.MiddleLeft);
            view.Detail = UiKit.Label(background.rectTransform, "Detail", string.Empty, 24, HudStyle.WitcherBone, left, new Vector2(244f, -20f), new Vector2(436f, 58f), TextAnchor.MiddleLeft);
            var right = new Vector2(1f, 0.5f);
            view.Note = UiKit.Label(background.rectTransform, "Note", string.Empty, 24, HudStyle.WitcherMuted, right, new Vector2(-112f, 0f), new Vector2(196f, 80f));
            view.Button = UiKit.Button(background.rectTransform, "Button", right, new Vector2(-112f, 0f), 196f, string.Empty, 27, () => view.Clicked?.Invoke());
            return view;
        }

        public void Open(string title, string speech, string back, Action onBack)
        {
            _title.text = title;
            _speech.text = speech;
            _back.SetLabel(back);
            _onBack = onBack;
            _page = 0;
            gameObject.SetActive(true);
        }

        public void Close() => gameObject.SetActive(false);

        public void Back() => _onBack?.Invoke();

        public void Say(string speech) => _speech.text = speech;

        public void SetRows(IEnumerable<Row> rows)
        {
            _rows.Clear();
            _rows.AddRange(rows);
            Refresh();
        }

        private void NextPage()
        {
            _page++;
            Refresh();
        }

        private void Refresh()
        {
            var pages = Mathf.Max(1, (_rows.Count + RowsPerPage - 1) / RowsPerPage);
            _page %= pages;
            _next.gameObject.SetActive(pages > 1);
            ((RectTransform)_back.transform).anchoredPosition = new Vector2(pages > 1 ? 128f : 0f, 56f);
            for (var i = 0; i < _views.Count; i++)
            {
                var view = _views[i];
                var index = _page * RowsPerPage + i;
                view.Root.SetActive(index < _rows.Count);
                if (index >= _rows.Count) continue;
                var row = _rows[index];
                var hasButton = !string.IsNullOrEmpty(row.Button);
                view.Title.text = row.Title;
                view.Detail.text = row.Detail;
                view.Note.text = hasButton ? string.Empty : row.Note;
                view.Accent.color = row.Accent ?? HudStyle.WitcherBronze;
                view.Clicked = row.Clicked;
                view.Button.gameObject.SetActive(hasButton);
                if (hasButton) view.Button.SetLabel(row.Button);
            }
        }
    }
}
