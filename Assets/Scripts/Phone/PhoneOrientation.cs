using UnityEngine;

namespace Gyroslash.Phone
{
    /// <summary>
    /// Android ↔ Unity koordinat dönüşümleri.
    ///
    /// Android (sağ el):  telefon düz masada, üst kenar ileri bakarken
    ///   X = ekranın sağı, Y = telefonun üst kenarı (bıçak ucu), Z = ekrandan dışarı (yukarı).
    /// Unity (sol el):    X = sağ, Y = yukarı, Z = ileri.
    ///
    /// Yani Android'in Y'si Unity'nin Z'si, Android'in Z'si Unity'nin Y'si olur: Y ile Z yer değiştirir.
    /// İki ekseni yer değiştirmek el yönünü (sağ el → sol el) çevirir, bu yüzden dönüşlerin yönü de
    /// tersine döner. Quaternion'da bu, w'nin işaretini çevirmek demektir.
    ///
    /// Sonuç: telefon düz masada, üst kenarı ileri bakarken Unity'de Quaternion.identity olur ve
    /// telefonun üst kenarı Unity'de +Z (Vector3.forward) yönüne denk gelir.
    /// </summary>
    public static class PhoneOrientation
    {
        /// <summary>Android quaternion'u [x,y,z,w] → Unity quaternion'u.</summary>
        public static Quaternion ToUnity(float x, float y, float z, float w)
        {
            return new Quaternion(x, z, y, -w);
        }

        /// <summary>
        /// Unity quaternion'u → Android quaternion'u. Dönüşüm kendi kendisinin tersidir
        /// (iki kere uygularsan başa dönersin), o yüzden formül aynı. FakePhone bunu kullanır.
        /// </summary>
        public static Quaternion ToAndroid(Quaternion unity)
        {
            return new Quaternion(unity.x, unity.z, unity.y, -unity.w);
        }

        /// <summary>
        /// Android jiroskop (telefon koordinatları, rad/s) → Unity telefon-yerel açısal hız.
        /// Eksenler yine Y↔Z yer değiştirir. Açısal hız bir "dönüş ekseni" olduğu için
        /// el yönü değişince ayrıca işaret değiştirir; bu yüzden hepsi eksi.
        /// </summary>
        public static Vector3 GyroToUnityLocal(float gx, float gy, float gz)
        {
            return new Vector3(-gx, -gz, -gy);
        }

        /// <summary>
        /// Android ivmesi (telefon koordinatları) → Unity telefon-yerel ivme. İvme düz bir yön olduğu
        /// için sadece Y↔Z yer değiştirir, jiroskoptaki gibi işaret değişmez.
        /// </summary>
        public static Vector3 AccelerationToUnityLocal(float ax, float ay, float az)
        {
            return new Vector3(ax, az, ay);
        }

        /// <summary>Unity telefon-yerel açısal hız → Android jiroskop. FakePhone bunu kullanır.</summary>
        public static Vector3 GyroToAndroid(Vector3 unityLocal)
        {
            return new Vector3(-unityLocal.x, -unityLocal.z, -unityLocal.y);
        }
    }
}
