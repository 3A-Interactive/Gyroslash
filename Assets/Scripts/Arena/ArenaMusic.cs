using EnemyDefense.Domain;
using Gyroslash.Motion;
using UnityEngine;

namespace Gyroslash.Round
{
    /// <summary>
    /// Dövüşe göre yükselen müzik. Aynı uzunluktaki katmanlar hep birlikte çalar, sadece sesleri açılıp kapanır:
    /// sakin davul → hızlı davul ve pirinç → yaylı ve melodi; son 10 saniyede ve son canda kalp atışı. Menüde ayrı parça.
    /// Oyuncu sersemleyince ve ağır çekimde müzik boğuklaşır.
    /// Sesleri üreten: Tools/ses/uret.py. Seviye: AudioPreferences.MusicVolume.
    /// </summary>
    public sealed class ArenaMusic : MonoBehaviour
    {
        private const float OpenCutoff = 21000f;
        private const float LastSeconds = 10f;

        private static readonly string[] Names = { "music_menu", "music_base", "music_drive", "music_peak", "music_tension" };
        private static readonly float[] Levels = { 0.62f, 0.55f, 0.50f, 0.50f, 0.60f };

        private readonly AudioSource[] _layers = new AudioSource[Names.Length];
        private readonly float[] _gains = new float[Names.Length];
        private readonly FightHeat _heat = new FightHeat();

        private RoundManager _round;
        private AudioLowPassFilter _filter;
        private int _startCount;
        private int _powerFrame = -1;
        private float _duck = 1f;

        public static ArenaMusic Ensure(GameObject host)
        {
            var existing = FindAnyObjectByType<ArenaMusic>();
            if (existing != null) return existing;
            if (host == null) return null;
            // Filtre aynı objedeki bütün sesleri boğar, o yüzden müziğin kendi objesi var.
            var go = new GameObject("ArenaMusic");
            go.transform.SetParent(host.transform, false);
            return go.AddComponent<ArenaMusic>();
        }

        private void Start()
        {
            AudioPreferences.EnsureLoaded();
            _round = FindAnyObjectByType<RoundManager>();
            var startAt = AudioSettings.dspTime + 0.2;
            for (var i = 0; i < Names.Length; i++)
            {
                var clip = Resources.Load<AudioClip>("Hud/Audio/" + Names[i]);
                if (clip == null)
                {
                    Debug.LogError($"[ArenaMusic] Resources/Hud/Audio/{Names[i]} yok (python Tools/ses/uret.py)");
                    continue;
                }
                var source = gameObject.AddComponent<AudioSource>();
                source.clip = clip;
                source.loop = true;
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                source.priority = 16;
                source.volume = 0f;
                source.PlayScheduled(startAt);
                _layers[i] = source;
            }
            _filter = gameObject.AddComponent<AudioLowPassFilter>();
            _filter.cutoffFrequency = OpenCutoff;

            if (_round == null) return;
            _round.SpecialHitTriggered += OnSpecialHit;
            _round.ResultApplied += OnResult;
            _round.PromptCut += OnPromptCut;
            _round.PlayerStruck += OnStruck;
            _round.EnemyFell += KnockOut;
        }

        private void OnDestroy()
        {
            if (_round == null) return;
            _round.SpecialHitTriggered -= OnSpecialHit;
            _round.ResultApplied -= OnResult;
            _round.PromptCut -= OnPromptCut;
            _round.PlayerStruck -= OnStruck;
            _round.EnemyFell -= KnockOut;
        }

        private void OnSpecialHit(bool power, bool guardBreak) => _powerFrame = Time.frameCount;

        private void OnResult(CombatResult result, int points)
        {
            if (result.Outcome == CombatOutcome.Hit) _heat.Add(_powerFrame == Time.frameCount ? 0.18f : 0.11f);
        }

        private void OnPromptCut(QteKind kind, float angle, int points) => _heat.Add(kind == QteKind.Attack ? 0.30f : 0.12f);

        private void OnStruck(StrikeReport report) => _heat.Add(-0.35f);

        private void KnockOut()
        {
            _heat.Add(0.25f);
            _duck = 0.25f;      // gümbürtü ve seyirci öne çıksın
        }

        private void Update()
        {
            var dt = Time.unscaledDeltaTime;
            var model = _round != null ? _round.Model : null;
            var running = model != null && model.State == RoundState.Running;
            if (model != null && model.StartCount != _startCount)
            {
                _startCount = model.StartCount;
                _heat.Reset();
            }
            _heat.Step(Time.deltaTime, running ? model.Combo : 0);

            var last = 0f;
            var heat = _heat.Value;
            if (running)
            {
                if (model.Plan.HasTimeLimit && !model.TargetReached) last = Mathf.Clamp01((LastSeconds + 1f - model.TimeRemaining) / 2f);
                if (model.Player.HealthFraction <= 0.25f) last = Mathf.Max(last, 0.6f);       // can azaldı: kalp atışı duyulsun
                if (model.Plan.IsBoss) heat = Mathf.Max(heat, 0.45f);     // boss'ta davullar baştan açık
            }
            var mix = FightHeat.Mix(running || (model != null && model.State == RoundState.Finished), heat, last);
            _duck = Mathf.MoveTowards(_duck, 1f, 0.5f * dt);
            Fade(0, mix.menu, dt);
            Fade(1, mix.calm, dt);
            Fade(2, mix.drive, dt);
            Fade(3, mix.peak, dt);
            Fade(4, mix.tension, dt);

            var slow = Time.timeScale > 0f && Time.timeScale < 0.9f && CombatImpactFx.IsSlowMotion;
            var cutoff = running && model.InLastStand ? 520f : slow ? 1100f : OpenCutoff;
            var closing = cutoff < _filter.cutoffFrequency;
            var k = 1f - Mathf.Exp(-(closing ? 14f : 4f) * dt);
            _filter.cutoffFrequency = Mathf.Exp(Mathf.Lerp(Mathf.Log(_filter.cutoffFrequency), Mathf.Log(cutoff), k));
        }

        private void Fade(int layer, float target, float dt)
        {
            if (_layers[layer] == null) return;
            // Çabuk yükselir, yavaş iner.
            _gains[layer] = Mathf.MoveTowards(_gains[layer], target, (target > _gains[layer] ? 0.9f : 0.45f) * dt);
            _layers[layer].volume = _gains[layer] * Levels[layer] * _duck * AudioPreferences.MusicVolume;
        }
    }
}
