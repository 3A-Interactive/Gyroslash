using System;
using UnityEngine;

namespace Gyroslash.Phone
{
    /// <summary>
    /// Telefon ile PC arasındaki tek JSON mesajı (plans/02-PROTOKOL.md).
    /// JsonUtility bu sınıfı doğrudan okuyup yazabilir; bu yüzden alanlar public ve [Serializable].
    /// Mesajda olmayan alanlar varsayılan değerde kalır (q ve g null olabilir).
    /// </summary>
    [Serializable]
    public class PhonePacket
    {
        public const string TypeHello = "hello";
        public const string TypeSample = "s";
        public const string TypeRecenter = "recenter";
        public const string TypeAck = "ack";

        public string type;
        public string device;
        public long seq;
        public long t;

        /// <summary>Yönelim quaternion'u, Android koordinatlarında, sıra [x, y, z, w].</summary>
        public float[] q;

        /// <summary>Açısal hız, rad/s, Android telefon koordinatlarında [x, y, z].</summary>
        public float[] g;

        /// <summary>
        /// Yerçekimi çıkarılmış ivme, m/s², Android telefon koordinatlarında [x, y, z].
        /// Eski uygulama yollamaz; o zaman kılıç sadece döner.
        /// </summary>
        public float[] a;

        /// <summary>
        /// Joystick [x, y]: x ekranın sağı, y telefonun üst kenarı, en fazla 1 uzunlukta.
        /// Eski uygulama yollamaz; o zaman oyuncu yürümez, gerisi aynı çalışır.
        /// </summary>
        public float[] j;
    }

    /// <summary>
    /// Alıcının ana thread'e verdiği tek örnek. struct olduğu için kopyalanarak taşınır,
    /// thread'ler arasında paylaşılan bir nesne olmaz.
    /// </summary>
    public struct PhoneSample
    {
        public long Seq;
        public long PhoneTimeMs;
        public double ReceivedAtMs;   // PC'deki alım anı (PhoneReceiver saatine göre)
        public float Qx, Qy, Qz, Qw;  // Android koordinatları
        public float Gx, Gy, Gz;      // Android koordinatları, rad/s
        public bool HasAcceleration;
        public float Ax, Ay, Az;      // Android koordinatları, m/s², yerçekimsiz
        public Vector2 Stick;         // joystick; telefon yollamıyorsa sıfır
    }
}
