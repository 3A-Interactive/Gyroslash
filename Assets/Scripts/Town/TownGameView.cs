using System;
using Gyroslash.Motion;
using Gyroslash.Round;
using Gyroslash.UiLogic;
using UnityEngine;
using UnityEngine.UI;

namespace Gyroslash.Town
{
    /// <summary>Handaki bilek güreşi ve demircideki çekiç ritmi ekranı. Kurallar ArmWrestle ve ForgeRhythm'de.</summary>
    public sealed class TownGameView : MonoBehaviour
    {
        private const string Blocker = "town_game";
        private const float CountdownSeconds = 2.4f;
        private const float ResultSeconds = 2.2f;
        private const float TargetRing = 190f;

        private TownSwing _swing;
        private TownStage _stage;
        private Text _title;
        private Text _hint;
        private Text _big;
        private GameObject _wrestleRoot;
        private GameObject _forgeRoot;
        private RectTransform _knob;
        private Image _knobImage;
        private Image _stamina;
        private Image _ring;
        private readonly Image[] _marks = new Image[ForgeRhythm.Strikes];
        private ArmWrestle _wrestle;
        private ForgeRhythm _forge;
        private Action<bool> _wrestled;
        private Action<int> _forged;
        private Action<string, float, float> _sound;
        private float _startsIn;
        private float _endsIn;
        private float _flash;
        private bool _surging;

        public bool IsOpen => gameObject.activeSelf;

        public static TownGameView Create(RectTransform canvas, TownStage stage, Action<string, float, float> sound)
        {
            var root = HudStyle.MakeRect(canvas, "TownGame");
            HudStyle.Stretch(root);
            var view = root.gameObject.AddComponent<TownGameView>();
            view._stage = stage;
            view._sound = sound;
            view.Build(root);
            root.gameObject.SetActive(false);
            return view;
        }

        public void PlayWrestle(string rival, float strength, Action<bool> done)
        {
            Begin($"Bilek Güreşi: {rival}");
            _hint.text = _swing.HasPhone ? "Gevşeyince telefonu salla, yüklenince dinlen" : "Gevşeyince basılı tut (fare ya da boşluk), yüklenince bırak";
            _wrestle = new ArmWrestle(strength);
            _wrestled = done;
            _surging = false;
            _wrestleRoot.SetActive(true);
            _forgeRoot.SetActive(false);
            DrawWrestle();
        }

        /// <param name="done">Geri kazanılan yüzde.</param>
        public void PlayForge(string gear, Action<int> done)
        {
            Begin($"Örste: {gear}");
            _hint.text = _swing.HasPhone ? "Halka hedefe oturunca çekici aşağı savur" : "Halka hedefe oturunca tıkla ya da boşluğa bas";
            _forge = new ForgeRhythm();
            _forged = done;
            _wrestleRoot.SetActive(false);
            _forgeRoot.SetActive(true);
            foreach (var mark in _marks) mark.color = HudStyle.WithAlpha(HudStyle.WitcherMuted, 0.4f);
            _stage.SetSmithWorking(false);
            _stage.SetHammer(1f);
            DrawForge();
        }

        private void Begin(string title)
        {
            _swing = new TownSwing();
            _wrestle = null;
            _forge = null;
            _title.text = title;
            _big.text = string.Empty;
            _startsIn = CountdownSeconds;
            _endsIn = 0f;
            _flash = 0f;
            SwordPointer.SetHidden(Blocker, true);
            gameObject.SetActive(true);
        }

        /// <summary>Sonuç bildirmeden kapatır.</summary>
        public void Stop()
        {
            if (!IsOpen) return;
            _wrestled = null;
            _forged = null;
            _stage.SetSmithWorking(true);
            SwordPointer.SetHidden(Blocker, false);
            gameObject.SetActive(false);
        }

        private void Finish()
        {
            var wrestled = _wrestled;
            var forged = _forged;
            Stop();
            if (_wrestle != null) wrestled?.Invoke(_wrestle.Won);
            else forged?.Invoke(_forge.RefundPercent);
        }

        private void Update()
        {
            var dt = Time.unscaledDeltaTime;
            _flash = Mathf.MoveTowards(_flash, 0f, 3f * dt);
            _big.transform.localScale = Vector3.one * (1f + 0.25f * _flash);
            if (_startsIn > 0f)
            {
                _startsIn -= dt;
                Say(_startsIn > 0.6f ? "Hazır ol" : "Başla!", HudStyle.Gold);
                return;
            }
            if (_endsIn > 0f)
            {
                _endsIn -= dt;
                if (_endsIn <= 0f) Finish();
                return;
            }
            if (_wrestle != null) UpdateWrestle(dt);
            else UpdateForge(dt);
        }

