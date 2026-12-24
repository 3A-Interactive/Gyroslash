using System;
using System.Collections.Generic;
using Gyroslash.Motion;
using NUnit.Framework;
using UnityEngine;

namespace Gyroslash.Tests
{
    /// <summary>
    /// Savuruş yönü testleri. Bıçak, ekran merkezinden (ileri) geçen bir yay üzerinde hareket ettirilir;
    /// yönün düşmanın önünden geçerkenki yön çıkması beklenir (0° = sağa, 90° = yukarı).
    /// </summary>
    public class SwingTrackerTests
    {
        private struct Swing { public long Id; public SwingPhase Phase; public float Angle; public float Confidence; public float Theta; }

        /// <summary>Verilen yönde, yay boyunca a → b derece (0 = tam ileri) hareketleri sırayla oynatır.</summary>
        private static List<Swing> Play(float swingAngle, float fps, params (float from, float to, float seconds)[] moves)
        {
            var tracker = new SwingTracker
            {
                Settings = new SwingSettings
                {
                    startSpeed = 4f, endSpeed = 2.5f, minDurationMs = 80,
                    cooldownMs = 150, activeIntervalMs = 50, maxDurationMs = 1500,
                }
            };
            var log = new List<Swing>();
            var thetaDeg = 0f;
            tracker.Emitted += p => log.Add(new Swing
            {
                Id = tracker.SwingId, Phase = p, Angle = tracker.SwingAngle, Confidence = tracker.Confidence,
                Theta = thetaDeg
            });

            var rad = swingAngle * Mathf.Deg2Rad;
            var dir = new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f);
            var axis = Vector3.Cross(Vector3.forward, dir);   // bu eksende + dönüş, ileri bakan bıçağı dir yönüne götürür
            var time = 0f;
            foreach (var (from, to, seconds) in moves)
            {
                var frames = Mathf.RoundToInt(seconds * fps);
                for (var i = 0; i < frames; i++)
                {
                    // İnsan hareketi gibi: yumuşak kalkış ve duruş.
                    var u = (i + 0.5f) / frames;
                    var theta = Mathf.Lerp(from, to, u * u * (3f - 2f * u)) * Mathf.Deg2Rad;
                    thetaDeg = theta * Mathf.Rad2Deg;
                    var rate = (to - from) * Mathf.Deg2Rad * 6f * u * (1f - u) / seconds;
                    var blade = Mathf.Cos(theta) * Vector3.forward + Mathf.Sin(theta) * dir;
                    time += 1f / fps;
                    tracker.Step((long)(time * 1000f), Vector3.Cross(axis * rate, blade), blade, Quaternion.identity);
                }
            }
            return log;
        }

        private static readonly float[] Angles = { 0f, 45f, 90f, 135f, 180f, 225f, 270f, 315f };

        private static void AssertAngle(float expected, float actual, string what) =>
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(expected, actual)), Is.LessThan(15f), $"{what}: beklenen {expected}°, çıkan {actual:0}°");

        [Test]
        public void OndenBaslayanSavurusDogruYonVerir([ValueSource(nameof(Angles))] float angle)
        {
            var log = Play(angle, 60f, (-50f, 50f, 0.2f));
            AssertAngle(angle, log[0].Angle, "Started");
            AssertAngle(angle, log[log.Count - 1].Angle, "Ended");
        }

        /// <summary>Kılıç omzun arkasına kurulmuş (120°). Uç önce ekranda ters yöne gider.</summary>
        [Test]
        public void ArkadanGelenSavurusTersYonVermez([ValueSource(nameof(Angles))] float angle)
        {
            var log = Play(angle, 60f, (-130f, 60f, 0.35f));
            Assert.That(log, Is.Not.Empty);
            AssertAngle(angle, log[0].Angle, "Started");
            Assert.That(log[0].Confidence, Is.GreaterThanOrEqualTo(0.5f), "Düşman düşük güvenli saldırıyı savunmaz");
        }

        /// <summary>Hızlı geri çekip hemen vurma: vuruş ayrı ve kendi yönünde bir saldırı olmalı.</summary>
        [Test]
        public void HizliGeriCekmeVurusunYonunuBozmaz([ValueSource(nameof(Angles))] float angle, [Values(30f, 60f, 144f)] float fps)
        {
            var log = Play(angle, fps, (0f, -60f, 0.2f), (-60f, 60f, 0.2f));
            var starts = log.FindAll(s => s.Phase == SwingPhase.Started);
            Assert.That(starts.Count, Is.EqualTo(2), "geri çekme ve vuruş iki ayrı saldırı");
            AssertAngle(angle, starts[1].Angle, "Vuruş Started");
            Assert.That(starts[1].Theta, Is.LessThan(-15f), "vuruş, kılıç düşmana varmadan algılanmalı");
            AssertAngle(angle, log[log.Count - 1].Angle, "Vuruş Ended");
        }

        /// <summary>Vuruş yayı düşmanın önünden geçip öbür omzun arkasında biterse tek saldırı kalmalı.</summary>
        [Test]
        public void ArkadaBitenSavurusBolunmez([ValueSource(nameof(Angles))] float angle)
        {
            var log = Play(angle, 60f, (-60f, 140f, 0.35f));
            Assert.That(log.FindAll(s => s.Phase == SwingPhase.Started).Count, Is.EqualTo(1));
            AssertAngle(angle, log[log.Count - 1].Angle, "Ended");
        }
    }
}
