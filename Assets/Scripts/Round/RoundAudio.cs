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
        private AudioClip _arenaAmbience;
        private AudioClip _cameraSwoop;
        private AudioClip _crowdCheer;
        private AudioClip _parryWarn;
        private AudioClip _parrySuccess;
        private AudioClip _parryFail;
        private AudioClip _guardBreak;
        private AudioClip _weakSwing;
        private AudioClip _lockWarn;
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
            _ambienceSource = CreateSource(false);
            _ambienceSource.loop = true;

            _combo = Load("combo");
            _defeat = Load("defeat");
            _roundEnd = Load("round_end");
            _uiClick = Load("ui_click");
            _uiHover = Load("ui_hover");
            _arenaAmbience = Load("arena_ambience");
            _cameraSwoop = Load("camera_swoop");
            _crowdCheer = Load("crowd_cheer");
            _parryWarn = Load("parry_warn");
            _parrySuccess = Load("parry_success");
            _parryFail = Load("parry_fail");
            _guardBreak = Load("guard_break");
            _weakSwing = Load("weak_swing");
            _lockWarn = Load("lock_warn");
        }

        private void Start()
        {
            AudioPreferences.EnsureLoaded();
            AudioPreferences.Changed += ApplyAudioVolumes;
            if (_arenaAmbience != null)
            {
                _ambienceSource.clip = _arenaAmbience;
                ApplyAudioVolumes();
                _ambienceSource.Play();
            }
            if (round == null) round = FindAnyObjectByType<RoundManager>();
            _telegraph = FindAnyObjectByType<EnemyCombatTelegraph>();
            if (_telegraph != null)
                _telegraph.CounterStarted += OnCounterStarted;
            if (round == null) return;
            round.ResultApplied += OnResult;
            round.RoundFinished += OnRoundFinished;
            round.ParryResolved += OnParryResolved;
            round.SpecialHitTriggered += OnSpecialHit;
            round.WeakSwingRejected += OnWeakSwing;
        }

        private void Update()
        {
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
                    if (_uiHover != null) _eventSource.PlayOneShot(_uiHover, volume * 0.35f);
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
                _telegraph.CounterStarted -= OnCounterStarted;
            if (round == null) return;
            round.ResultApplied -= OnResult;
            round.RoundFinished -= OnRoundFinished;
            round.ParryResolved -= OnParryResolved;
            round.SpecialHitTriggered -= OnSpecialHit;
            round.WeakSwingRejected -= OnWeakSwing;
        }

        private void ApplyAudioVolumes()
        {
            if (_ambienceSource != null)
                _ambienceSource.volume = volume * 0.28f * AudioPreferences.AmbienceVolume;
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
            if (defeated)
            {
                if (_defeat != null) _eventSource.PlayOneShot(_defeat, volume);
                if (_crowdCheer != null) _eventSource.PlayOneShot(_crowdCheer, volume * 0.65f);
                return;
            }

            if (result.Outcome != CombatOutcome.Hit || round.Model.Combo < 2 || _combo == null) return;

            _comboSource.pitch = 1f + 0.06f * Mathf.Min(round.Model.Combo - 2, 8);
            _comboSource.PlayOneShot(_combo, volume * 0.75f);
        }

        private void OnRoundFinished()
        {
            if (_roundEnd != null) _eventSource.PlayOneShot(_roundEnd, volume);
        }

        private void OnSpecialHit(bool isPower, bool isGuardBreak)
        {
            if (isGuardBreak && _guardBreak != null)
                _eventSource.PlayOneShot(_guardBreak, volume);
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
                if (_parrySuccess != null) _eventSource.PlayOneShot(_parrySuccess, volume);
                if (defeated)
                {
                    if (_defeat != null) _eventSource.PlayOneShot(_defeat, volume);
                    if (_crowdCheer != null) _eventSource.PlayOneShot(_crowdCheer, volume * 0.65f);
                }
                else if (_crowdCheer != null)
                {
                    _eventSource.PlayOneShot(_crowdCheer, volume * 0.50f);
                }
            }
            else if (_parryFail != null)
            {
                _eventSource.PlayOneShot(_parryFail, volume * 0.95f);
            }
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
