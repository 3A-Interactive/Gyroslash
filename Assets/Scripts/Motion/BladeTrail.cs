using System.Collections.Generic;
using UnityEngine;

namespace Gyroslash.Motion
{
    /// <summary>
    /// Kılıcın geçtiği yüzey: bıçağın dibini ve ucunu her karede kaydeder, aradaki alanı yumuşak bir şerit olarak verir.
    /// Kareler arası boşluk Catmull-Rom ile doldurulur; hızlı savurmada iz köşeli görünmesin.
    /// </summary>
    public sealed class BladeTrail
    {
        private struct Sample
        {
            public Vector3 hilt;
            public Vector3 tip;
            public float time;
            public bool starts;   // yeni bir kesik: öncekiyle birleştirme
        }

        public const int Subdivisions = 4;

        private readonly List<Sample> _samples = new List<Sample>();
        private readonly float _life;
        private bool _wasCutting;

        public BladeTrail(float lifeSeconds)
        {
            _life = Mathf.Max(0.01f, lifeSeconds);
        }

        public int SampleCount => _samples.Count;

        public void Clear()
        {
            _samples.Clear();
            _wasCutting = false;
        }

        public void Step(float now, bool cutting, Vector3 hilt, Vector3 tip)
        {
            if (cutting) _samples.Add(new Sample { hilt = hilt, tip = tip, time = now, starts = !_wasCutting });
            _wasCutting = cutting;

            var dead = 0;
            while (dead < _samples.Count && now - _samples[dead].time >= _life) dead++;
            if (dead > 0) _samples.RemoveRange(0, dead);
        }

        /// <summary>
        /// Şeridin köşeleri: her satır iki köşe (dip, uç). fresh: 1 yeni, 0 sönmek üzere.
        /// </summary>
        public void Build(float now, List<Vector3> vertices, List<float> fresh, List<int> triangles)
        {
            vertices.Clear();
            fresh.Clear();
            triangles.Clear();
            for (var i = 0; i + 1 < _samples.Count; i++)
            {
                var b = _samples[i];
                var c = _samples[i + 1];
                if (c.starts) continue;
                var a = i > 0 && !b.starts ? _samples[i - 1] : b;
                var d = i + 2 < _samples.Count && !_samples[i + 2].starts ? _samples[i + 2] : c;

                for (var s = 0; s <= Subdivisions; s++)
                {
                    var t = s / (float)Subdivisions;
                    var row = vertices.Count;
                    vertices.Add(CatmullRom(a.hilt, b.hilt, c.hilt, d.hilt, t));
                    vertices.Add(CatmullRom(a.tip, b.tip, c.tip, d.tip, t));
                    var f = Mathf.Clamp01(1f - (now - Mathf.Lerp(b.time, c.time, t)) / _life);
                    fresh.Add(f);
                    fresh.Add(f);
                    if (s == 0) continue;
                    triangles.Add(row - 2);
                    triangles.Add(row - 1);
                    triangles.Add(row);
                    triangles.Add(row);
                    triangles.Add(row - 1);
                    triangles.Add(row + 1);
                }
            }
        }

        private static Vector3 CatmullRom(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
        {
            var t2 = t * t;
            var t3 = t2 * t;
            return 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t2 + (3f * b - a - 3f * c + d) * t3);
        }
    }
}
