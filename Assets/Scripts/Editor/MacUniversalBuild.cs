using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Gyroslash.EditorTools
{
    /// <summary>
    /// Komut satırından (CI) alınan macOS build'i hem Intel hem Apple Silicon'da çalışsın.
    /// Bu ayar proje dosyasında değil, makinenin Library klasöründe durduğu için her açılışta yeniden verilir.
    /// Ayarın sınıfı sadece macOS modülü kuruluyken var; Windows/Linux editöründe derleme kırılmasın diye reflection ile bulunur.
    /// </summary>
    static class MacUniversalBuild
    {
        [InitializeOnLoadMethod]
        static void Apply()
        {
            if (!Application.isBatchMode) return;
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                var property = assembly.GetType("UnityEditor.OSXStandalone.UserBuildSettings")
                    ?.GetProperty("architecture", BindingFlags.Public | BindingFlags.Static);
                if (property == null) continue;
                property.SetValue(null, Enum.Parse(property.PropertyType, "x64ARM64"));
                Debug.Log("[MacUniversalBuild] macOS mimarisi: " + property.GetValue(null));
                return;
            }
        }
    }
}
