using System;
using UnityEngine;

namespace View.Audio.Ambience
{
    /// <summary>
    /// Stage 9: birds react to gunfire and explosions per local zone. The map is split into square zones;
    /// a shot nearby makes a calm zone's flock take off (Disturbed) and its birds fall silent for a while
    /// (Silent), then they return (Calm). Another shot extends the silence but never repeats the takeoff.
    /// Presentation only: nothing here is heard by AI. Tune in Resources/Configs/Audio/BirdReactionConfig.
    /// </summary>
    [CreateAssetMenu(menuName = "Raid/Audio/Bird Reaction Config", fileName = "BirdReactionConfig")]
    public sealed class BirdReactionConfig : ScriptableObject
    {
        public const string ResourcesPath = "Configs/Audio/BirdReactionConfig";

        public bool Enabled = true;
        [Tooltip("Side of one local bird zone, metres.")]
        [Min(5f)] public float ZoneSize = 40f;
        [Tooltip("Zones whose centre is within this distance of a gunshot are disturbed.")]
        [Min(1f)] public float GunshotRadius = 55f;
        [Min(1f)] public float ExplosionRadius = 90f;
        [Tooltip("Silence after a disturbance, seconds (random in range).")]
        public Vector2 SilenceSeconds = new(30f, 60f);
        [Tooltip("A new shot in a silent zone extends its silence by this much, up to MaxSilenceSeconds from now.")]
        [Min(0f)] public float ExtendSeconds = 20f;
        [Min(1f)] public float MaxSilenceSeconds = 90f;
        [Tooltip("Random-ambience events silenced in silent zones.")]
        public string[] SilencedEventIds = { "Songbird", "Crow" };

        [Header("Flock takeoff")]
        public AudioClip[] TakeoffClips = Array.Empty<AudioClip>();
        public string TakeoffFolder = "Audio/Environment/Wildlife/FlockTakeoff";
        [Tooltip("Only zones with a Tree anchor within this distance of their centre have a flock.")]
        [Min(1f)] public float FlockSearchRadius = 28f;
        [Tooltip("Takeoffs farther than this from the player are not played (the zone still goes silent).")]
        [Min(1f)] public float TakeoffMaxDistance = 60f;
        [Range(1, 4)] public int MaxTakeoffsPerEvent = 2;
        public Vector2 TakeoffDelay = new(0.1f, 0.7f);
        [Range(0f, 1f)] public float VolumeMin = 0.45f;
        [Range(0f, 1f)] public float VolumeMax = 0.6f;
        [Range(0.5f, 1.5f)] public float PitchMin = 0.95f;
        [Range(0.5f, 1.5f)] public float PitchMax = 1.05f;
        [Min(1f)] public float AudibleMaxDistance = 70f;
        public string MixerGroup = "Environment/Reactive";
        [Range(1, 4)] public int MaxVoices = 2;

        public static BirdReactionConfig LoadOrDefault()
        {
            var asset = Resources.Load<BirdReactionConfig>(ResourcesPath);
            return asset != null ? asset : CreateInstance<BirdReactionConfig>();
        }
    }
}
