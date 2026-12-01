using System;
using UnityEngine;

namespace MazeCollector
{
    public static class GameSettings
    {
        const string SensitivityKey = "mc.sensitivity";
        const string VolumeKey = "mc.volume";

        public const float MinSensitivity = 0.04f;
        public const float MaxSensitivity = 0.30f;

        public static float LookSensitivity
        {
            get => PlayerPrefs.GetFloat(SensitivityKey, 0.12f);
            set => PlayerPrefs.SetFloat(SensitivityKey, Mathf.Clamp(value, MinSensitivity, MaxSensitivity));
        }

        public static float MasterVolume
        {
            get => PlayerPrefs.GetFloat(VolumeKey, 0.8f);
            set
            {
                PlayerPrefs.SetFloat(VolumeKey, Mathf.Clamp01(value));
                AudioListener.volume = Mathf.Clamp01(value);
            }
        }
    }

    public static class GameEvents
    {
        public static event Action<string> Toast;
        public static void ShowToast(string message) => Toast?.Invoke(message);
    }
}
