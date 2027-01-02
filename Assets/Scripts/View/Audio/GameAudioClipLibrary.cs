using System;
using System.Collections.Generic;
using State;
using UnityEngine;

namespace View.Audio
{
    public sealed class GameAudioClipLibrary
    {
        public sealed class WeaponClips
        {
            public readonly AudioClip[] Local, Close, Distant, DryFire, Reload, Holster, Unholster, Casings;

            public WeaponClips(string name, AudioClip[] local = null, string distantFolder = "Distant")
            {
                string root = $"Audio/Weapons/{name}/";
                Close = name == "Pistol" ? local : Load(root + "Fire");
                Local = local ?? Close;
                Distant = Load(root + distantFolder);
                DryFire = Load(root + "DryFire");
                Reload = Load(root + "Reload");
                Holster = Load(root + (name == "Pistol" ? "HolsterTrimmed" : "Holster"));
                Unholster = Load(root + "Unholster");
                Casings = Load(root + "Casing");
            }
        }

        readonly WeaponClips _pistol = new("Pistol",
            LoadNamed("Audio/Weapons/Pistol/TestClose", "pistol_close_duckov_01"), "TestDistant");
        readonly WeaponClips _rifle = new("Rifle",
            LoadNamed("Audio/Weapons/Rifle/Selected", "rifle_close_scar_eleven_01"));
        readonly WeaponClips _shotgun = new("Shotgun");
        // One round pushed in, and the action closed after the last one.
        public readonly AudioClip[] RoundLoaded = Load("Audio/Weapons/Shotgun/Shell");
        public readonly AudioClip[] ActionClosed = Load("Audio/Weapons/Shotgun/Rack");

        const string LaserRoot = "Audio/Weapons/Laser";
        readonly AudioClip _pistolCharge = Resources.Load<AudioClip>(LaserRoot + "/pistol_charge");
        readonly AudioClip _rifleCharge = Resources.Load<AudioClip>(LaserRoot + "/charge");
        readonly AudioClip _shotgunCharge = Resources.Load<AudioClip>(LaserRoot + "/shotgun_charge");
        readonly AudioClip[] _pistolPower = LoadNamed(LaserRoot, "pistol_power");
        readonly AudioClip[] _riflePower = LoadNamed(LaserRoot, "power");
        readonly AudioClip[] _pistolFull = LoadNamed(LaserRoot, "pistol_full");
        readonly AudioClip[] _rifleFull = LoadNamed(LaserRoot, "rifle_full");
        readonly AudioClip[] _shotgunPower = LoadNamed(LaserRoot, "shotgun_power");
        public readonly AudioClip[] LaserEmpty = LoadNamed(LaserRoot, "empty");
        readonly AudioClip[] _laserPistol = LoadNamed(LaserRoot, "pistol");
        readonly AudioClip[] _laserRifle = LoadNamed(LaserRoot, "rifle");
        readonly AudioClip[] _laserShotgun = LoadNamed(LaserRoot, "shotgun");
        readonly AudioClip[] _laserPistolReload = LoadNamed(LaserRoot, "pistol_reload");
        readonly AudioClip[] _laserRifleReload = LoadNamed(LaserRoot, "rifle_reload");
        readonly AudioClip[] _laserShotgunReload = LoadNamed(LaserRoot, "shotgun_reload");

        public AudioClip LaserCharge(FiringPattern pattern) => pattern switch
        {
            FiringPattern.Single => _pistolCharge,
            FiringPattern.Auto => _rifleCharge,
            FiringPattern.Scatter => _shotgunCharge,
            _ => null
        };

        public AudioClip[] LaserPower(FiringPattern pattern, bool fullCharge) => pattern switch
        {
            FiringPattern.Single => fullCharge ? _pistolFull : _pistolPower,
            FiringPattern.Auto => fullCharge ? _rifleFull : _riflePower,
            FiringPattern.Scatter => _shotgunPower,
            _ => null
        };

        public AudioClip[] LaserShot(FiringPattern pattern) => pattern switch
        {
            FiringPattern.Single => _laserPistol,
            FiringPattern.Auto => _laserRifle,
            FiringPattern.Scatter => _laserShotgun,
            _ => null
        };

