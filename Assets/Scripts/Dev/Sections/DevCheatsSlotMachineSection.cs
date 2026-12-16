using Session;
using UnityEngine;

namespace Dev
{
    public class DevCheatsSlotMachineSection : ScriptableObject
    {
        [Tooltip("Credits charged per spin. A matching pair refunds this amount.")]
        [Min(1)] public int Bet = SlotConfig.Default.Bet;

        [Tooltip("Payout multiplier for three matching symbols other than sevens.")]
        [Min(1)] public int Triple = SlotConfig.Default.Triple;

        [Tooltip("Payout multiplier for three sevens. At least the Triple multiplier.")]
        [Min(1)] public int Jackpot = SlotConfig.Default.Jackpot;

        public SlotConfig Settings => new SlotConfig
        {
            Bet = Mathf.Max(1, Bet),
            Triple = Mathf.Max(1, Triple),
            Jackpot = Mathf.Max(Mathf.Max(1, Triple), Jackpot)
        };

        void OnValidate()
        {
            var settings = Settings;
            Bet = settings.Bet;
            Triple = settings.Triple;
            Jackpot = settings.Jackpot;
        }
    }
}