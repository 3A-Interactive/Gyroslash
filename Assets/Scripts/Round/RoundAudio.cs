using EnemyDefense.Domain;
using UnityEngine;

namespace Gyroslash.Round
{
    public class RoundAudio : MonoBehaviour
    {
        private static RoundAudio _instance;

        public RoundManager round;
        [Range(0f, 1f)] public float volume = 0.85f;

        private AudioSource _comboSource;
        private AudioSource _eventSource;
        private AudioSource _uiSource;
        private AudioSource _ambienceSource;
        private AudioClip _combo;
        private AudioClip _defeat;
        private AudioClip _roundEnd;
        private AudioClip _uiClick;
        private AudioClip _uiHover;
        private AudioClip _cameraSwoop;
        private AudioClip _crowdCheer;
        private AudioClip _parryWarn;
        private AudioClip _parrySuccess;
        private AudioClip _parryFail;
        private AudioClip _guardBreak;
        private AudioClip _weakSwing;
        private AudioClip _lockWarn;
        private AudioClip _crowdMurmur;
        private AudioClip _crowdGasp;
        private AudioClip _crowdOle;
        private AudioClip _crowdRoar;
        private AudioClip _impactLight;
        private AudioClip _impactHeavy;
        private AudioClip _koBoom;
        private AudioClip _roundHorn;
        private AudioClip _gong;
        private AudioClip _bladeIgnite;
        private AudioClip _bladeDouse;
        private ArenaEnvironment _arena;
        private AudioSource _impactSource;
        private AudioSource _crowdSource;
        private int _startCount;
        private int _powerFrame = -1;
        private int _perfectFrame = -1;
        private float _crowdLevel = 0.5f;
        private EnemyCombatTelegraph _telegraph;
        private int _lastCountdownSecond;
        private float _lastWeakAudioAt = -10f;
        private bool _hadLockedSector;

        private void Awake()
        {
            _instance = this;
            _comboSource = CreateSource(false);
            _eventSource = CreateSource(false);
            _uiSource = CreateSource(true);
            _impactSource = CreateSource(false);
            _crowdSource = CreateSource(false);
            _ambienceSource = CreateSource(false);
            _ambienceSource.loop = true;

            _combo = Load("combo");
            _defeat = Load("defeat");
            _roundEnd = Load("round_end");
            _uiClick = Load("ui_click");
            _uiHover = Load("ui_hover");
            _cameraSwoop = Load("camera_swoop");
            _crowdCheer = Load("crowd_cheer");
            _parryWarn = Load("parry_warn");
            _parrySuccess = Load("parry_success");
            _parryFail = Load("parry_fail");
            _guardBreak = Load("guard_break");
            _weakSwing = Load("weak_swing");
            _lockWarn = Load("lock_warn");
            _crowdMurmur = Load("crowd_murmur");
            _crowdGasp = Load("crowd_gasp");
            _crowdOle = Load("crowd_ole");
            _crowdRoar = Load("crowd_roar");
            _impactLight = Load("impact_light");
            _impactHeavy = Load("impact_heavy");
            _koBoom = Load("ko_boom");
            _roundHorn = Load("round_horn");
            _gong = Load("gong");
            _bladeIgnite = Load("blade_ignite");
            _bladeDouse = Load("blade_douse");
        }

        private void Start()
        {
            AudioPreferences.EnsureLoaded();
            AudioPreferences.Changed += ApplyAudioVolumes;
            if (_crowdMurmur != null)
            {
                _ambienceSource.clip = _crowdMurmur;
                ApplyAudioVolumes();
                _ambienceSource.Play();
            }
            if (round == null) round = FindAnyObjectByType<RoundManager>();
            _arena = FindAnyObjectByType<ArenaEnvironment>();
            _telegraph = FindAnyObjectByType<EnemyCombatTelegraph>();
            if (_telegraph != null)
            {
                _telegraph.CounterStarted += OnCounterStarted;
                _telegraph.CounterRedirected += OnRedirect;
                _telegraph.PerfectParried += OnPerfectParry;
            }
            if (round == null) return;
            round.ResultApplied += OnResult;
            round.RoundFinished += OnRoundFinished;
            round.ParryResolved += OnParryResolved;
            round.SpecialHitTriggered += OnSpecialHit;
            round.WeakSwingRejected += OnWeakSwing;
            round.HealthChanged += OnHealth;
            round.PlayerStruck += OnStruck;
            round.OvertimeStarted += OnOvertime;
            round.PerkChosen += OnPerk;
        }