        public AudioClip[] LaserReload(FiringPattern pattern) => pattern switch
        {
            FiringPattern.Single => _laserPistolReload,
            FiringPattern.Auto => _laserRifleReload,
            FiringPattern.Scatter => _laserShotgunReload,
            _ => null
        };

        public WeaponClips Weapon(FiringPattern pattern) => pattern switch
        {
            FiringPattern.Single => _pistol,
            FiringPattern.Auto => _rifle,
            FiringPattern.Scatter => _shotgun,
            _ => null
        };

        public readonly AudioClip[] HardSurfaceImpacts = Load("Audio/Impacts/HardSurface");
        readonly Dictionary<(string, string), AudioClip[]> _worldImpacts = LoadWorldImpacts();

        static Dictionary<(string, string), AudioClip[]> LoadWorldImpacts()
        {
            var result = new Dictionary<(string, string), AudioClip[]>();
            var clips = Load("Audio/Impacts/World");
            string[] banks = { "ballistic", "scatter", "laser" };
            foreach (ImpactSurfaceType type in Enum.GetValues(typeof(ImpactSurfaceType)))
            {
                string id = SurfaceAudioClassifier.Id(type);
                foreach (var bank in banks)
                {
                    string prefix = $"{id}_{bank}_";
                    var group = Array.FindAll(clips, clip => clip != null && clip.name.StartsWith(prefix, StringComparison.Ordinal));
                    if (group.Length > 0) result.Add((id, bank), group);
                }
            }
            return result;
        }

        public AudioClip[] WorldImpacts(string surface, PayloadArchetypeKey payload, bool scatter = false)
        {
            string bank = payload == PayloadArchetypeKey.Laser ? "laser" : scatter ? "scatter" : "ballistic";
            if (!_worldImpacts.TryGetValue((surface, bank), out var group) || group.Length == 0)
                return HardSurfaceImpacts;
            // A broken variant must not randomly drop one hit out of a burst.
            foreach (var clip in group)
                if (clip == null || clip.samples <= 0 || clip.loadState == AudioDataLoadState.Failed)
                    return HardSurfaceImpacts;
            return group;
        }

        const string GrenadeRoot = "Audio/Grenades";
        readonly AudioClip[][] _grenadeBursts =
        {
            LoadNamed(GrenadeRoot, "frag_1", "frag_2", "frag_3"),
            LoadNamed(GrenadeRoot, "shock_1", "shock_2", "shock_3"),
            LoadNamed(GrenadeRoot, "fire_1", "fire_2", "fire_3"),
            LoadNamed(GrenadeRoot, "impact_1", "impact_2", "impact_3"),
        };
        public AudioClip[] GrenadeBurst(GrenadeType type) => _grenadeBursts[(int)type];
        public readonly AudioClip[] GrenadeThrow = LoadNamed(GrenadeRoot, "throw_1", "throw_2");
        public readonly AudioClip[] GrenadeBounce = LoadNamed(GrenadeRoot, "bounce_1", "bounce_2", "bounce_3");
        public readonly AudioClip[] Stunned = Load("Audio/Environment/RandomEvents/Electric/Crackle");
        public readonly AudioClip FireLoop = Resources.Load<AudioClip>("Audio/Environment/Emitters/campfire_loop");

        public readonly AudioClip[] FleshImpacts = Load("Audio/Impacts/Flesh");
        public readonly AudioClip[] ArmorImpacts = Load("Audio/Impacts/Armor");
        public readonly AudioClip[] Ricochets = Load("Audio/Impacts/Ricochet");
        public readonly AudioClip[] Headshots = Load("Audio/Impacts/Headshot");
        public readonly AudioClip[] Bleeding = Load("Audio/Status/Bleeding");
        public readonly AudioClip[] BodyFalls = Load("Audio/Characters/BodyFall");
        public readonly AudioClip[] Footsteps = Load("Audio/Movement/Footsteps");
        public readonly AudioClip[] Rolls = Load("Audio/PlayerCondition/Roll");
        public readonly AudioClip[] Exhales = Load("Audio/PlayerCondition/Exhale");
        public readonly AudioClip Breathing = Resources.Load<AudioClip>("Audio/PlayerCondition/Breathing/Recovery");
        public readonly AudioClip Heartbeat = Resources.Load<AudioClip>("Audio/PlayerCondition/Heartbeat/Pulse");
        public readonly AudioClip ExtractionEnter = Resources.Load<AudioClip>("Audio/Extraction/Enter");
        public readonly AudioClip ExtractionInterrupted = Resources.Load<AudioClip>("Audio/Extraction/Interrupted");
        public readonly AudioClip RaidWarning = Resources.Load<AudioClip>("Audio/Extraction/Warning");
        public readonly AudioClip RaidCritical = Resources.Load<AudioClip>("Audio/Extraction/Critical");
        public readonly AudioClip RaidExtracted = Resources.Load<AudioClip>("Audio/Extraction/Extracted");
        public readonly AudioClip RaidKilled = Resources.Load<AudioClip>("Audio/Extraction/Killed");
        public readonly AudioClip RaidTimeout = Resources.Load<AudioClip>("Audio/Extraction/Timeout");
        readonly Dictionary<(FootstepSurface, bool), AudioClip[]> _surfaceSteps = LoadSteps();

