namespace State
{
    /// <summary>
    /// Transient selection state of the Weapon Builder UI — lives only while the
    /// Builder screen is open. Each selection holds the DefinitionId + Rarity the
    /// user has chosen. Empty string DefinitionId means "not selected yet".
    ///
    /// One rarity applies to both cores.
    /// Exotic slot is exposed on the state but will be hidden in the UI until Tier 5.
    ///
    /// See docs/ai/weapons.md.
    /// </summary>
    public struct WeaponBuilderState
    {
        public PayloadCoreInstance  SelectedPayload;
        public DeliveryCoreInstance SelectedDelivery;
        /// <summary>Rarity of the weapon. Kept here because it can be chosen before the cores.</summary>
        public RarityTier           Rarity;
        public bool                 HasSelectedExotic;
        public ExoticModInstance    SelectedExotic;
        /// <summary>Mods to install on the built weapon, one per slot. Null when none are chosen.</summary>
        public AttachmentInstance[] SelectedMods;

        public bool HasPayload  => !string.IsNullOrEmpty(SelectedPayload.DefinitionId);
        public bool HasDelivery => !string.IsNullOrEmpty(SelectedDelivery.DefinitionId);

        public static WeaponBuilderState Empty => default;
    }
}
