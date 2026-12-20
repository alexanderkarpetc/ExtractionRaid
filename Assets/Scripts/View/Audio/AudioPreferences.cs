using UnityEngine;

namespace View.Audio
{
    public static class AudioPreferences
    {
        const string MusicKey = "Audio.MusicPercent";
        const string EffectsKey = "Audio.EffectsPercent";

        public static int Music { get; private set; }
        public static int Effects { get; private set; }
        public static float MusicGain => Music / 100f;
        public static float EffectsGain => Effects / 100f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Load()
        {
            Music = Mathf.Clamp(PlayerPrefs.GetInt(MusicKey, 100), 0, 100);
            Effects = Mathf.Clamp(PlayerPrefs.GetInt(EffectsKey, 100), 0, 100);
        }

        public static void SetMusic(int value)
        {
            Music = Mathf.Clamp(value, 0, 100);
            PlayerPrefs.SetInt(MusicKey, Music);
        }

        public static void SetEffects(int value)
        {
            Effects = Mathf.Clamp(value, 0, 100);
            PlayerPrefs.SetInt(EffectsKey, Effects);
        }
    }
}
