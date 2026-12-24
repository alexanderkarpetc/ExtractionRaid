using System.IO;
using ApplicationCore;
using Constants;
using State;
using Systems;
using UnityEngine;

namespace Session
{
    /// <summary>Composite wire records: a whole character, its vitals, the match, a kill.</summary>
    public sealed partial class ArenaSession
    {
        void WriteLocalPlayer(BinaryWriter w)
        {
            var player = _raid.PlayerEntity;
            WriteCharacter(w, player.Id, State.LocalPeerId, true, State.LocalTeam,
                ArenaConstants.PlayerTypeId, player.Position, player.FacingDirection, player.EquippedWeapon);
        }

        void WriteBot(BinaryWriter w, BotEntityState bot)
        {
            WriteCharacter(w, bot.Id, bot.Remote?.OwnerPeer ?? State.LocalPeerId,
                bot.Remote?.IsPlayer ?? false, bot.Team, bot.TypeId, bot.Position,
                bot.FacingDirection, bot.Weapon);
        }

        void WriteCharacter(BinaryWriter w, EId id, int peer, bool isPlayer, ArenaTeam team,
            string typeId, Vector3 position, Vector3 facing, WeaponEntityState weapon)
        {
            w.WriteId(id);
            w.Write(peer);
            w.Write(isPlayer);
            w.Write((byte)team);
            w.WriteText(typeId);
            w.WriteVector(position);
            w.WriteVector(facing);
            WriteHeldWeapon(w, weapon);
            WriteVitals(w, id);
        }

        void ReadCharacter(BinaryReader r)
        {
            var id = r.ReadId();
            int peer = r.ReadInt32();
            bool isPlayer = r.ReadBoolean();
            var team = (ArenaTeam)r.ReadByte();
            var typeId = r.ReadText();
            var position = r.ReadVector();
            var facing = r.ReadVector();
            var weapon = ReadHeldWeapon(r);

            if (peer != State.LocalPeerId && FindBot(id) == null)
            {
                var bot = BotEntityState.Create(id, typeId, position, new[] { position });
                bot.FacingDirection = facing;
                bot.AimDirection = facing;
                bot.Team = team;
                bot.DisplayName = isPlayer ? ArenaMatchSystem.FindPlayer(State, peer)?.Name : typeId;
                bot.Weapon = weapon;
                bot.Remote = new RemoteCharacterState { OwnerPeer = peer, IsPlayer = isPlayer };
                _raid.Bots.Add(bot);
                _raid.HealthMap[id] = HealthState.Create(BotConstants.PlayerMaxHp);
                if (isPlayer) State.EntityPeers[id] = peer;
                _events.BotSpawned(id, position, typeId);
            }
            ReadVitals(r, id);
        }

        static void WriteHeldWeapon(BinaryWriter w, WeaponEntityState weapon)
        {
            w.Write(weapon != null);
            if (weapon == null) return;

            w.WriteId(weapon.Id);
            var configuration = new WeaponConfiguration(weapon.PayloadCore, weapon.DeliveryCore,
                weapon.HasExotic ? weapon.ExoticMod : (ExoticModInstance?)null, weapon.AmmoInMagazine)
            {
                AmmoId = weapon.AmmoId,
            };
            w.WriteWeapon(in configuration);
        }

        WeaponEntityState ReadHeldWeapon(BinaryReader r)
        {
            if (!r.ReadBoolean()) return null;
            var id = r.ReadId();
            var configuration = r.ReadWeapon();
            return WeaponSyncSystem.BuildWeaponForItem(
                ItemState.CreateWeapon(id, "Weapon", configuration), _registry, _events);
        }

