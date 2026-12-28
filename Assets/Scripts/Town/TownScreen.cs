using System;
using System.Collections.Generic;
using System.Globalization;
using Gyroslash.Round;
using Gyroslash.Story;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Gyroslash.Town
{
    /// <summary>
    /// Dövüş dışındaki kasaba: harita, han, demirci, falcı, arena kapısı. Ekranlar arası geçiş GameFlow'da, kurallar
    /// StoryGame'de; burası gösterir ve onları çağırır.
    /// </summary>
    public sealed class TownScreen : MonoBehaviour
    {
        private const string Blocker = "town";
        private const float FadeSpeed = 4.5f;
        private const float NightSeconds = 4.5f;
        private const float WakeHour = 8.5f;

        private static readonly CultureInfo Culture = new CultureInfo("tr-TR");

        private GameFlow _flow;
        private TownStage _stage;
        private PhoneSetupScreen _phoneSetup;
        private AudioSource _audio;
        private RectTransform _canvas;
        private GameObject _hud;
        private GameObject _mapUi;
        private GameObject _innUi;
        private Text _day;
        private Text _goal;
        private Text _purse;
        private Text _info;
        private TownPanel _panel;
        private TownDialogue _dialogue;
        private TownGameView _game;
        private Image _fade;
        private GameObject _wake;
        private Text _wakeTitle;
        private Text _wakeText;
        private readonly List<TownHotspot> _mapSpots = new List<TownHotspot>();
        private readonly List<TownHotspot> _innSpots = new List<TownHotspot>();
        private Action _refresh;
        private Action _whenDark;
        private Action _whenMorning;
        private float _hour = WakeHour;
        private int _daySeen = -1;
        private bool _open;

        private static StoryGame Story => StorySession.Current;

        public static TownScreen Ensure(GameObject host)
        {
            var existing = FindAnyObjectByType<TownScreen>();
            return existing != null ? existing : host.AddComponent<TownScreen>();
        }

        private void Awake()
        {
            _flow = GameFlow.Ensure(gameObject);
            _flow.TownOpened += Open;
            _flow.TownClosed += Close;
            _flow.TownReady += OnTownReady;
            _flow.SceneRequested += PlayScene;
        }

        private void OnDestroy()
        {
            if (_flow != null)
            {
                _flow.TownOpened -= Open;
                _flow.TownClosed -= Close;
                _flow.TownReady -= OnTownReady;
                _flow.SceneRequested -= PlayScene;
            }
            Close();
        }

        // ---- Açılış, kapanış, karartma

        private void Open()
        {
            if (_open) return;
            if (_canvas == null) Build();
            _open = true;
            CombatInputGate.Suspend(Blocker);
            // Gün içinde her dövüş akşamı yaklaştırır; yalnızca görünüş, kaydı yok.
            if (_daySeen == Story.Day) _hour = Mathf.Min(22f, _hour + 4.5f);
            else _hour = WakeHour;
            _daySeen = Story.Day;
            _stage.Open(_hour);
            _canvas.gameObject.SetActive(true);
            _whenDark = null;
            _whenMorning = null;
            _wake.SetActive(false);
            _panel.Close();
            ShowHud(false);
            SetFade(1f);
        }

        /// <summary>İki kez çağrılabilir.</summary>
        private void Close()
        {
            if (!_open) return;
            _open = false;
            _whenDark = null;
            _whenMorning = null;
            if (_game != null) _game.Stop();
            if (_dialogue != null) _dialogue.Stop();
            if (_panel != null) _panel.Close();
            if (_wake != null) _wake.SetActive(false);
            if (_hud != null) ShowHud(false);
            if (_stage != null) _stage.Close();
            SwordPointer.SetHidden(Blocker, false);
            CombatInputGate.Release(Blocker);
        }

        private void OnTownReady()
        {
            if (!_open) return;
            GoTo(ShowMap);
        }

        /// <summary>Ekran kararınca action çalışır, sonra yeniden açılır.</summary>
        private void GoTo(Action action)
        {
            if (_whenDark != null) return;
            _whenDark = action;
            SwordPointer.SetHidden(Blocker, true);
        }

        private void SetFade(float alpha)
        {
            _fade.color = new Color(0.02f, 0.015f, 0.01f, alpha);
            _fade.raycastTarget = _open && alpha > 0.05f;
        }

        private void Update()
        {
            if (_canvas == null || !_canvas.gameObject.activeSelf) return;
            var dt = Time.unscaledDeltaTime;
            SetFade(Mathf.MoveTowards(_fade.color.a, _whenDark != null ? 1f : 0f, FadeSpeed * dt));
            if (!_open)
            {
                if (_fade.color.a <= 0f) _canvas.gameObject.SetActive(false);
                return;
            }
            if (_whenDark != null)
            {
                if (_fade.color.a < 1f) return;
                var action = _whenDark;
                _whenDark = null;
                SwordPointer.SetHidden(Blocker, false);
                action();
                return;
            }
            if (_whenMorning != null && !_stage.IsTimeMoving)
            {
                var action = _whenMorning;
                _whenMorning = null;
                action();
            }
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame && _hud.activeSelf && _panel.IsOpen && !PhoneSetupBusy)
                _panel.Back();
        }

        private bool PhoneSetupBusy => _phoneSetup.IsOpen || _phoneSetup.ClosedFrame == Time.frameCount;

        private void LateUpdate()
        {
            if (!_open || _stage.Camera == null || !_hud.activeSelf) return;
            foreach (var spot in _stage.View == TownView.Inn ? _innSpots : _mapSpots) spot.Follow(_stage.Camera);
        }

        // ---- Harita

        private void ShowHud(bool visible)
        {
            _hud.SetActive(visible);
            _mapUi.SetActive(visible && _stage.View == TownView.Map && !_panel.IsOpen);
            _innUi.SetActive(visible && _stage.View == TownView.Inn);
        }

        private void ShowMap()
        {
            // Arena kapısından dönerken kamera yerinden geri süzülsün, sıçramasın.
            if (_stage.View == TownView.Map) _stage.Focus(null);
            else _stage.Show(TownView.Map);
            _panel.Close();
            _refresh = null;
            for (var i = 0; i < _mapSpots.Count; i++) _mapSpots[i].gameObject.SetActive(IsPlaceOpen(_stage.Sites[i].Place));
            _info.text = DefaultInfo();
            ShowHud(true);
            RefreshHud();
        }

        private static bool IsPlaceOpen(TownPlace place) =>
            place == TownPlace.Smith ? Story.SmithOpen : place != TownPlace.Oracle || Story.OracleOpen;

        private static string DefaultInfo()
        {
            var data = Story.Data;
            if (data.chapter == 0 && data.cycle == 0 && data.deaths == 0)
            {
                if (data.fightsWon == 0) return "Arenaya gir, ilk dövüşün seni bekliyor";
                if (data.fightsWon == 1) return "Demirci Mira kapısını açtı, kılıcını güçlendirebilirsin";
                if (data.fightsWon == 2) return "Falcı Zerka seni çağırıyor, sıradaki rakibini anlatacak";
            }
            switch (Story.TodayEvent)
            {
                case DayEvent.MarketDay: return "Bugün pazar var, her şey daha ucuz";
                case DayEvent.TaxDay: return "Varro'nun adamları bugün kasabada dolanıyor";
            }
            foreach (var quest in Story.QuestBoard())
                if (quest.Ready) return "Safiye'nin görevi bitti, ödülünü handan al";
            return Story.Health * 2 < Story.MaxHealth ? "Yaraların derin, handa uyumak iyi gelir" : "Bir yer seç";
        }

        private void RefreshHud()
        {
            var story = Story;
            _day.text = $"{StoryContent.TownName}\n{story.Day}. gün, {TownTalk.TimeName(_stage.Hour)}";
            _goal.text = $"{story.ChapterIndex + 1}. Bölüm: {story.Chapter.Title}\n<size=26>{story.Chapter.Goal}</size>";
            _purse.text = $"{Number(story.Gold)} altın  ·  {story.Seals}/4 mühür\nCan {story.Health}/{story.MaxHealth}";
        }

        /// <summary>Bir satın alma ya da görevden sonra hem üst şerit hem açık panel tazelenir.</summary>
        private void Refresh()
        {
            RefreshHud();
            _refresh?.Invoke();
        }

        private void Hover(TownPlace place, bool over)
        {
            if (_info == null) return;
            _info.text = over ? Describe(place) : DefaultInfo();
        }

        private static string Describe(TownPlace place)
        {
            switch (place)
            {
                case TownPlace.Arena: return Story.StoryFight != null ? $"Sıradaki dövüş: {Story.StoryFight.Title}" : "Arena bugün sessiz";
                case TownPlace.Inn: return "Safiye'nin hanı: görev al, laf dinle, uyu";
                case TownPlace.Smith: return "Mira'nın ocağı: kılıç, zırh ve kolluk";
                case TownPlace.Oracle: return "Falcı Zerka: muska, şifalı ot ve bir parça gelecek";
                default: return "Talim alanı: eğitimi yeniden yap";
            }
        }

        private void Enter(TownPlace place)
        {
            if (_flow.TownBusy || _whenDark != null || PhoneSetupBusy) return;
            switch (place)
            {
                case TownPlace.Arena: OpenArena(); break;
                case TownPlace.Inn: GoTo(() => EnterRoom(TownView.Inn, OpenInn)); break;
                case TownPlace.Smith: GoTo(() => EnterRoom(TownView.Smith, OpenSmith)); break;
                case TownPlace.Oracle: GoTo(() => EnterRoom(TownView.Oracle, OpenOracle)); break;
                case TownPlace.Training: GoTo(() => LeaveTown(_flow.EnterTraining)); break;
            }
        }

        private void EnterRoom(TownView view, Action open)
        {
            _stage.Show(view);
            open();
            ShowHud(true);
            RefreshHud();
        }

        private void BackToMap() => GoTo(ShowMap);

        private void LeaveTown(Func<bool> leave)
        {
            // Geçiş kabul edilirse GameFlow TownClosed ile burayı kapatır.
            if (!leave()) ShowMap();
        }

        private void OpenPanel(string title, string speech, string back, Action onBack, Func<IEnumerable<TownPanel.Row>> rows)
        {
            _panel.Open(title, speech, back, onBack);
            _refresh = () => _panel.SetRows(rows());
            _refresh();
        }

        // ---- Arena kapısı

        private void OpenArena()
        {
            var story = Story;
            var weak = story.Health * 2 < story.MaxHealth;
            var speech = weak ? $"Canın {story.Health}/{story.MaxHealth}. Bu halde girersen çıkamayabilirsin." : "Kapı açık, kum serin. Tribün adını bekliyor.";
            _stage.Focus(TownPlace.Arena);
            OpenPanel("Arena Kapısı", speech, "Kasabaya Dön", ShowMap, ArenaRows);
            ShowHud(true);
        }

        private IEnumerable<TownPanel.Row> ArenaRows()
        {
            var fight = Story.StoryFight;
            if (fight != null) yield return FightRow(fight, fight.IsBoss ? HudStyle.Ruby : HudStyle.Gold);
            var sparring = Story.SparringFight;
            if (sparring != null) yield return FightRow(sparring, HudStyle.Sapphire);
            else yield return new TownPanel.Row { Title = "Meydan Dövüşü", Detail = "Bugünlük bu kadar. Uyu, yarın yine gel.", Note = "Yarın" };
        }

        private TownPanel.Row FightRow(FightDefinition fight, Color accent)
        {
            var time = fight.TimeLimit > 0f ? $", {fight.TimeLimit:0} sn" : string.Empty;
            return new TownPanel.Row
            {
                Title = $"{fight.Title}  <size=24>+{fight.Reward} altın</size>",
                Detail = $"{TownTalk.Enemies(fight)}{time}. {fight.Description}",
                Button = "Dövüş",
                Accent = accent,
                Clicked = () => GoTo(() => LeaveTown(() => _flow.EnterFight(fight))),
            };
        }

        // ---- Han

        private void OpenInn()
        {
            OpenPanel(StoryContent.NameOf(Npc.Innkeeper), Story.Talk(Npc.Innkeeper), "Kasabaya Dön", BackToMap, InnRows);
        }

        private IEnumerable<TownPanel.Row> InnRows()
        {
            var story = Story;
            var ready = 0;
            var open = 0;
            foreach (var quest in story.QuestBoard())
            {
                if (quest.Ready) ready++;
                else if (!quest.Accepted) open++;
            }
            yield return new TownPanel.Row
            {
                Title = "Görev Panosu",
                Detail = ready > 0 ? $"{ready} ödül seni bekliyor" : open > 0 ? $"{open} yeni iş var" : "Aldığın işlere bak",
                Button = "Bak",
                Accent = ready > 0 ? UiKit.Good : (Color?)null,
                Clicked = OpenQuests,
            };
            yield return ItemRow(ItemId.Stew, "Afiyet olsun. Dolu mide gardı ayakta tutar.");
            yield return new TownPanel.Row
            {
                Title = "Bilek Güreşi",
                Detail = $"Bahis {story.WrestleStake} altın. Günde bir kez.",
                Button = story.CanWrestle ? "Otur" : null,
                Note = story.WrestledToday ? "Yarın yine" : "Paran yetmiyor",
                Clicked = Wrestle,
            };
            yield return BedRow(Bed.Room, "Oda", "Yaraların tamamen iyileşir");
            yield return BedRow(Bed.Stable, "Ahır", "Yarı yarıya iyileşirsin");
        }

        private TownPanel.Row BedRow(Bed bed, string title, string detail)
        {
            var price = Story.BedPrice(bed);
            return new TownPanel.Row
            {
                Title = title,
                Detail = detail,
                Button = Story.CanSleep(bed) ? (price > 0 ? $"Uyu ({price})" : "Bedava Uyu") : null,
                Note = $"{price} altın gerek",
                Clicked = () => GoTo(() => Sleep(bed)),
            };
        }

        private void HearGuest(int guest)
        {
            if (_whenDark != null || _game.IsOpen) return;
            _panel.Say($"<b>{TownTalk.GuestNames[guest]}:</b> {TownTalk.Rumor(Story.ChapterIndex, guest)}");
        }

        private void OpenQuests()
        {
            OpenPanel("Görev Panosu", $"Aynı anda en çok {StoryGame.MaxActiveQuests} iş alabilirsin. Biten işin parasını buradan al.", "Safiye'ye Dön", OpenInn, QuestRows);
        }

        private IEnumerable<TownPanel.Row> QuestRows()
        {
            var board = Story.QuestBoard();
            // Bitenler en üstte, sonra sürenler, sonra yeniler; kendi içlerinde sıra bozulmaz.
            for (var pass = 0; pass < 3; pass++)
            foreach (var view in board)
            {
                if ((view.Ready ? 0 : view.Accepted ? 1 : 2) != pass) continue;
                var quest = view.Quest;
                yield return new TownPanel.Row
                {
                    Title = $"{quest.Title}  <size=24>+{quest.Reward} altın</size>",
                    Detail = quest.Text,
                    Button = view.Ready ? "Ödülü Al" : !view.Accepted && Story.CanAcceptQuest(quest.Id) ? "Kabul Et" : null,
                    Note = view.Accepted ? $"{view.Progress} / {quest.Target}" : "Elin dolu",
                    Accent = view.Ready ? UiKit.Good : view.Accepted ? HudStyle.Gold : (Color?)null,
                    Clicked = () =>
                    {
                        if (view.Ready)
                        {
                            var paid = Story.TurnInQuest(quest.Id);
                            _panel.Say($"Eline sağlık. Al, {paid} altın, hak ettin.");
                            Sound("combo", 0.8f, 1f);
                        }
                        else if (Story.AcceptQuest(quest.Id))
                        {
                            _panel.Say($"\"{quest.Title}\" senin. Bitince uğra.");
                        }
                        Refresh();
                    },
                };
            }
        }

        private void Wrestle()
        {
            if (!Story.CanWrestle) return;
            var guest = Story.Day % TownTalk.GuestNames.Length;
            ShowHud(false);
            _game.PlayWrestle(TownTalk.GuestNames[guest], Mathf.Min(1.4f, 1f + 0.1f * Story.ChapterIndex), won =>
            {
                var change = Mathf.Abs(Story.FinishWrestle(won));
                ShowHud(true);
                _panel.Say(won ? $"Bütün han ayağa kalktı! {change} altın kazandın." : $"{TownTalk.GuestNames[guest]} güldü ve {change} altınını aldı. Yarın rövanş var.");
                Refresh();
            });
        }

        private void Sleep(Bed bed)
        {
            var result = StorySession.Sleep(bed);
            if (result == null)
            {
                Refresh();
                return;
            }
            _panel.Close();
            _refresh = null;
            ShowHud(false);
            _stage.Open(Mathf.Max(21.5f, _stage.Hour));
            _stage.AdvanceTo(WakeHour, NightSeconds);
            _hour = WakeHour;
            _daySeen = Story.Day;
            _whenMorning = () =>
            {
                _wakeTitle.text = $"{result.Day}. Gün";
                var healed = result.Healed > 0 ? $"\n+{result.Healed} can  ·  oyun kaydedildi" : "\nOyun kaydedildi";
                _wakeText.text = result.Message + healed;
                _wake.SetActive(true);
                Sound("round_horn", 0.35f, 1.1f);
            };
        }

        private void WakeUp()
        {
            _wake.SetActive(false);
            ShowMap();
        }

        // ---- Demirci ve falcı

        private void OpenSmith()
        {
            _stage.SetSmithWorking(true);
            OpenPanel(StoryContent.NameOf(Npc.Smith), Story.Talk(Npc.Smith), "Kasabaya Dön", BackToMap, SmithRows);
        }

        private IEnumerable<TownPanel.Row> SmithRows()
        {
            yield return GearRow(GearSlot.Sword, Forge);
            yield return GearRow(GearSlot.Armor, Forge);
            yield return GearRow(GearSlot.Bracer, Forge);
            yield return ItemRow(ItemId.Whetstone, "Ağzını aldım. Bir dövüşlük jilet gibi.");
        }

        private void OpenOracle()
        {
            OpenPanel(StoryContent.NameOf(Npc.Oracle), Story.Talk(Npc.Oracle), "Kasabaya Dön", BackToMap, OracleRows);
        }

        private IEnumerable<TownPanel.Row> OracleRows()
        {
            yield return new TownPanel.Row
            {
                Title = "Fal Baktır",
                Detail = "Sıradaki dövüşte kim bekliyor?",
                Button = "Küreye Bak",
                Accent = HudStyle.Sapphire,
                Clicked = () =>
                {
                    _panel.Say(TownTalk.Fortune(Story.StoryFight));
                    Sound("blade_ignite", 0.4f, 0.8f);
                },
            };
            yield return GearRow(GearSlot.Charm, slot =>
            {
                if (Story.Upgrade(slot) != BuyResult.Ok) return;
                _panel.Say($"{Story.Gear(slot).Name}. Boynundan çıkarma.");
                Sound("blade_ignite", 0.6f, 1.2f);
                Refresh();
            });
            yield return ItemRow(ItemId.Herb, "Çiğne, yutma. Acısı geçer.");
        }

        private static string Problem(BuyResult result, int price)
        {
            switch (result)
            {
                case BuyResult.NotEnoughGold: return $"{price} altın gerek";
                case BuyResult.Locked: return "Sonraki bölümde";
                case BuyResult.NotNeeded: return "Canın dolu";
                default: return "Sende var";
            }
        }

        private static TownPanel.Row GearRow(GearSlot slot, Action<GearSlot> buy)
        {
            var story = Story;
            var now = story.Gear(slot);
            var next = story.NextGear(slot);
            var unit = Shop.ValueLabel(slot);
            if (next == null)
                return new TownPanel.Row { Title = $"{Shop.SlotName(slot)}: {now.Name}", Detail = $"{now.Value} {unit}. Bundan iyisi yok.", Note = "En üst", Accent = HudStyle.Gold };

            var price = story.PriceOf(next.Value.Price);
            var can = story.CanUpgrade(slot);
            return new TownPanel.Row
            {
                Title = $"{Shop.SlotName(slot)}: {next.Value.Name}",
                Detail = $"{unit} {now.Value} yerine <color=#F4D486>{next.Value.Value}</color>\nŞimdi: {now.Name}",
                Button = can == BuyResult.Ok ? $"{price} altın" : null,
                Note = Problem(can, price),
                Clicked = () => buy(slot),
            };
        }

        private TownPanel.Row ItemRow(ItemId id, string thanks)
        {
            var item = Shop.Item(id);
            var price = Story.PriceOf(item.Price);
            var can = Story.CanBuy(id);
            return new TownPanel.Row
            {
                Title = item.Name,
                Detail = item.Description,
                Button = can == BuyResult.Ok ? $"{price} altın" : null,
                Note = Problem(can, price),
                Clicked = () =>
                {
                    if (Story.Buy(id) != BuyResult.Ok) return;
                    _panel.Say(thanks);
                    Sound("combo", 0.6f, 1f);
                    Refresh();
                },
            };
        }

        private void Forge(GearSlot slot)
        {
            var next = Story.NextGear(slot);
            if (next == null || Story.CanUpgrade(slot) != BuyResult.Ok) return;
            ShowHud(false);
            _panel.gameObject.SetActive(false);
            _game.PlayForge(next.Value.Name, percent =>
            {
                var refund = Story.UpgradeForged(slot, percent);
                _panel.gameObject.SetActive(true);
                ShowHud(true);
                _panel.Say(refund > 0 ? $"{Story.Gear(slot).Name} hazır. Çekici iyi salladın, {refund} altını geri al." : $"{Story.Gear(slot).Name} hazır. Çekiç işini bana bırak sen.");
                Refresh();
            });
        }

        // ---- Hikâye sahneleri

        private void PlayScene(StoryScene scene)
        {
            GoTo(() =>
            {
                _panel.Close();
                ShowHud(false);
                _stage.Show(TownView.Map);
                _dialogue.Play(scene, LookAtSpeaker, choice => _flow.FinishScene(scene, choice));
            });
        }

        private void LookAtSpeaker(string speaker)
        {
            var view = speaker == StoryContent.NameOf(Npc.Innkeeper) ? TownView.Inn
                : speaker == StoryContent.NameOf(Npc.Smith) ? TownView.Smith
                : speaker == StoryContent.NameOf(Npc.Oracle) ? TownView.Oracle : TownView.Map;
            if (_stage.View != view)
            {
                _stage.Show(view);
                SetFade(1f);
            }
            // Anlatıcı bütün kasabayı, dövüşçüler arenayı gösterir.
            if (view == TownView.Map) _stage.Focus(string.IsNullOrEmpty(speaker) ? (TownPlace?)null : TownPlace.Arena);
        }

        // ---- Kurulum

        private void OpenPhoneSetup()
        {
            _phoneSetup.Open(result =>
            {
                if (result == PhoneSetupResult.UseMouse) CombatInputGate.SetFakePhone(true);
            });
        }

        private void Sound(string clip, float level, float pitch)
        {
            var sound = Resources.Load<AudioClip>("Hud/Audio/" + clip);
            if (sound == null) return;
            _audio.pitch = pitch;
            _audio.PlayOneShot(sound, level);
        }

        private static string Number(int value) => value.ToString("N0", Culture);

        private void Build()
        {
            HudStyle.EnsureEventSystem();
            _stage = TownStage.Create(transform);
            _stage.Open(_hour);
            _phoneSetup = PhoneSetupScreen.Ensure(gameObject);
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false;
            _audio.spatialBlend = 0f;

            // Yetenek seçimi (RewardScreen, 15) kasabanın üstüne açılır.
            _canvas = UiKit.MakeCanvas(transform, "Town Canvas", 13, out _);
            var hud = HudStyle.MakeRect(_canvas, "Hud");
            HudStyle.Stretch(hud);
            _hud = hud.gameObject;
            BuildMap(hud);
            BuildInn(hud);
            BuildTopBar(hud);
            _panel = TownPanel.Create(hud);
            _dialogue = TownDialogue.Create(_canvas);
            _game = TownGameView.Create(_canvas, _stage, Sound);
            BuildWake();
            _fade = HudStyle.MakeImage(_canvas, "Fade", null, Color.black);
            HudStyle.Stretch(_fade.rectTransform);
        }

        private void BuildMap(RectTransform hud)
        {
            var map = HudStyle.MakeRect(hud, "Map");
            HudStyle.Stretch(map);
            _mapUi = map.gameObject;
            var names = new Dictionary<TownPlace, string>
            {
                { TownPlace.Arena, "Arena" }, { TownPlace.Inn, "Han" }, { TownPlace.Smith, "Demirci" },
                { TownPlace.Oracle, "Falcı" }, { TownPlace.Training, "Talim" },
            };
            foreach (var site in _stage.Sites)
            {
                var place = site.Place;
                _mapSpots.Add(TownHotspot.Create(map, site.Root, site.Bounds, names[place], 32, () => Enter(place), over => Hover(place, over)));
            }

            var bottom = new Vector2(0.5f, 0f);
            var bar = UiKit.Panel(map, "Info", bottom, new Vector2(0f, 56f), new Vector2(900f, 68f));
            _info = UiKit.Label(bar.rectTransform, "Text", string.Empty, 32, HudStyle.WitcherBone, UiKit.Center, Vector2.zero, new Vector2(850f, 52f));
            UiKit.Button(map, "MenuButton", Vector2.zero, new Vector2(170f, 56f), 240f, "Ana Menü", 28, () => GoTo(_flow.ReturnToMenu));
            UiKit.Button(map, "CalibrateButton", new Vector2(1f, 0f), new Vector2(-170f, 56f), 240f, "Kalibrasyon", 28, OpenPhoneSetup);
        }

        private void BuildInn(RectTransform hud)
        {
            var inn = HudStyle.MakeRect(hud, "Inn");
            HudStyle.Stretch(inn);
            _innUi = inn.gameObject;
            var guests = _stage.Guests(TownView.Inn);
            for (var i = 0; i < guests.Count; i++)
            {
                var guest = i;
                _innSpots.Add(TownHotspot.Create(inn, guests[i], new Bounds(new Vector3(0f, 1.4f, 0f), new Vector3(0.8f, 1.1f, 0.8f)), TownTalk.GuestNames[i], 26, () => HearGuest(guest)));
            }
        }

        private void BuildTopBar(RectTransform hud)
        {
            var bar = UiKit.Panel(hud, "TopBar", UiKit.TopCenter, new Vector2(0f, -60f), new Vector2(1870f, 100f)).rectTransform;
            _day = UiKit.Label(bar, "Day", string.Empty, 30, HudStyle.WitcherBone, new Vector2(0f, 0.5f), new Vector2(230f, 0f), new Vector2(390f, 84f), TextAnchor.MiddleLeft);
            _goal = UiKit.Label(bar, "Goal", string.Empty, 34, HudStyle.WitcherBrightGold, UiKit.Center, Vector2.zero, new Vector2(980f, 88f));
            _purse = UiKit.Label(bar, "Purse", string.Empty, 30, HudStyle.WitcherBone, new Vector2(1f, 0.5f), new Vector2(-230f, 0f), new Vector2(390f, 84f), TextAnchor.MiddleRight);
        }

        private void BuildWake()
        {
            var panel = UiKit.Panel(_canvas, "Wake", UiKit.Center, new Vector2(0f, 40f), new Vector2(900f, 380f));
            panel.raycastTarget = true;
            _wake = panel.gameObject;
            _wakeTitle = UiKit.Label(panel.rectTransform, "Title", string.Empty, 76, HudStyle.WitcherBrightGold, UiKit.TopCenter, new Vector2(0f, -74f), new Vector2(820f, 96f));
            _wakeText = UiKit.Label(panel.rectTransform, "Text", string.Empty, 34, HudStyle.WitcherBone, UiKit.TopCenter, new Vector2(0f, -184f), new Vector2(800f, 116f));
            UiKit.Button(panel.rectTransform, "Wake", new Vector2(0.5f, 0f), new Vector2(0f, 64f), 330f, "Kasabaya Çık", 34, WakeUp);
            _wake.SetActive(false);
        }
    }
}
