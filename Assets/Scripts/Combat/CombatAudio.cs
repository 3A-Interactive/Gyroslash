using System.Collections.Generic;
using EnemyDefense.Domain;
using UnityEngine;

namespace Gyroslash.Combat
{
    /// <summary>
    /// Savaş sesleri: saldırı başlayınca "vuuş", sonuç HIT ise vuruş, BLOCKED ise metal çınlaması.
    /// Her listeden rastgele biri çalar (hep aynı ses sıkıcı olmasın). Listeleri Inspector'dan değiştir.
    ///
    /// Sword Sound Pack dosyalarının başında 0.1-0.4 sn sessizlik var; olduğu gibi çalınca ses geç gelir.
    /// O yüzden her klibin ilk duyulur örneğini bir kere bulup oradan başlatıyoruz.
    /// </summary>
    public class CombatAudio : MonoBehaviour
    {
        public AttackDetector detector;
        public EnemyDefenseLink defense;

        public AudioClip[] swingClips;
        public AudioClip[] hitClips;
        public AudioClip[] blockClips;

        [Range(0f, 1f)] public float volume = 0.8f;

        private readonly AudioSource[] _sources = new AudioSource[4];
        private int _next;
        private readonly Dictionary<AudioClip, float> _startOffset = new Dictionary<AudioClip, float>();

        private void Start()
        {
            if (detector == null) detector = FindAnyObjectByType<AttackDetector>();
            if (defense == null) defense = FindAnyObjectByType<EnemyDefenseLink>();

            for (var i = 0; i < _sources.Length; i++)
            {
                var s = gameObject.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 0f; // 2D: oyuncunun elindeki kılıç
                _sources[i] = s;
            }

            Prewarm(swingClips);
            Prewarm(hitClips);
            Prewarm(blockClips);

            if (detector != null) detector.AttackEmitted += OnAttack;
            if (defense != null) defense.CombatResolved += OnResult;
        }

        private void Prewarm(AudioClip[] clips)
        {
            if (clips == null) return;
            for (var i = 0; i < clips.Length; i++)
                if (clips[i] != null) StartOffset(clips[i]);
        }

        private void OnDestroy()
        {
            if (detector != null) detector.AttackEmitted -= OnAttack;
            if (defense != null) defense.CombatResolved -= OnResult;
        }

        private void OnAttack(AttackEvent e)
        {
            if (e.Phase == AttackPhase.Started)
                Play(swingClips, 0.5f + 0.5f * e.Speed);
        }

        private void OnResult(CombatResult r)
        {
            if (r.Outcome == CombatOutcome.Hit) Play(hitClips, 1f);
            else if (r.Outcome == CombatOutcome.Blocked) Play(blockClips, 1f);
        }

        private void Play(AudioClip[] clips, float loudness)
        {
            if (clips == null || clips.Length == 0) return;
            var clip = clips[Random.Range(0, clips.Length)];
            if (clip == null) return;

            var s = _sources[_next];
            _next = (_next + 1) % _sources.Length;
            s.clip = clip;
            s.volume = volume * loudness;
            s.pitch = Random.Range(0.95f, 1.05f);
            s.time = StartOffset(clip);
            s.Play();
        }

        /// <summary>Klibin başındaki sessizliği atlamak için ilk duyulur örneğin zamanı (sn).</summary>
        private float StartOffset(AudioClip clip)
        {
            if (_startOffset.TryGetValue(clip, out var t)) return t;
            t = 0f;
            var data = new float[clip.samples * clip.channels];
            if (clip.GetData(data, 0))
            {
                var peak = 0f;
                foreach (var v in data) peak = Mathf.Max(peak, Mathf.Abs(v));
                var threshold = peak * 0.05f;
                for (var i = 0; i < data.Length; i++)
                {
                    if (Mathf.Abs(data[i]) > threshold)
                    {
                        t = Mathf.Max(0f, (float)(i / clip.channels) / clip.frequency - 0.01f);
                        break;
                    }
                }
            }
            _startOffset[clip] = t;
            return t;
        }
    }
}