        void WriteVitals(BinaryWriter w, EId id)
        {
            _raid.HealthMap.TryGetValue(id, out var health);
            w.Write(health?.CurrentHp ?? 0f);
            w.Write(health?.MaxHp ?? 1f);

            _raid.ArmorMap.TryGetValue(id, out var armor);
            string helmetId = armor?.HelmetDefinitionId;
            string bodyArmorId = armor?.BodyArmorDefinitionId;
            if (_raid.PlayerEntity != null && _raid.PlayerEntity.Id == id)
            {
                // The player's ArmorMap entry is built from inventory and carries no item ids.
                helmetId = App.Instance.Player.Inventory.HelmetSlot?.DefinitionId;
                bodyArmorId = App.Instance.Player.Inventory.BodyArmorSlot?.DefinitionId;
            }
            w.WriteArmor(helmetId, armor?.Helmet);
            w.WriteArmor(bodyArmorId, armor?.BodyArmor);
        }

        void ReadVitals(BinaryReader r, EId id)
        {
            float hp = r.ReadSingle();
            float maxHp = r.ReadSingle();
            var helmet = r.ReadArmor(out var helmetId);
            var bodyArmor = r.ReadArmor(out var bodyArmorId);

            var bot = FindBot(id);
            if (bot == null || !bot.IsRemote) return;
            if (!_raid.HealthMap.TryGetValue(id, out var health) || !health.IsAlive) return;

            health.CurrentHp = hp;
            health.MaxHp = maxHp;
            if (helmet == null && bodyArmor == null)
            {
                _raid.ArmorMap.Remove(id);
                return;
            }
            _raid.ArmorMap[id] = new ArmorSlotState
            {
                Helmet = helmet,
                HelmetDefinitionId = helmetId,
                BodyArmor = bodyArmor,
                BodyArmorDefinitionId = bodyArmorId,
            };
        }

        void WriteMatch(BinaryWriter w)
        {
            w.Write(State.MatchIndex);
            w.Write((byte)State.Phase);
            w.Write(State.TargetScore);
            w.Write(State.BlueScore);
            w.Write(State.RedScore);
            w.Write((byte)State.Winner);
            w.Write(State.RestartAt - _raid.ElapsedTime); // clocks differ between peers
            w.Write(State.Players.Count);
            foreach (var player in State.Players)
            {
                w.Write(player.PeerId);
                w.WriteText(player.Name);
                w.Write((byte)player.Team);
                w.Write(player.PlayerKills);
                w.Write(player.BotKills);
                w.Write(player.Deaths);
            }
        }

        void ReadMatch(BinaryReader r)
        {
            State.MatchIndex = r.ReadInt32();
            State.Phase = (ArenaPhase)r.ReadByte();
            State.TargetScore = r.ReadInt32();
            State.BlueScore = r.ReadInt32();
            State.RedScore = r.ReadInt32();
            State.Winner = (ArenaTeam)r.ReadByte();
            State.RestartAt = _raid.ElapsedTime + r.ReadSingle();
            State.Players.Clear();
            for (int n = r.ReadInt32(); n > 0; n--)
            {
                State.Players.Add(new ArenaPlayerState
                {
                    PeerId = r.ReadInt32(),
                    Name = r.ReadText(),
                    Team = (ArenaTeam)r.ReadByte(),
                    PlayerKills = r.ReadInt32(),
                    BotKills = r.ReadInt32(),
                    Deaths = r.ReadInt32(),
                });
            }
        }

        static void WriteKill(BinaryWriter w, ArenaKillEntry entry)
        {
            w.WriteText(entry.Killer);
            w.Write((byte)entry.KillerTeam);
            w.WriteText(entry.Victim);
            w.Write((byte)entry.VictimTeam);
            w.Write(entry.Points);
        }

        ArenaKillEntry ReadKill(BinaryReader r)
        {
            return new ArenaKillEntry
            {
                Killer = r.ReadText(),
                KillerTeam = (ArenaTeam)r.ReadByte(),
                Victim = r.ReadText(),
                VictimTeam = (ArenaTeam)r.ReadByte(),
                Points = r.ReadInt32(),
                Time = _raid.ElapsedTime,
            };
        }
    }
}
