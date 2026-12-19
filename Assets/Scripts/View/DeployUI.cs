using ApplicationCore;
using Cysharp.Threading.Tasks;
using State;
using Systems;
using UnityEngine;

namespace View
{
    /// <summary>
    /// Deploy point (exit-to-raid) in the hideout. Shows a "Press F to deploy" prompt when
    /// the player is near an unlocked deploy point; on interact it deploys straight to the
    /// Main Map — no map-select popup (single destination for now). The prompt + interaction
    /// are gated behind accepting the first quest (see RaidSession + DeployBeaconPresenter;
    /// QuestSystem.HasAcceptedAnyQuest).
    /// </summary>
    public class DeployUI : MonoBehaviour
    {
        static readonly MapEntry[] Maps =
        {
            new("TestScene", "test_level", "Test Scene"),
            new("Level_01", "main_map", "Main Map"),
        };

        // Single deploy destination for now. When map selection returns, this becomes a
        // choice again (see task M3.1 — second map).
        static MapEntry MainMap
        {
            get
            {
                foreach (var m in Maps)
                    if (m.LevelId == "main_map") return m;
                return Maps[Maps.Length - 1];
            }
        }

        void Update()
        {
            var session = App.Instance?.RaidSession;
            var player = session?.RaidState?.PlayerEntity;
            if (player == null) return;

            // Interacting with the deploy point deploys straight to the Main Map (no
            // map-select popup). Clear the target first so the async scene load can't
            // re-trigger on a later frame.
            if (player.DeployTargetId != EId.None)
            {
                player.DeployTargetId = EId.None;
                var map = MainMap;
                App.Instance.DeployToRaid(map.SceneName, map.LevelId).Forget();
            }
        }

        internal static string InteractionLabel(RaidState state)
        {
            var player = state?.PlayerEntity;
            if (player == null || player.IsInMenu || player.IsPaused ||
                UI.Inventory.InventoryWindow.Instance?.IsOpen == true) return null;
            if (player.LootTargetId != EId.None || player.CraftTargetId != EId.None ||
                player.DeployTargetId != EId.None || player.NpcTargetId != EId.None) return null;

            var nearest = LootSystem.FindNearestInteractable(state, player.Position, player.FacingDirection);
            if (!nearest.IsValid) return null;

            // Exit-to-raid is gated behind accepting the first quest (onboarding) — no
            // "Press F to deploy" prompt until then.
            if (nearest.Type == InteractableType.DeployPoint
                && !QuestSystem.HasAcceptedAnyQuest(App.Instance?.Player?.QuestProgress))
                return null;

            return nearest.Type switch
            {
                InteractableType.Lootable    => "Loot",
                InteractableType.GroundItem  => "Pick up",
                InteractableType.Workbench   => GetBuildingName(state, nearest.Id),
                InteractableType.DeployPoint => "Deploy",
                InteractableType.Npc         => "Talk",
                _ => null,
            };
        }

        static string GetBuildingName(RaidState state, EId id)
        {
            foreach (var workbench in state.Workbenches)
            {
                if (workbench.Id != id) continue;
                return workbench.Kind switch
                {
                    BuildingKind.Crafting => "Crafting",
                    BuildingKind.WeaponBuilder => "Weapon Builder",
                    BuildingKind.Stash => "Stash",
                    BuildingKind.SupplyTerminal => "Supply Terminal",
                    BuildingKind.MedStation => "Med Station",
                    BuildingKind.QuestTerminal => "Quest Terminal",
                    BuildingKind.SlotMachine => "Slot Machine",
                    _ => "Workbench",
                };
            }
            return "Workbench";
        }

        readonly struct MapEntry
        {
            public readonly string SceneName;
            public readonly string LevelId;
            public readonly string DisplayName;

            public MapEntry(string sceneName, string levelId, string displayName)
            {
                SceneName = sceneName;
                LevelId = levelId;
                DisplayName = displayName;
            }
        }
    }
}