        private void Update()
        {
            SwellCrowd();
            if (round != null && round.Model != null && round.Model.StartCount != _startCount)
            {
                _startCount = round.Model.StartCount;
                Play(_eventSource, _roundHorn, 0.75f);
                var boss = round.Model.Plan.IsBoss;
                if (boss) Play(_impactSource, _koBoom, 0.9f);
                Crowd(_crowdRoar, boss ? 0.8f : 0.45f, boss ? 0.88f : 1f);
            }

            if (round == null || round.Model == null || round.Model.State != RoundState.Running)
            {
                _lastCountdownSecond = 0;
                _hadLockedSector = false;
                return;
            }

            var hasLock = round.defense != null &&
                          round.defense.AdaptiveStrategy != null &&
                          round.defense.AdaptiveStrategy.LockedSector.HasValue;
            if (hasLock && !_hadLockedSector && _lockWarn != null)
                _eventSource.PlayOneShot(_lockWarn, volume * 0.85f);
            _hadLockedSector = hasLock;

            var remaining = round.Model.TimeRemaining;
            if (remaining <= 10f && remaining > 0f)
            {
                var sec = Mathf.CeilToInt(remaining);
                if (sec != _lastCountdownSecond && sec <= 10)
                {
                    _lastCountdownSecond = sec;
                    Play(_impactSource, _impactLight, sec <= 3 ? 0.6f : 0.3f);
                }
            }
            else
            {
                _lastCountdownSecond = 0;
            }
        }

        private void OnDestroy()
        {
            AudioPreferences.Changed -= ApplyAudioVolumes;
            if (_instance == this) _instance = null;
            if (_telegraph != null)
            {
                _telegraph.CounterStarted -= OnCounterStarted;
                _telegraph.CounterRedirected -= OnRedirect;
                _telegraph.PerfectParried -= OnPerfectParry;
            }
            if (round == null) return;
            round.ResultApplied -= OnResult;
            round.RoundFinished -= OnRoundFinished;
            round.ParryResolved -= OnParryResolved;
            round.SpecialHitTriggered -= OnSpecialHit;
            round.WeakSwingRejected -= OnWeakSwing;
            round.HealthChanged -= OnHealth;
            round.PlayerStruck -= OnStruck;
            round.OvertimeStarted -= OnOvertime;
            round.PerkChosen -= OnPerk;
        }

        /// <summary>Tribün uğultusu coşkuyla kabarır; ağır çekimde ve sersemken geri çekilir.</summary>
        private void SwellCrowd()
        {
            var excitement = _arena != null ? Mathf.Clamp(_arena.CrowdExcitement, 0f, 1.5f) : 0f;
            var target = 0.45f + 0.65f * excitement;
            if (round != null && round.IsPlayerStunned) target *= 0.35f;
            _crowdLevel = Mathf.Lerp(_crowdLevel, target, 1f - Mathf.Exp(-(target > _crowdLevel ? 7f : 1.6f) * Time.unscaledDeltaTime));
            _ambienceSource.pitch = 1f + 0.05f * excitement;
            ApplyAudioVolumes();
        }

        private void ApplyAudioVolumes()
        {
            if (_ambienceSource != null)
                _ambienceSource.volume = volume * 0.40f * _crowdLevel * AudioPreferences.AmbienceVolume;
        }

        private void Play(AudioSource source, AudioClip clip, float level)
        {
            if (clip != null) source.PlayOneShot(clip, volume * level);
        }

        /// <summary>Seyirci tek ağızdan tepki verir. Ortam sesi ayarına uyar.</summary>
        private void Crowd(AudioClip clip, float level, float pitch = 1f)
        {
            _crowdSource.pitch = pitch;
            Play(_crowdSource, clip, level * Mathf.Clamp01(AudioPreferences.AmbienceVolume * 1.33f));
        }

        public static void PlayBladeFlame(bool lit)
        {
            if (_instance == null) return;
            _instance.Play(_instance._eventSource, lit ? _instance._bladeIgnite : _instance._bladeDouse, lit ? 0.8f : 0.55f);
        }

        public static void PlayClick()
        {
            if (!AudioPreferences.UiSoundsEnabled) return;
            if (_instance == null || _instance._uiClick == null) return;
            _instance._uiSource.PlayOneShot(_instance._uiClick, _instance.volume * 0.85f);
        }

        public static void PlayHover()
        {
            if (!AudioPreferences.UiSoundsEnabled) return;
            if (_instance == null || _instance._uiHover == null) return;
            _instance._uiSource.PlayOneShot(_instance._uiHover, _instance.volume * 0.4f);
        }

        public static void PlayCameraSwoop()
        {
            if (_instance == null || _instance._cameraSwoop == null) return;
            _instance._uiSource.PlayOneShot(_instance._cameraSwoop, _instance.volume * 0.60f);
        }