        public AudioClip[] Steps(FootstepSurface surface, bool sprint) =>
            _surfaceSteps.TryGetValue((surface, sprint), out var clips) ? clips : Footsteps;

        static Dictionary<(FootstepSurface, bool), AudioClip[]> LoadSteps()
        {
            var result = new Dictionary<(FootstepSurface, bool), AudioClip[]>();
            var clips = Load("Audio/Movement/SurfaceSteps");
            foreach (FootstepSurface surface in Enum.GetValues(typeof(FootstepSurface)))
            foreach (bool sprint in new[] { false, true })
            {
                string prefix = surface + (sprint ? "Sprint_" : "Walk_");
                var group = Array.FindAll(clips, clip => clip.name.StartsWith(prefix, StringComparison.Ordinal));
                if (group.Length > 0) result.Add((surface, sprint), group);
            }
            return result;
        }
        public readonly AudioClip[] TerminalOn = LoadNamed("Audio/UI", "TerminalOn");
        public readonly AudioClip[] TerminalOff = LoadNamed("Audio/UI", "TerminalOff");
        public readonly AudioClip[] BackpackOpen = Load("Audio/UI/Backpack");
        public readonly AudioClip[] BackpackClose = Load("Audio/UI/BackpackClose");
        public readonly AudioClip[] SearchLatch = Load("Audio/Loot/Latch");
        public readonly AudioClip[] SearchCloth = Load("Audio/Loot/Cloth");
        public readonly AudioClip SearchLoop = Resources.Load<AudioClip>("Audio/Loot/Search");
        public readonly AudioClip[] Reveal = Load("Audio/Loot/Reveal");
        public readonly AudioClip[] Take = Load("Audio/Loot/Take");
        public readonly AudioClip[] TakeAll = Load("Audio/Loot/All");
        public readonly AudioClip[] Drop = Load("Audio/Loot/Drop");
        public readonly AudioClip[] Deposit = Load("Audio/Inventory/Deposit");
        public readonly AudioClip[] Move = Load("Audio/Inventory/Move");
        public readonly AudioClip[] Split = Load("Audio/Inventory/Split");
        public readonly AudioClip[] Merge = Load("Audio/Inventory/Merge");
        public readonly AudioClip[] Sort = Load("Audio/Inventory/Sort");
        public readonly AudioClip[] Sale = Load("Audio/Inventory/Sale");
        public readonly AudioClip[] Purchase = Load("Audio/Inventory/Purchase");
        public readonly AudioClip[] Craft = Load("Audio/Hideout/Craft");
        public readonly AudioClip[] Rejected = Load("Audio/Hideout/Rejected");
        public readonly AudioClip[] BuildingUpgrade = Load("Audio/Hideout/Upgrade");
        public readonly AudioClip[] Assembly = Load("Audio/Hideout/Assembly");
        public readonly AudioClip[] Attach = Load("Audio/Hideout/Attach");
        public readonly AudioClip[] Detach = Load("Audio/Hideout/Detach");
        public readonly AudioClip[] QuestAccept = Load("Audio/Hideout/QuestAccept");
        public readonly AudioClip[] QuestClaim = Load("Audio/Hideout/QuestClaim");
        public readonly AudioClip[] Unlock = Load("Audio/Hideout/Unlock");
        public readonly AudioClip[] EquipArmor = Load("Audio/Inventory/Equip");
        public readonly AudioClip[] UnequipArmor = Load("Audio/Inventory/Unequip");
        public readonly AudioClip[] MedkitOpen = Load("Audio/Medicine/Medkit/Open");
        public readonly AudioClip[] MedkitWork = Load("Audio/Medicine/Medkit/Work");
        public readonly AudioClip[] MedkitClose = Load("Audio/Medicine/Medkit/Close");
        public readonly AudioClip[] BandageTear = Load("Audio/Medicine/Bandage/Tear");
        public readonly AudioClip[] BandageWrap = Load("Audio/Medicine/Bandage/Wrap");
        public readonly AudioClip[] BandageTie = Load("Audio/Medicine/Bandage/Tie");
        public readonly AudioClip MapWind = Resources.Load<AudioClip>("Audio/Station/Wind");
        public readonly AudioClip[] MapBirds = LoadNamed("Audio/Station", "Birds0", "Birds1", "Birds2");
        public readonly AudioClip[] HideoutMusic = Load("Audio/Music/Hideout");

