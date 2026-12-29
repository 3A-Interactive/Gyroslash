using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Gyroslash.Enemy
{
    /// <summary>
    /// Bir modelin kliplerini karıştırır. Hangi hareketin kaçıncı saniyede olduğunu dışarısı söyler, çünkü saldırının
    /// saati dövüş kurallarındadır; burası yalnızca aradaki geçişi yumuşatır. Darbe sarsıntısı kliplerin üstüne eklenir,
    /// böylece düşman diz çökmüşken de saldırırken de sarsılır.
    /// </summary>
    public sealed class EnemyMotion
    {
        private const float FlinchStiffness = 150f;
        private const float FlinchDamping = 15f;

        private readonly Animator _animator;
        private readonly PlayableGraph _graph;
        private readonly AnimationMixerPlayable _mixer;
        private readonly List<AnimationClip> _clips = new List<AnimationClip>();
        private readonly List<AnimationClipPlayable> _inputs = new List<AnimationClipPlayable>();
        private readonly List<float> _weights = new List<float>();
        private readonly Transform _hips, _spine, _chest, _head;
        private int _current = -1;
        private float _time;
        private Vector3 _flinch, _flinchVelocity;   // dünya ekseni × derece

        public Animator Animator => _animator;

        public EnemyMotion(EnemyModel model)
        {
            _animator = model.animator;
            _animator.enabled = true;
            _animator.applyRootMotion = false;
            _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            _hips = Bone("Hips");
            _spine = Bone("Spine");
            _chest = Bone("Chest");
            _head = Bone("Head");

            _graph = PlayableGraph.Create("Düşman " + model.name);
            _graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            _mixer = AnimationMixerPlayable.Create(_graph, 0);
            AnimationPlayableOutput.Create(_graph, "Gövde", _animator).SetSourcePlayable(_mixer);
            _graph.Play();
        }

        public void Dispose()
        {
            if (_graph.IsValid()) _graph.Destroy();
        }

        /// <summary>Önceki pozu unut: yeni düşman eskisinin duruşundan süzülerek gelmesin.</summary>
        public void Reset()
        {
            _current = -1;
            _flinch = _flinchVelocity = Vector3.zero;
            for (var i = 0; i < _weights.Count; i++) _weights[i] = 0f;
        }

        /// <summary>clip'in time saniyesini göster. fade: önceki hareketten geçiş süresi.</summary>
        public void Show(AnimationClip clip, float time, float fade)
        {
            if (clip == null) return;
            var first = _current < 0;
            var same = !first && _clips[_current] == clip;
            // Aynı hareket baştan başladıysa (üst üste iki vuruş) ikinci kopyaya geç ki poz sıçramasın.
            var restarted = same && !clip.isLooping && time < _time - 0.1f;
            var index = same && !restarted ? _current : IndexOf(clip, restarted ? _current : -1);
            _time = time;
            _current = index;
            _inputs[index].SetTime(clip.isLooping ? Mathf.Repeat(time, clip.length) : Mathf.Clamp(time, 0f, clip.length));

            var step = first || fade <= 0f ? 1f : Time.deltaTime / fade;
            var total = 0f;
            for (var i = 0; i < _weights.Count; i++)
            {
                _weights[i] = Mathf.MoveTowards(_weights[i], i == index ? 1f : 0f, step);
                total += _weights[i];
            }
            for (var i = 0; i < _weights.Count; i++) _mixer.SetInputWeight(i, _weights[i] / Mathf.Max(total, 0.0001f));
        }

        /// <summary>Gövdeyi push yönüne savur. push dünya yönü, power 0-1.</summary>
        public void Flinch(Vector3 push, float power)
        {
            var axis = Vector3.Cross(Vector3.up, Vector3.ProjectOnPlane(push, Vector3.up));
            _flinchVelocity += axis * Mathf.Lerp(190f, 420f, power);
        }

        /// <summary>Bütün pozu bu karede kemiklere yaz.</summary>
        public void Apply(float dt)
        {
            _graph.Evaluate(0f);

            // Takılan karede yay patlamasın.
            for (var left = Mathf.Min(dt, 0.1f); left > 0f; left -= 0.01f)
            {
                var h = Mathf.Min(left, 0.01f);
                _flinchVelocity += (-FlinchStiffness * _flinch - FlinchDamping * _flinchVelocity) * h;
                _flinch += _flinchVelocity * h;
            }
            if (_flinch.sqrMagnitude < 0.01f) return;
            Turn(_hips, 0.20f);
            Turn(_spine, 0.45f);
            Turn(_chest, 0.55f);
            Turn(_head, 0.50f);
        }

        private void Turn(Transform bone, float share)
        {
            if (bone == null) return;
            bone.rotation = Quaternion.AngleAxis(_flinch.magnitude * share, _flinch) * bone.rotation;
        }

        private Transform Bone(string name)
        {
            foreach (var bone in _animator.GetComponentsInChildren<Transform>(true))
                if (bone.name == name) return bone;
            return null;
        }

        /// <summary>Klibin karıştırıcıdaki yeri; except dışındaki ilk kopyası, yoksa yenisi.</summary>
        private int IndexOf(AnimationClip clip, int except)
        {
            for (var i = 0; i < _clips.Count; i++)
                if (i != except && _clips[i] == clip) return i;
            var input = AnimationClipPlayable.Create(_graph, clip);
            input.SetSpeed(0);
            _clips.Add(clip);
            _inputs.Add(input);
            _weights.Add(0f);
            _mixer.AddInput(input, 0);
            return _clips.Count - 1;
        }
    }
}
