using UnityEngine;

namespace Gyroslash.Combat
{
    /// <summary>
    /// Inspector'da bağlanması gereken alan boşsa sahnede aramak yerine açık bir hata verir ve bileşeni kapatır.
    /// Böylece kim kime bağlı sahneden görünür; eksik bağlantı sessizce değil, Console'da isimle patlar.
    /// </summary>
    public static class SceneRef
    {
        public static bool Require(MonoBehaviour owner, Object value, string field)
        {
            if (value != null) return true;
            Debug.LogError($"[{owner.GetType().Name}] '{field}' alanı boş. Inspector'da bu alana ilgili objeyi sürükle.", owner);
            owner.enabled = false;
            return false;
        }
    }
}
