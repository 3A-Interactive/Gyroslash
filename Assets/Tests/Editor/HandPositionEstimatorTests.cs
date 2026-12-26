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
            Assert.That(Vector3.Distance(e.Offset, dir * 0.3f), Is.LessThan(0.09f), e.Offset.ToString("F3"));
        }

        [Test]
        public void DuruncaMerkezeDoner()
        {
            var e = new HandPositionEstimator();
            Move(e, Vector3.right * 0.3f, 0.35f, Vector3.zero, Quaternion.identity);
            Hold(e, 10f, Vector3.zero);
            Assert.That(e.Offset.magnitude, Is.LessThan(0.01f));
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
