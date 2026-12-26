using System;
using System.Collections.Generic;
using Gyroslash.Motion;
using NUnit.Framework;
using UnityEngine;
using Random = System.Random;

namespace Gyroslash.Tests
{
    /// <summary>Sentetik savurmalar ve Wi-Fi duraklamaları. Gerçek telefonun yerini tutmaz.</summary>
    public class SwordMotionSmootherTests
    {
        private const double Latency = 0.004;

        /// <summary>İki yana savurma: ±60°, en hızlı anda ~11 rad/s.</summary>
        private static Quaternion Truth(double t) => Quaternion.Euler(20f, 60f * (float)Math.Sin(t * 10.5), 0f);

        private static Vector3 Omega(double t)
        {
            const double h = 0.0005;
            (Quaternion.Inverse(Truth(t - h)) * Truth(t + h)).ToAngleAxis(out var angle, out var axis);
            if (angle > 180f) angle -= 360f;
            return axis * (angle * Mathf.Deg2Rad / (float)(2 * h));
        }

        /// <summary>Paketlerin varış anları. bursty: ağ ara ara 20-75 ms susar, birikenler birden gelir.</summary>
        private static List<(double sent, double arrived)> Packets(bool bursty)
        {
            var random = new Random(5);
            var packets = new List<(double, double)>();
            double stallFrom = 0.2, stallTo = 0.25;
            for (var t = 0.0; t < 10.0; t += 0.01)
            {
                while (t + Latency > stallTo)
                {
                    stallFrom = stallTo - 0.16 * Math.Log(1.0 - random.NextDouble());
                    stallTo = stallFrom + 0.02 + 0.055 * random.NextDouble();
                }
                var arrival = t + Latency;
                packets.Add((t, bursty && arrival > stallFrom ? stallTo : arrival));
            }
            return packets;
        }

        /// <summary>error: gösterilen ile elin farkı; jump: karedeki dönüşün elinkinden en büyük sapması. İkisi de derece.</summary>
        private static (float error, float jump) Run(bool bursty, bool smooth, double fps)
        {
            var packets = Packets(bursty);
            var smoother = new SwordMotionSmoother();
            var next = 0;
            double squares = 0;
            float jump = 0f;
            var frames = 0;
            Quaternion raw = Quaternion.identity, previous = Quaternion.identity;
            for (var now = 0.05; now < 9.5; now += 1.0 / fps)
            {
                var latest = -1;
                while (next < packets.Count && packets[next].arrived <= now)
                {
                    smoother.ObserveClock(now, (long)Math.Round(packets[next].sent * 1000));
                    latest = next++;
                }
                if (latest >= 0)
                {
                    var sent = packets[latest].sent;
                    raw = Truth(sent);
                    smoother.SetSample(now, (long)Math.Round(sent * 1000), raw, Omega(sent), Vector3.zero, Vector3.zero);
                }
                else smoother.Advance(now);

                var shown = smooth ? smoother.Rotation : raw;
                if (now > 1.0)
                {
                    var error = Quaternion.Angle(shown, Truth(now - Latency));
                    squares += error * error;
                    frames++;
                    var hand = Quaternion.Angle(Truth(now - Latency), Truth(now - Latency - 1.0 / fps));
                    jump = Mathf.Max(jump, Mathf.Abs(Quaternion.Angle(shown, previous) - hand));
                }
                previous = shown;
            }
            return ((float)Math.Sqrt(squares / frames), jump);
        }

        [Test]
        public void WifiTakilincaSicramaAzalirKilicGeriKalmaz([Values(60.0, 144.0)] double fps)
        {
            var raw = Run(true, false, fps);
            var smooth = Run(true, true, fps);
            TestContext.WriteLine($"ham: hata {raw.error:F1}° sıçrama {raw.jump:F1}°  |  yeni: hata {smooth.error:F1}° sıçrama {smooth.jump:F1}°");
            Assert.That(smooth.jump, Is.LessThan(raw.jump * 0.6f));
            Assert.That(smooth.error, Is.LessThan(raw.error));
        }

        [Test]
        public void AgDuzgunkenDeGecikmeEklemez([Values(60.0, 144.0)] double fps)
        {
            var raw = Run(false, false, fps);
            var smooth = Run(false, true, fps);
            TestContext.WriteLine($"ham: hata {raw.error:F1}° sıçrama {raw.jump:F1}°  |  yeni: hata {smooth.error:F1}° sıçrama {smooth.jump:F1}°");
            Assert.That(smooth.error, Is.LessThan(raw.error));
            Assert.That(smooth.jump, Is.LessThan(raw.jump));
        }

        [Test]
        public void VeriKesilinceKilicDurur()
        {
            var s = new SwordMotionSmoother();
            s.ObserveClock(1.0, 5000);
            s.SetSample(1.0, 5000, Quaternion.identity, Vector3.up * 10f, Vector3.zero, Vector3.zero);
            s.Advance(1.2);
            var stopped = s.Rotation;
            s.Advance(4.0);
            Assert.That(Quaternion.Angle(stopped, s.Rotation), Is.LessThan(0.1f));
            Assert.That(Quaternion.Angle(Quaternion.identity, stopped), Is.LessThan(35f));
        }

        [Test]
        public void DuranTelefonKilictaTitremez()
        {
            var s = new SwordMotionSmoother();
            var pose = Quaternion.Euler(15f, 40f, 5f);
            for (var i = 0; i < 100; i++)
            {
                s.ObserveClock(i * 0.013, i * 13);
                s.SetSample(i * 0.013, i * 13, pose, Vector3.zero, Vector3.zero, Vector3.zero);
            }
            Assert.That(Quaternion.Angle(s.Rotation, pose), Is.LessThan(0.05f));
        }

        [Test]
        public void BaskaTelefonBaglanincaEskiSaatKarismaz()
        {
            var s = new SwordMotionSmoother();
            s.ObserveClock(10.0, 900000);
            s.SetSample(10.0, 900000, Quaternion.identity, Vector3.zero, Vector3.zero, Vector3.zero);
            s.ObserveClock(10.1, 200);
            s.SetSample(10.1, 200, Quaternion.identity, Vector3.up * 10f, Vector3.zero, Vector3.zero);
            s.Advance(10.1);
            Assert.That(Quaternion.Angle(s.Rotation, Quaternion.identity), Is.LessThan(0.5f), "yaşı sıfır olan örnekle ileri gidilmemeli");
            s.Advance(10.12);
            Assert.That(Quaternion.Angle(s.Rotation, Quaternion.identity), Is.GreaterThan(5f));
        }
    }
}
