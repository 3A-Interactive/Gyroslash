using System;

namespace EnemyDefense.Domain
{
    /// <summary>
    /// Sözleşme türlerinin oluşturma anındaki doğrulamaları. Geçersiz değer, üreten
    /// sistemin hatasıdır; FSM'e ulaşmadan reddedilir.
    /// </summary>
    internal static class ContractGuard
    {
        public static void Defined<TEnum>(TEnum value, string paramName) where TEnum : struct, Enum
        {
            if (!Enum.IsDefined(typeof(TEnum), value))
                throw new ArgumentOutOfRangeException(paramName, value, "Tanımsız enum değeri.");
        }

        /// <summary>Açı derece cinsinden [0, 360) aralığında olmalıdır.</summary>
        public static void Angle(float degrees, string paramName)
        {
            if (float.IsNaN(degrees) || degrees < 0f || degrees >= 360f)
                throw new ArgumentOutOfRangeException(paramName, degrees, "Açı [0, 360) aralığında olmalı.");
        }

        /// <summary>Değer [0, 1] aralığında olmalıdır.</summary>
        public static void UnitInterval(float value, string paramName)
        {
            if (float.IsNaN(value) || value < 0f || value > 1f)
                throw new ArgumentOutOfRangeException(paramName, value, "Değer [0, 1] aralığında olmalı.");
        }

        public static void NonNegative(int value, string paramName)
        {
            if (value < 0)
                throw new ArgumentOutOfRangeException(paramName, value, "Değer negatif olamaz.");
        }

        public static void Positive(int value, string paramName)
        {
            if (value <= 0)
                throw new ArgumentOutOfRangeException(paramName, value, "Değer sıfırdan büyük olmalı.");
        }
    }
}
