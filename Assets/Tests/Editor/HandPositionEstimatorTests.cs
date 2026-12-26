using System;
using Gyroslash.Motion;
using NUnit.Framework;
using UnityEngine;

namespace Gyroslash.Tests
{
    /// <summary>Sentetik el hareketleriyle testler. Gerçek telefonun gürültüsünün yerini tutmaz.</summary>
    public class HandPositionEstimatorTests
    {
        [Test]
        public void KolModeliEliBicaginGittigiYoneTasir()
        {
            Assert.That(HandPositionEstimator.ArmOffset(Vector3.forward, 0.35f), Is.EqualTo(Vector3.zero));
            Assert.That(HandPositionEstimator.ArmOffset(Quaternion.Euler(0f, 45f, 0f) * Vector3.forward, 0.35f).x, Is.EqualTo(0.2475f).Within(0.001f));
            Assert.That(HandPositionEstimator.ArmOffset(Quaternion.Euler(-45f, 0f, 0f) * Vector3.forward, 0.35f).y, Is.GreaterThan(0.15f));
        }

        private const float Dt = 0.01f;
        private readonly HandPositionSettings _settings = new HandPositionSettings();

        private void Hold(HandPositionEstimator e, float seconds, Vector3 bias, float angularSpeed = 0f)
        {
            for (var t = 0f; t < seconds; t += Dt)
                e.Step(Dt, bias, Quaternion.identity, Vector3.up * angularSpeed, _settings);
        }

        /// <summary>İnsan eli gibi (minimum jerk) duruştan duruşa hamle.</summary>
        private void Move(HandPositionEstimator e, Vector3 displacement, float seconds, Vector3 bias, Quaternion device)
        {
            for (var t = Dt; t <= seconds + 1e-4f; t += Dt)
            {
                var u = t / seconds;
                var a = displacement * ((60f * u - 180f * u * u + 120f * u * u * u) / (seconds * seconds));
                e.Step(Dt, Quaternion.Inverse(device) * a + bias, device, Vector3.zero, _settings);
            }
        }

        private static readonly Vector3[] Directions = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };

        [Test]
        public void HamleDogruYondeVeYaklasikBoyda([ValueSource(nameof(Directions))] Vector3 dir)
        {
            var e = new HandPositionEstimator();
            var bias = new Vector3(0.15f, -0.1f, 0.1f);
            Hold(e, 2f, bias);
            Move(e, dir * 0.3f, 0.35f, bias, Quaternion.Euler(20f, 70f, -30f));
            if (dir == Vector3.back) dir *= _settings.backRange / 0.3f;   // geriye menzil bilerek kısa
            Assert.That(Vector3.Distance(e.Offset, dir * 0.3f), Is.LessThan(0.09f), e.Offset.ToString("F3"));
        }

        /// <summary>Havada tutulan el: 8-11 Hz titreme, yavaş salınım, sensör gürültüsü. Hiç kımıldamayan masa değil.</summary>
        private void HoldInAir(HandPositionEstimator e, float seconds, Vector3 bias, System.Random random, Action<Vector3> each = null)
        {
            float Noise() => (float)(random.NextDouble() - 0.5) * 0.17f;
            for (var t = 0f; t < seconds; t += Dt)
            {
                var tremor = 0.25f * new Vector3(Mathf.Sin(55f * t), Mathf.Sin(62f * t + 1f), Mathf.Sin(68f * t + 2f));
                var turn = 0.06f * new Vector3(Mathf.Sin(58f * t), Mathf.Sin(65f * t), Mathf.Sin(52f * t))
                           + 0.1f * new Vector3(Mathf.Sin(3f * t), Mathf.Sin(3f * t + 1f), Mathf.Sin(3f * t + 2f));
                e.Step(Dt, bias + tremor + new Vector3(Noise(), Noise(), Noise()), Quaternion.identity, turn, _settings);
                each?.Invoke(e.Offset);
            }
        }

        [Test]
        public void HavadaDuranElKiliciSuzdurmez([Values(0f, 0.3f, 0.6f)] float bias)
        {
            var e = new HandPositionEstimator();
            var random = new System.Random(3);
            HoldInAir(e, 1f, Vector3.right * bias, random);
            var path = 0f;
            var last = e.Offset;
            HoldInAir(e, 30f, Vector3.right * bias, random, o => { path += Vector3.Distance(last, o); last = o; });
            TestContext.WriteLine($"30 saniyede alınan yol: {path * 100f:F1} cm");
            Assert.That(path, Is.LessThan(0.02f));
        }

        [Test]
        public void HamledenSonraOlduguYerdeKalir([ValueSource(nameof(Directions))] Vector3 dir)
        {
            var e = new HandPositionEstimator();
            var random = new System.Random(4);
            HoldInAir(e, 1f, Vector3.zero, random);
            Move(e, dir * 0.3f, 0.35f, Vector3.zero, Quaternion.identity);
            // Sızan yerçekimi hareketten sonra değişir.
            var leak = new Vector3(0.2f, -0.15f, 0.1f);
            HoldInAir(e, 0.4f, leak, random);
            var stopped = e.Offset;
            TestContext.WriteLine($"{dir}: 30 cm hamle → {stopped * 100f} cm");
            HoldInAir(e, 10f, leak, random);
            Assert.That(Vector3.Distance(stopped, e.Offset), Is.LessThan(0.015f), "durduktan sonra süzülme");
            Assert.That(Vector3.Dot(stopped, dir), Is.GreaterThan(dir == Vector3.back ? 0f : 0.15f), "hamle kaybolmamalı");
        }