        private void UpdateWrestle(float dt)
        {
            _wrestle.Step(_swing.Push(dt), dt);
            if (_wrestle.Surging != _surging)
            {
                _surging = _wrestle.Surging;
                if (_surging) Hit("impact_light", 0.7f, 0.7f, HapticKind.Block);
            }
            if (_wrestle.Exhausted) Say("Nefesin kesildi", UiKit.Bad);
            else if (_wrestle.Surging) Say("Yükleniyor, dinlen!", UiKit.Bad);
            else if (_wrestle.AboutToSurge) Say("Geliyor...", UiKit.Warn);
            else Say("Şimdi bastır!", UiKit.Good);
            DrawWrestle();
            if (!_wrestle.Finished) return;
            Say(_wrestle.Won ? "Masaya yapıştırdın!" : "Kolun masada", _wrestle.Won ? UiKit.Good : UiKit.Bad);
            Hit(_wrestle.Won ? "impact_heavy" : "defeat", _wrestle.Won ? 1f : 0.6f, 1f, _wrestle.Won ? HapticKind.KnockOut : HapticKind.PlayerHit);
            _endsIn = ResultSeconds;
        }

        private void UpdateForge(float dt)
        {
            var result = _forge.Tick(dt);
            if (result == ForgeStrike.None && _swing.Struck()) result = _forge.Strike();
            _stage.SetHammer(Mathf.Clamp01(_forge.Progress * 1.6f + 0.2f));
            if (result != ForgeStrike.None)
            {
                _marks[_forge.Done - 1].color = result == ForgeStrike.Perfect ? HudStyle.Gold : result == ForgeStrike.Good ? UiKit.Good : UiKit.Bad;
                switch (result)
                {
                    case ForgeStrike.Perfect:
                        Say("Tam yerine!", HudStyle.Gold);
                        Hit("parry_success", 0.8f, 1.15f, HapticKind.PowerHit);
                        break;
                    case ForgeStrike.Good:
                        Say("İyi", UiKit.Good);
                        Hit("impact_light", 1f, 1.3f, HapticKind.Hit);
                        break;
                    default:
                        Say("Kaçtı", UiKit.Bad);
                        Hit("weak_swing", 0.7f, 1f, HapticKind.None);
                        break;
                }
            }
            DrawForge();
            if (!_forge.Finished) return;
            var percent = _forge.RefundPercent;
            Say(percent >= 16 ? $"Usta işi! %{percent} geri" : percent > 0 ? $"Fena değil, %{percent} geri" : "Mira gerisini halletti", percent > 0 ? HudStyle.Gold : HudStyle.WitcherBone);
            _endsIn = ResultSeconds;
        }

        private void Hit(string clip, float level, float pitch, HapticKind haptic)
        {
            _flash = 1f;
            _sound(clip, level, pitch);
            if (haptic != HapticKind.None) _swing.Vibrate(haptic);
        }

        private void Say(string text, Color color)
        {
            _big.text = text;
            _big.color = color;
        }

        private void DrawWrestle()
        {
            _knob.anchoredPosition = new Vector2(_wrestle.Position * 440f, 0f);
            _knobImage.color = _wrestle.Surging ? UiKit.Bad : _wrestle.Position >= 0f ? UiKit.Good : UiKit.Warn;
            _stamina.fillAmount = _wrestle.Stamina;
            _stamina.color = _wrestle.Exhausted ? UiKit.Bad : HudStyle.Gold;
        }

        private void DrawForge()
        {
            var progress = _forge.Progress;
            _ring.enabled = progress >= 0f && !_forge.Finished;
            // Hedefi geçince de aynı hızla küçülür, geç kaldığın görünür.
            _ring.rectTransform.sizeDelta = Vector2.one * TargetRing * Mathf.Max(0.3f, 1f + 2.2f * (1f - progress));
            _ring.color = Mathf.Abs(progress - 1f) < 0.12f ? HudStyle.Gold : HudStyle.WithAlpha(HudStyle.Cream, 0.85f);
        }

