using System;
using Gyroslash.Motion;
using NUnit.Framework;
using UnityEngine;

namespace Gyroslash.Tests
{
    public class HapticsTests
    {
        private const float Dt = 0.01f;

        [Test]
        public void DesenlerTelefonunSinirlarinaUyar()
        {
            foreach (HapticKind kind in Enum.GetValues(typeof(HapticKind)))
            {
                var p = HapticPattern.For(kind);
                if (kind == HapticKind.None) { Assert.That(p, Is.Null); continue; }
                Assert.That(p.Ms.Length, Is.EqualTo(p.Strength.Length).And.InRange(1, 16), kind.ToString());
                Assert.That(p.Ms, Is.All.InRange(1, 1000), kind.ToString());
                Assert.That(p.Strength, Is.All.InRange(0, 255), kind.ToString());
                if (kind != HapticKind.PlayerHit) Assert.That(p.TotalMs, Is.LessThanOrEqualTo(300), kind.ToString());
            }
        }

        [Test]
        public void MesajProtokoldekiGibi() =>
            Assert.That(HapticPattern.For(HapticKind.Block).ToJson(), Is.EqualTo("{\"type\":\"v\",\"ms\":[30,25,30],\"amp\":[220,0,120]}"));

        [Test]
        public void AyniKaredeEnOnemlisiCalar()
        {
            var q = new HapticQueue();
            q.Add(HapticKind.GuardBreak);
            q.Add(HapticKind.Hit);
            Assert.That(q.Take(0), Is.SameAs(HapticPattern.For(HapticKind.GuardBreak)));
            Assert.That(q.Take(1), Is.Null);
        }

        [Test]
        public void KucukTitresimBuyuguKesmezAmaSonraCalar()
        {
            var q = new HapticQueue();
            q.Add(HapticKind.PlayerHit);
            Assert.That(q.Take(0), Is.Not.Null);
            q.Add(HapticKind.Block);
            Assert.That(q.Take(100), Is.Null);
            q.Add(HapticKind.Block);
            Assert.That(q.Take(600), Is.SameAs(HapticPattern.For(HapticKind.Block)));
        }

        /// <summary>
        /// Titreşim ivmeye 4 m/s² sallantı, dönüşe 0.4 rad/s gürültü katarsa tek savurma tek kalmalı.
        /// Genlikler tahmin; 200 Hz örnekleme motorun frekansını başka bir frekans gibi gösterebildiği için hepsi denenir.
        /// </summary>
        [Test]
        public void VurusTitresimiSahteSavurmaUretmez(
            [Values(HapticKind.Block, HapticKind.Hit, HapticKind.PowerHit, HapticKind.Parry, HapticKind.GuardBreak, HapticKind.KnockOut)] HapticKind kind,
            [Values(8f, 14f, 23f, 37f, 49f)] float hertz,
            [Values(0f, 90f)] float phase)
        {
            Assert.That(CountSwings(HapticPattern.For(kind).TotalMs, hertz, phase, true), Is.EqualTo(1));
        }

        [Test]
        public void DururkenTitresimSavurmaBaslatmaz([Values(8f, 14f, 23f, 37f, 49f)] float hertz, [Values(0f, 90f)] float phase)
        {
            Assert.That(CountSwings(300, hertz, phase, false), Is.EqualTo(0));
        }

        /// <summary>Duruş, istenirse sağa savurma, savurmanın ortasında titreşim, sonra duruş. AttackDetector'daki hesabın aynısı.</summary>
        private static int CountSwings(int buzzMs, float hertz, float phase, bool swing)
        {
            var settings = new HandPositionSettings();
            var hand = new HandPositionEstimator();
            var tracker = new SwingTracker
            {
                Settings = new SwingSettings { startSpeed = 3.2f, endSpeed = 2.2f, minDurationMs = 80, cooldownMs = 150, activeIntervalMs = 50, maxDurationMs = 1500 }
            };
            var started = 0;
            tracker.Emitted += p => { if (p == SwingPhase.Started) started++; };

            const float swingAt = 0.5f, swingSeconds = 0.3f, peak = 10f;
            const float buzzAt = swingAt + swingSeconds / 2f;
            var yaw = -0.5f * peak * swingSeconds * 0.5f;
            var previousOmega = 0f;
            for (var t = 0f; t < 2f; t += Dt)
            {
                var omega = swing && t >= swingAt && t < swingAt + swingSeconds
                    ? peak * Mathf.Sin(Mathf.PI * (t - swingAt) / swingSeconds) : 0f;
                yaw += omega * Dt;
                var rotation = Quaternion.Euler(0f, yaw * Mathf.Rad2Deg, 0f);
                // Dirsekten savrulan telefonun gerçek ivmesi: teğet + merkezcil.
                var acceleration = new Vector3((omega - previousOmega) / Dt, 0f, -omega * omega) * settings.forearmLength;
                previousOmega = omega;

                var angular = Vector3.up * omega;
                if (t >= buzzAt && t < buzzAt + buzzMs / 1000f)
                {
                    var shake = Mathf.Sin(2f * Mathf.PI * hertz * (t - buzzAt) + phase * Mathf.Deg2Rad);
                    acceleration += new Vector3(1f, 0.6f, 0.3f).normalized * (4f * shake);
                    angular += new Vector3(0.6f, 0.6f, 0.5f).normalized * (0.4f * shake);
                }

                hand.Step(Dt, acceleration, rotation, angular, settings);
                var blade = rotation * Vector3.forward;
                var tip = Vector3.Cross(rotation * angular, blade);
                var slide = hand.Velocity * 2.5f;
                if (slide.sqrMagnitude > tip.sqrMagnitude) tip = slide;
                tracker.Step((long)(t * 1000f), tip, blade, Quaternion.identity);
            }
            return started;
        }
    }
}