        [Test]
        public void KenardaKalmazHareketEttikceOrtayaDoner()
        {
            var e = new HandPositionEstimator();
            for (var i = 0; i < 4; i++)
            {
                Move(e, Vector3.right * 0.3f, 0.35f, Vector3.zero, Quaternion.identity);
                Hold(e, 0.5f, Vector3.zero);
            }
            Assert.That(e.Offset.x, Is.GreaterThan(0.2f));
            // Kılıçla sağa sola nişan almak yeter: toplam ~3 saniye, 2 rad/s.
            for (var t = 0f; t < 3f; t += Dt)
                e.Step(Dt, Vector3.zero, Quaternion.identity, Vector3.up * 2f, _settings);
            Assert.That(e.Offset.magnitude, Is.LessThan(0.08f));
        }

        [Test]
        public void SaglaSolaHamlelerdeHataBirikmez()
        {
            var e = new HandPositionEstimator();
            var random = new System.Random(6);
            HoldInAir(e, 1f, Vector3.zero, random);
            for (var i = 0; i < 20; i++)
            {
                var leak = new Vector3((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f, 0f) * 0.4f;
                Move(e, (i % 2 == 0 ? Vector3.right : Vector3.left) * 0.3f, 0.35f, leak, Quaternion.identity);
                HoldInAir(e, 0.5f, leak, random);
            }
            TestContext.WriteLine($"20 hamle sonra: {e.Offset * 100f} cm");
            Assert.That(e.Offset.magnitude, Is.LessThan(0.25f));
        }

        [Test]
        public void DururkenSensorHatasiKaydirmaz()
        {
            var e = new HandPositionEstimator();
            Hold(e, 60f, new Vector3(0.2f, 0.2f, -0.1f));
            Assert.That(e.Offset.magnitude, Is.LessThan(0.01f));
        }

        [Test]
        public void SurekliDonerkenBileMenzilAsilmaz()
        {
            var e = new HandPositionEstimator();
            Hold(e, 60f, new Vector3(3f, 0f, 0f), 5f);
            Assert.That(e.Offset.magnitude, Is.LessThanOrEqualTo(_settings.maxRange + 1e-4f));
        }

        /// <summary>Telefonu bilek/dirsek/omuz etrafında çevir (yarıçap metre), sonra dur. En büyük kaymayı ve durduktan sonraki yolu verir.</summary>
        private (float peak, float after) Swing(float radius, float degrees, float seconds)
        {
            var e = new HandPositionEstimator();
            Hold(e, 1f, Vector3.zero);
            float peak = 0f, after = 0f;
            for (var t = Dt; t <= seconds + 1f; t += Dt)
            {
                var u = Mathf.Min(t / seconds, 1f);
                var arc = degrees * Mathf.Deg2Rad;
                var angle = arc * (u * u * u * (10f - 15f * u + 6f * u * u) - 0.5f);
                var speed = arc * 30f * u * u * (1f - u) * (1f - u) / seconds;
                var angularAcceleration = arc * (60f * u - 180f * u * u + 120f * u * u * u) / (seconds * seconds);
                // Telefon-yerel: +Z yarıçap boyunca dışarı, +X gidiş yönü.
                var a = new Vector3(angularAcceleration * radius, 0f, -speed * speed * radius);
                var before = e.Offset;
                e.Step(Dt, a, Quaternion.Euler(0f, angle * Mathf.Rad2Deg, 0f), Vector3.up * speed, _settings);
                peak = Mathf.Max(peak, e.Offset.magnitude);
                if (t > seconds) after += Vector3.Distance(before, e.Offset);
            }
            return (peak, after);
        }

        [TestCase(0.12f, 90f, 0.25f, TestName = "SavurmaKabzayiKaydirmaz_Bilek")]
        [TestCase(0.35f, 80f, 0.30f, TestName = "SavurmaKabzayiKaydirmaz_Dirsek")]
        [TestCase(0.60f, 70f, 0.35f, TestName = "SavurmaKabzayiKaydirmaz_Omuz")]
        public void SavurmaKabzayiKaydirmaz(float radius, float degrees, float seconds)
        {
            var (peak, after) = Swing(radius, degrees, seconds);
            Assert.That(peak, Is.LessThan(0.13f), "savururken kayma");
            Assert.That(after, Is.LessThan(0.13f), "el durduktan sonra süzülme");
        }

        [Test]
        public void PaketKaybindaUcmaz()
        {
            var e = new HandPositionEstimator();
            Move(e, Vector3.right * 0.3f, 0.35f, Vector3.zero, Quaternion.identity);
            var before = e.Offset;
            e.Step(2f, new Vector3(30f, 0f, 0f), Quaternion.identity, Vector3.up * 5f, _settings);
            Assert.That(Vector3.Distance(before, e.Offset), Is.LessThan(0.1f));
        }
    }
}