        private void Build(RectTransform root)
        {
            UiKit.Dim(root, 0.35f);
            var panel = UiKit.Panel(root, "Header", UiKit.TopCenter, new Vector2(0f, -140f), new Vector2(1240f, 190f)).rectTransform;
            _title = UiKit.Label(panel, "Title", string.Empty, 60, HudStyle.WitcherBrightGold, UiKit.TopCenter, new Vector2(0f, -62f), new Vector2(1180f, 76f));
            _hint = UiKit.Label(panel, "Hint", string.Empty, 34, HudStyle.WitcherBone, UiKit.TopCenter, new Vector2(0f, -134f), new Vector2(1180f, 48f));
            _big = UiKit.Label(root, "Big", string.Empty, 72, HudStyle.Gold, UiKit.Center, new Vector2(0f, 200f), new Vector2(1400f, 96f));
            HudStyle.AddOutline(_big, UiKit.TextOutline, 3f);

            var wrestle = HudStyle.MakeRect(root, "Wrestle");
            HudStyle.Place(wrestle, UiKit.Center, UiKit.Center, new Vector2(0f, -240f), new Vector2(1100f, 260f));
            _wrestleRoot = wrestle.gameObject;
            var track = HudStyle.MakeImage(wrestle, "Track", HudStyle.WitcherSliderTrack, Color.white);
            track.type = Image.Type.Sliced;
            HudStyle.Place(track.rectTransform, UiKit.Center, UiKit.Center, new Vector2(0f, 40f), new Vector2(960f, 44f));
            Outlined(wrestle, "Rakip", new Vector2(-440f, 104f), UiKit.Bad);
            Outlined(wrestle, "Sen", new Vector2(440f, 104f), UiKit.Good);
            _knobImage = HudStyle.MakeImage(track.rectTransform, "Knob", UiKit.Disc, Color.white);
            _knob = _knobImage.rectTransform;
            HudStyle.Place(_knob, UiKit.Center, UiKit.Center, Vector2.zero, new Vector2(84f, 84f));
            var staminaTrack = HudStyle.MakeImage(wrestle, "StaminaTrack", HudStyle.SliderTrack, Color.white);
            staminaTrack.type = Image.Type.Sliced;
            HudStyle.Place(staminaTrack.rectTransform, UiKit.Center, UiKit.Center, new Vector2(0f, -50f), new Vector2(620f, 30f));
            _stamina = HudStyle.MakeImage(staminaTrack.rectTransform, "Fill", HudStyle.SliderFill, HudStyle.Gold);
            _stamina.type = Image.Type.Filled;
            _stamina.fillMethod = Image.FillMethod.Horizontal;
            HudStyle.Area(_stamina.rectTransform, 0.01f, 0.16f, 0.99f, 0.84f);
            Outlined(wrestle, "Nefes", new Vector2(0f, -92f), HudStyle.WitcherBone);

            var forge = HudStyle.MakeRect(root, "Forge");
            HudStyle.Place(forge, UiKit.Center, UiKit.Center, new Vector2(0f, -130f), new Vector2(700f, 700f));
            _forgeRoot = forge.gameObject;
            var target = HudStyle.MakeImage(forge, "Target", UiKit.Disc, HudStyle.WithAlpha(HudStyle.Amber, 0.35f));
            HudStyle.Place(target.rectTransform, UiKit.Center, UiKit.Center, Vector2.zero, Vector2.one * TargetRing);
            var edge = HudStyle.MakeImage(forge, "TargetEdge", UiKit.Ring, HudStyle.Amber);
            HudStyle.Place(edge.rectTransform, UiKit.Center, UiKit.Center, Vector2.zero, Vector2.one * TargetRing);
            _ring = HudStyle.MakeImage(forge, "Ring", UiKit.Ring, HudStyle.Cream);
            HudStyle.Place(_ring.rectTransform, UiKit.Center, UiKit.Center, Vector2.zero, Vector2.one * TargetRing);
            for (var i = 0; i < _marks.Length; i++)
            {
                _marks[i] = HudStyle.MakeImage(forge, $"Mark_{i}", HudStyle.WitcherDiamond, Color.white);
                HudStyle.Place(_marks[i].rectTransform, UiKit.Center, UiKit.Center, new Vector2((i - (_marks.Length - 1) * 0.5f) * 64f, -330f), new Vector2(40f, 40f));
            }
        }

        private static void Outlined(RectTransform parent, string value, Vector2 position, Color color)
        {
            var text = UiKit.Label(parent, value, value, 32, color, UiKit.Center, position, new Vector2(240f, 44f));
            HudStyle.AddOutline(text, UiKit.TextOutline, 2f);
        }
    }
}
