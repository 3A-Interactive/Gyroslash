using Gyroslash.Motion;
using NUnit.Framework;
using UnityEngine;

namespace Gyroslash.Tests
{
    /// <summary>Sentetik el hareketleriyle testler. Gerçek telefonun gürültüsünün yerini tutmaz.</summary>
    public class HandPositionEstimatorTests
    {
        private const float Dt = 0.01f;
        private readonly HandPositionSettings _settings = new HandPositionSettings();

        private void Hold(HandPositionEstimator e, float seconds, Vector3 bias, float angularSpeed = 0f)
        {
            for (var t = 0f; t < seconds; t += Dt)
                e.Step(Dt, bias, Quaternion.identity, angularSpeed, _settings);
        }

        /// <summary>İnsan eli gibi (minimum jerk) duruştan duruşa hamle.</summary>
        private void Move(HandPositionEstimator e, Vector3 displacement, float seconds, Vector3 bias, Quaternion device)
        {
            for (var t = Dt; t <= seconds + 1e-4f; t += Dt)
            {
                var u = t / seconds;
                var a = displacement * ((60f * u - 180f * u * u + 120f * u * u * u) / (seconds * seconds));
                e.Step(Dt, Quaternion.Inverse(device) * a + bias, device, 1f, _settings);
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
            Hold(e, 3f, Vector3.zero);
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

        [Test]
        public void PaketKaybindaUcmaz()
        {
            var e = new HandPositionEstimator();
            Move(e, Vector3.right * 0.3f, 0.35f, Vector3.zero, Quaternion.identity);
            var before = e.Offset;
            e.Step(2f, new Vector3(30f, 0f, 0f), Quaternion.identity, 5f, _settings);
            Assert.That(Vector3.Distance(before, e.Offset), Is.LessThan(0.1f));
        }
    }
}
