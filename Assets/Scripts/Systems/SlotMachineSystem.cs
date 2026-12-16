using Session;
using State;

namespace Systems
{
    public readonly struct SlotSpin
    {
        public readonly int Left, Middle, Right, Payout;
        // Bits 0..2 correspond to the left, middle and right windows.
        public int WinningReels
        {
            get
            {
                if (Payout == 0) return 0;
                var a = SlotMachineSystem.SymbolAt(Left);
                var b = SlotMachineSystem.SymbolAt(Middle);
                var c = SlotMachineSystem.SymbolAt(Right);
                return (a == b ? 3 : 0) | (a == c ? 5 : 0) | (b == c ? 6 : 0);
            }
        }
        public SlotSpin(int left, int middle, int right, int payout)
        {
            Left = left;
            Middle = middle;
            Right = right;
            Payout = payout;
        }
    }

    public static class SlotMachineSystem
    {
        // Order on SM_Slot_Drum_Base_Paper, including the second seven and bell.
        public enum Symbol { Seven, Cherries, Bell, Star, Lemon, Bar, Atom }
        public const int Stops = 9;
        public const int Outcomes = Stops * Stops * Stops;

        public static Symbol SymbolAt(int stop) => stop switch
        {
            7 => Symbol.Seven,
            8 => Symbol.Bell,
            _ => (Symbol)stop
        };

        public static bool CanSpin(Player wallet, in SlotConfig config) =>
            wallet != null && config.Bet > 0 && wallet.Credits >= config.Bet
            && config.Triple >= 1 && config.Jackpot >= config.Triple
            && (long)wallet.Credits + (long)config.Bet * (config.Jackpot - 1) <= int.MaxValue;

        public static bool TrySpin(RaidState state, Player wallet, in SlotConfig config,
            int roll, out SlotSpin spin)
        {
            spin = default;
            var player = state?.PlayerEntity;
            if (player == null || player.IsPaused || !player.CraftTargetId.IsValid
                || (uint)roll >= Outcomes || !CanSpin(wallet, config)) return false;

            var target = state.Workbenches.Find(w => w.Id == player.CraftTargetId);
            if (target == null || target.Kind != BuildingKind.SlotMachine
                || !LootSystem.IsInsideWorkbenchZone(target, player.Position)) return false;

            int left = roll % Stops, middle = roll / Stops % Stops, right = roll / (Stops * Stops);
            var a = SymbolAt(left);
            var b = SymbolAt(middle);
            var c = SymbolAt(right);
            int multiplier = a == b && b == c ? (a == Symbol.Seven ? config.Jackpot : config.Triple)
                : a == b || b == c || a == c ? 1 : 0;
            // Settle before presentation. Closing the window cannot cancel or repeat a payout.
            if (!wallet.TryDebit(config.Bet)) return false;
            spin = new SlotSpin(left, middle, right, multiplier * config.Bet);
            wallet.Credit(spin.Payout);
            return true;
        }
    }
}