        public readonly AudioClip[] PmcAreaSecure = LoadNamed("Audio/Voices/PMC", "PMC_Area_Secure_01");
        public readonly AudioClip[] PmcContact = LoadNamed("Audio/Voices/PMC", "PMC_Contact_01");
        public readonly AudioClip[] PmcCoverMe = LoadNamed("Audio/Voices/PMC", "PMC_Cover_me_01");
        public readonly AudioClip[] PmcGrenade = LoadNamed("Audio/Voices/PMC", "PMC_Grenade_01");
        public readonly AudioClip[] PmcHeardSomething = LoadNamed("Audio/Voices/PMC", "PMC_hold_up_01");
        public readonly AudioClip[] PmcHit = LoadNamed("Audio/Voices/PMC", "PMC_Iam_Hit_01");
        public readonly AudioClip[] PmcLostVisual = LoadNamed("Audio/Voices/PMC", "PMC_lost_visual_01");
        public readonly AudioClip[] PmcManDown = LoadNamed("Audio/Voices/PMC", "PMC_Man_Down_01");
        public readonly AudioClip[] PmcMoving = LoadNamed("Audio/Voices/PMC", "PMC_Moving_01");
        public readonly AudioClip[] PmcReloading = LoadNamed("Audio/Voices/PMC", "PMC_Reloading_01");
        public readonly AudioClip[] PmcStaySharp = LoadNamed("Audio/Voices/PMC", "PMC_stay_sharp_01");

        public readonly AudioClip[] ScavCheckPockets = LoadNamed("Audio/Voices/SCAV", "SCAV_check_pockets_01");
        public readonly AudioClip[] ScavBastard = LoadNamed("Audio/Voices/SCAV", "SCAV_bastard_01");
        public readonly AudioClip[] ScavHelp = LoadNamed("Audio/Voices/SCAV", "SCAV_help_01");
        public readonly AudioClip[] ScavHit = LoadNamed("Audio/Voices/SCAV", "SCAV_ugh_01");
        public readonly AudioClip[] ScavHeadshot = LoadNamed("Audio/Voices/SCAV", "SCAV_oh_shit_01");
        public readonly AudioClip[] ScavReloading = LoadNamed("Audio/Voices/SCAV", "SCAV_empty_01");
        public readonly AudioClip[] ScavContact = LoadNamed("Audio/Voices/SCAV", "SCAV_shoot_him_01");
        public readonly AudioClip[] ScavHeardSomething = LoadNamed("Audio/Voices/SCAV",
            "SCAV_what_01", "SCAV_what_02");

        static AudioClip[] Load(string path) => Preload(Resources.LoadAll<AudioClip>(path));

        // Many older clips import without preloading, so their first playback would decode mid-fight.
        static AudioClip[] Preload(AudioClip[] clips)
        {
            foreach (var clip in clips)
                if (clip != null && clip.loadType != AudioClipLoadType.Streaming
                    && clip.loadState == AudioDataLoadState.Unloaded)
                    clip.LoadAudioData();
            return clips;
        }

        static AudioClip[] LoadNamed(string path, params string[] names)
        {
            var clips = new AudioClip[names.Length];
            for (int i = 0; i < names.Length; i++)
                clips[i] = Resources.Load<AudioClip>($"{path}/{names[i]}");
            return Preload(clips);
        }
    }
}
