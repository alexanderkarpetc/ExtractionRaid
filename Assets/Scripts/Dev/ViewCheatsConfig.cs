using UnityEngine;

namespace Dev
{
    /// <summary>
    /// Root view-layer tweaks configuration. Mirrors <see cref="DevCheatsConfig"/> в
    /// окремий asset so view polish (camera shake, hit feedback, post-processing tweaks
    /// тощо) живуть окремо від gameplay/balance/cheats.
    ///
    /// Lives in Resources/Configs/ViewCheatsConfig.asset — loaded once via Resources.Load.
    /// Each section is a separate asset in Resources/Configs/ViewCheats/.
    ///
    /// Migration plan: existing view-related sections (HitPause, HitFlash, MuzzleVfx,
    /// DamageNumbers, Crosshair, ADS, HealthBar, Parallax, FOV, Fog) move з DevCheatsConfig
    /// сюди over time, поступово, не за один pass — щоб не блокувати feature work.
    /// </summary>
    [CreateAssetMenu(fileName = "ViewCheatsConfig", menuName = "Dev/View Cheats Config")]
    public class ViewCheatsConfig : ScriptableObject
    {
        [SerializeField] ViewCheatsCameraShakeSection _cameraShake;
        [SerializeField] ViewCheatsRaidShadowsSection _raidShadows;
        [SerializeField] ViewCheatsBloodDecalSection _bloodDecal;
        [SerializeField] ViewCheatsBulletHoleSection _bulletHole;
        [SerializeField] ViewCheatsCasingsSection _casings;
        [SerializeField] ViewCheatsMagazineSection _magazine;
        [SerializeField] ViewCheatsRagdollSection _ragdoll;
        [SerializeField] ViewCheatsWeaponDropSection _weaponDrop;
        [SerializeField] ViewCheatsHitFlashSection _hitFlash;
        [SerializeField] ViewCheatsBotDebugSection _botDebug;
        [SerializeField] ViewCheatsImpactVfxSection _impactVfx;
        [SerializeField] ViewCheatsDamageNumberSection _damageNumberV2;
        [SerializeField] ViewCheatsCrosshairV2Section _crosshairV2;
        [SerializeField] ViewCheatsHudDamageSection _hudDamage;
        [SerializeField] ViewCheatsBattleHudSection _battleHud;
        [SerializeField] ViewCheatsAudioSection _audio;
        [SerializeField] ViewCheatsQuestMarkerSection _questMarker;
        [SerializeField] ViewCheatsDeployMarkerSection _deployMarker;

        // Lazy-create fallbacks for null sections (in-memory defaults)
        public ViewCheatsCameraShakeSection CameraShake =>
            _cameraShake ? _cameraShake : (_cameraShake = CreateInstance<ViewCheatsCameraShakeSection>());
        public ViewCheatsRaidShadowsSection RaidShadows =>
            _raidShadows ? _raidShadows : (_raidShadows = CreateInstance<ViewCheatsRaidShadowsSection>());

        public ViewCheatsBloodDecalSection BloodDecal =>
            _bloodDecal ? _bloodDecal : (_bloodDecal = CreateInstance<ViewCheatsBloodDecalSection>());

        public ViewCheatsBulletHoleSection BulletHole =>
            _bulletHole ? _bulletHole : (_bulletHole = CreateInstance<ViewCheatsBulletHoleSection>());

        public ViewCheatsCasingsSection Casings =>
            _casings ? _casings : (_casings = CreateInstance<ViewCheatsCasingsSection>());

        public ViewCheatsMagazineSection Magazine =>
            _magazine ? _magazine : (_magazine = CreateInstance<ViewCheatsMagazineSection>());

        public ViewCheatsRagdollSection Ragdoll =>
            _ragdoll ? _ragdoll : (_ragdoll = CreateInstance<ViewCheatsRagdollSection>());

        public ViewCheatsWeaponDropSection WeaponDrop =>
            _weaponDrop ? _weaponDrop : (_weaponDrop = CreateInstance<ViewCheatsWeaponDropSection>());

        public ViewCheatsHitFlashSection HitFlash =>
            _hitFlash ? _hitFlash : (_hitFlash = CreateInstance<ViewCheatsHitFlashSection>());

        public ViewCheatsBotDebugSection BotDebug =>
            _botDebug ? _botDebug : (_botDebug = CreateInstance<ViewCheatsBotDebugSection>());

        public ViewCheatsImpactVfxSection ImpactVfx =>
            _impactVfx ? _impactVfx : (_impactVfx = CreateInstance<ViewCheatsImpactVfxSection>());

        public ViewCheatsDamageNumberSection DamageNumberV2 =>
            _damageNumberV2 ? _damageNumberV2 : (_damageNumberV2 = CreateInstance<ViewCheatsDamageNumberSection>());

        public ViewCheatsCrosshairV2Section CrosshairV2 =>
            _crosshairV2 ? _crosshairV2 : (_crosshairV2 = CreateInstance<ViewCheatsCrosshairV2Section>());

        public ViewCheatsHudDamageSection HudDamage =>
            _hudDamage ? _hudDamage : (_hudDamage = CreateInstance<ViewCheatsHudDamageSection>());

        public ViewCheatsBattleHudSection BattleHud =>
            _battleHud ? _battleHud : (_battleHud = CreateInstance<ViewCheatsBattleHudSection>());

        public ViewCheatsAudioSection Audio =>
            _audio ? _audio : (_audio = CreateInstance<ViewCheatsAudioSection>());

        public ViewCheatsQuestMarkerSection QuestMarker =>
            _questMarker ? _questMarker : (_questMarker = CreateInstance<ViewCheatsQuestMarkerSection>());

        public ViewCheatsDeployMarkerSection DeployMarker =>
            _deployMarker ? _deployMarker : (_deployMarker = CreateInstance<ViewCheatsDeployMarkerSection>());
    }
}