        private void OnResult(CombatResult result, int points, bool defeated)
        {
            var power = _powerFrame == Time.frameCount;
            if (defeated)
            {
                KnockOut();
                return;
            }

            if (result.Outcome == CombatOutcome.Blocked) Thump(_impactLight, 0.35f);
            if (result.Outcome != CombatOutcome.Hit) return;

            // Paketteki vuruş sesinin altına tok bir gövde: güçlü kesik kulakla da ayrılsın.
            Thump(power ? _impactHeavy : _impactLight, power ? 0.95f : 0.65f);

            var combo = round.Model.Combo;
            if (combo < 2) return;
            _comboSource.pitch = 1f + 0.06f * Mathf.Min(combo - 2, 8);
            Play(_comboSource, _combo, 0.75f);
            // Üçüncü vuruştan sonra tribün "hey!" diye sayar, kombo uzadıkça tizleşir ve gürleşir.
            if (combo >= 3) Crowd(_crowdOle, Mathf.Min(0.75f, 0.35f + 0.05f * combo), 1f + 0.02f * Mathf.Min(combo - 3, 7));
        }

        private void Thump(AudioClip clip, float level)
        {
            _impactSource.pitch = Random.Range(0.93f, 1.07f);
            Play(_impactSource, clip, level);
        }

        private void KnockOut()
        {
            _impactSource.pitch = 1f;
            Play(_impactSource, _koBoom, 1f);
            Play(_eventSource, _defeat, 0.8f);
            Crowd(_crowdRoar, 0.85f);
            Play(_crowdSource, _crowdCheer, 0.5f);
        }

        private void OnRoundFinished()
        {
            var won = round.Model.Outcome == RoundOutcome.Cleared;
            _impactSource.pitch = won ? 1f : 0.8f;
            Play(_impactSource, _gong, 0.9f);
            Play(_eventSource, _roundEnd, won ? 1f : 0.6f);
            Crowd(won ? _crowdRoar : _crowdGasp, won ? 0.6f : 0.9f, won ? 1f : 0.9f);
        }

        private void OnSpecialHit(bool isPower, bool isGuardBreak)
        {
            _powerFrame = Time.frameCount;
            if (isGuardBreak && _guardBreak != null)
                _eventSource.PlayOneShot(_guardBreak, volume);
        }

        private void OnHealth(int health, int change)
        {
            if (change > 0)
            {
                _comboSource.pitch = 1.35f;
                Play(_comboSource, _combo, 0.9f);
                return;
            }
            Thump(_impactHeavy, 0.8f);
        }

        private void OnStruck(StrikeReport report)
        {
            if (report.Result == StrikeResult.Blocked)
            {
                Thump(report.Strike.Heavy ? _impactHeavy : _impactLight, 0.9f);
                Play(_eventSource, _weakSwing, 0.5f);
            }
            else if (report.Result == StrikeResult.GuardBroken)
            {
                Play(_eventSource, _guardBreak, 1f);
                Crowd(_crowdGasp, 0.9f);
            }
        }

        private void OnOvertime()
        {
            _impactSource.pitch = 1.1f;
            Play(_impactSource, _gong, 0.8f);
            Crowd(_crowdGasp, 0.7f);
        }

        private void OnPerk(PerkDefinition _) => PlayBladeFlame(true);

        // ParryResolved'dan hemen önce gelir.
        private void OnPerfectParry() => _perfectFrame = Time.frameCount;

        private void OnRedirect(string _)
        {
            _comboSource.pitch = 1.3f;     // ilk uyarıdan ayrılsın
            Play(_comboSource, _parryWarn, 1f);
        }

        private void OnWeakSwing()
        {
            if (Time.unscaledTime - _lastWeakAudioAt < 0.6f) return;
            _lastWeakAudioAt = Time.unscaledTime;
            if (_weakSwing != null) _eventSource.PlayOneShot(_weakSwing, volume * 0.70f);
        }

        private void OnCounterStarted(string _)
        {
            if (_parryWarn != null) _eventSource.PlayOneShot(_parryWarn, volume);
        }

        private void OnParryResolved(bool success, int points, bool defeated)
        {
            if (success)
            {
                Play(_eventSource, _parrySuccess, 1f);
                if (defeated)
                {
                    KnockOut();
                    return;
                }
                Thump(_impactHeavy, 0.7f);
                var perfect = _perfectFrame == Time.frameCount;
                if (perfect) Play(_eventSource, _gong, 0.55f);
                Crowd(perfect ? _crowdRoar : _crowdOle, 0.8f, perfect ? 1.05f : 0.95f);
                return;
            }
            Play(_eventSource, _parryFail, 0.95f);
            Thump(_impactHeavy, 1f);
            Crowd(_crowdGasp, 0.9f);
        }

        private AudioSource CreateSource(bool ignorePause)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.ignoreListenerPause = ignorePause;
            return source;
        }

        private static AudioClip Load(string name)
        {
            var clip = Resources.Load<AudioClip>("Hud/Audio/" + name);
            if (clip == null) Debug.LogError($"[RoundAudio] Resources/Hud/Audio/{name} yüklenemedi");
            return clip;
        }
    }
}
