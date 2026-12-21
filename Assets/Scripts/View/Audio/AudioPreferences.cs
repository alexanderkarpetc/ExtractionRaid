using UnityEngine;

namespace View.Audio
{
    public static class AudioPreferences
    {
        const string MasterKey = "Audio.MasterPercent";
        const string MusicKey = "Audio.MusicPercent";
        const string EffectsKey = "Audio.EffectsPercent";
        const string AmbienceKey = "Audio.AmbiencePercent";

        public static int Master { get; private set; }
        public static int Music { get; private set; }
        public static int Effects { get; private set; }
        public static int Ambience { get; private set; }
        public static float MusicGain => Music / 100f;
        public static float EffectsGain => Effects / 100f;
        public static float AmbienceGain => Ambience / 100f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Load()
        {
            ApplyMaster(PlayerPrefs.GetInt(MasterKey, 100));
            Music = Mathf.Clamp(PlayerPrefs.GetInt(MusicKey, 100), 0, 100);
            Effects = Mathf.Clamp(PlayerPrefs.GetInt(EffectsKey, 100), 0, 100);
            // Preserve the old mix once, before the two sliders start changing independently.
            if (!PlayerPrefs.HasKey(AmbienceKey)) SetAmbience(Effects);
            else Ambience = Mathf.Clamp(PlayerPrefs.GetInt(AmbienceKey), 0, 100);
        }

        static void ApplyMaster(int value)
        {
            Master = Mathf.Clamp(value, 0, 100);
            AudioListener.volume = Master / 100f;
        }

        public static void SetMaster(int value)
        {
            ApplyMaster(value);
            PlayerPrefs.SetInt(MasterKey, Master);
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

        public static void SetAmbience(int value)
        {
            Ambience = Mathf.Clamp(value, 0, 100);
            PlayerPrefs.SetInt(AmbienceKey, Ambience);
        }
    }
}
