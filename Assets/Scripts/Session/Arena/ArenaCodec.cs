using System.IO;
using Adapters;
using State;
using UnityEngine;

namespace Session
{
    /// <summary>Binary layout of everything the arena puts on the wire. Reads mirror writes.</summary>
    public static class ArenaCodec
    {
        public static void WriteId(this BinaryWriter w, EId id) => w.Write(id.Value);
        public static EId ReadId(this BinaryReader r) => new(r.ReadInt32());

        public static void WriteVector(this BinaryWriter w, Vector3 v)
        {
            w.Write(v.x);
            w.Write(v.y);
            w.Write(v.z);
        }

        public static Vector3 ReadVector(this BinaryReader r)
        {
            float x = r.ReadSingle();
            float y = r.ReadSingle();
            float z = r.ReadSingle();
            return new Vector3(x, y, z);
        }

        public static void WriteText(this BinaryWriter w, string text)
        {
            w.Write(text != null);
            if (text != null) w.Write(text);
        }

        public static string ReadText(this BinaryReader r) => r.ReadBoolean() ? r.ReadString() : null;

        // ── Weapons and items ────────────────────────────────

        public static void WriteWeapon(this BinaryWriter w, in WeaponConfiguration weapon)
        {
            w.WriteText(weapon.Payload.DefinitionId);
            w.Write((byte)weapon.Payload.Rarity);
            w.WriteText(weapon.Delivery.DefinitionId);
            w.Write((byte)weapon.Delivery.Rarity);
            w.WriteText(weapon.Exotic?.DefinitionId);
            w.Write(weapon.AmmoInMagazine);
            w.WriteText(weapon.AmmoId);

            int count = weapon.Attachments?.Length ?? 0;
            w.Write((byte)count);
            for (int i = 0; i < count; i++)
            {
                w.Write((byte)weapon.Attachments[i].Slot);
                w.WriteText(weapon.Attachments[i].DefinitionId);
            }
        }

        public static WeaponConfiguration ReadWeapon(this BinaryReader r)
        {
            var payloadId = r.ReadText();
            var payloadRarity = (RarityTier)r.ReadByte();
            var deliveryId = r.ReadText();
            var deliveryRarity = (RarityTier)r.ReadByte();
            var exoticId = r.ReadText();
            int ammo = r.ReadInt32();
            var ammoId = r.ReadText();

            var weapon = new WeaponConfiguration(
                new PayloadCoreInstance(payloadId, payloadRarity),
                new DeliveryCoreInstance(deliveryId, deliveryRarity),
                string.IsNullOrEmpty(exoticId) ? (ExoticModInstance?)null : new ExoticModInstance(exoticId),
                ammo) { AmmoId = ammoId };

            int count = r.ReadByte();
            if (count > 0) weapon.Attachments = new AttachmentInstance[count];
            for (int i = 0; i < count; i++)
            {
                var slot = (AttachmentSlot)r.ReadByte();
                weapon.Attachments[i] = new AttachmentInstance(slot, r.ReadText());
            }
            return weapon;
        }

        public static void WriteItem(this BinaryWriter w, ItemState item)
        {
            w.Write(item != null);
            if (item == null) return;

            w.WriteId(item.Id);
            w.WriteText(item.DefinitionId);
            w.Write(item.StackCount);
            w.Write(item.CurrentDurability);
            w.Write(item.MaxDurability);
            w.Write(item.Resource);
            w.Write(item.HasWeaponConfiguration);
            if (item.HasWeaponConfiguration) w.WriteWeapon(in item.WeaponConfiguration);
        }

        public static ItemState ReadItem(this BinaryReader r)
        {
            if (!r.ReadBoolean()) return null;

            var item = new ItemState
            {
                Id = r.ReadId(),
                DefinitionId = r.ReadText(),
                StackCount = r.ReadInt32(),
                CurrentDurability = r.ReadSingle(),
                MaxDurability = r.ReadSingle(),
                Resource = r.ReadInt32(),
                HasWeaponConfiguration = r.ReadBoolean(),
            };
            if (item.HasWeaponConfiguration) item.WeaponConfiguration = r.ReadWeapon();
            return item;
        }

        public static void WriteInventory(this BinaryWriter w, InventoryState inventory)
        {
            foreach (var item in inventory.WeaponSlots) w.WriteItem(item);
            w.WriteItem(inventory.HelmetSlot);
            w.WriteItem(inventory.BodyArmorSlot);
            foreach (var item in inventory.Backpack) w.WriteItem(item);
        }

        public static void ReadInventoryInto(this BinaryReader r, InventoryState inventory)
        {
            for (int i = 0; i < inventory.WeaponSlots.Length; i++) inventory.WeaponSlots[i] = r.ReadItem();
            inventory.HelmetSlot = r.ReadItem();
            inventory.BodyArmorSlot = r.ReadItem();
            for (int i = 0; i < inventory.Backpack.Length; i++) inventory.Backpack[i] = r.ReadItem();
            inventory.Version++;
        }

        public static void WriteGroundItem(this BinaryWriter w, GroundItemState item)
        {
            w.WriteId(item.Id);
            w.WriteText(item.DefinitionId);
            w.WriteVector(item.Position);
            w.Write(item.StackCount);
            w.Write(item.Resource);
            w.Write(item.CurrentDurability);
            w.Write(item.MaxDurability);
            w.Write(item.HasWeaponConfiguration);
            if (item.HasWeaponConfiguration) w.WriteWeapon(in item.WeaponConfiguration);
        }

        public static GroundItemState ReadGroundItem(this BinaryReader r)
        {
            var item = new GroundItemState
            {
                Id = r.ReadId(),
                DefinitionId = r.ReadText(),
                Position = r.ReadVector(),
                StackCount = r.ReadInt32(),
                Resource = r.ReadInt32(),
                CurrentDurability = r.ReadSingle(),
                MaxDurability = r.ReadSingle(),
                HasWeaponConfiguration = r.ReadBoolean(),
            };
            if (item.HasWeaponConfiguration) item.WeaponConfiguration = r.ReadWeapon();
            return item;
        }

        // ── Armor ────────────────────────────────────────────

        public static void WriteArmor(this BinaryWriter w, string definitionId, ArmorState armor)
        {
            w.Write(armor != null);
            if (armor == null) return;
            w.WriteText(definitionId);
            w.Write(armor.ArmorPoints);
            w.Write(armor.CurrentDurability);
            w.Write(armor.MaxDurability);
        }

        public static ArmorState ReadArmor(this BinaryReader r, out string definitionId)
        {
            definitionId = null;
            if (!r.ReadBoolean()) return null;
            definitionId = r.ReadText();
            return new ArmorState
            {
                ArmorPoints = r.ReadSingle(),
                CurrentDurability = r.ReadSingle(),
                MaxDurability = r.ReadSingle(),
            };
        }

        // ── Combat ───────────────────────────────────────────

        public static void WriteProjectile(this BinaryWriter w, ProjectileEntityState p)
        {
            w.WriteId(p.Id);
            w.WriteId(p.OwnerId);
            w.WriteVector(p.Position);
            w.WriteVector(p.Direction);
            w.Write(p.Speed);
            w.Write(p.Lifetime);
            w.Write(p.Damage);
            w.Write(p.ImpactImpulse);
            w.Write(p.HeadshotDamageMultiplier);
            w.Write(p.Penetration);
            w.Write(p.ArmorDamage);
            w.Write(p.BleedChance);
            w.WriteId(p.TargetedEntityId);
            w.Write((int)p.Archetype);
        }

        /// <summary>SpawnTime is the receiver's clock, the sender's means nothing here.</summary>
        public static ProjectileEntityState ReadProjectile(this BinaryReader r, float now)
        {
            return new ProjectileEntityState
            {
                Id = r.ReadId(),
                OwnerId = r.ReadId(),
                Position = r.ReadVector(),
                Direction = r.ReadVector(),
                Speed = r.ReadSingle(),
                Lifetime = r.ReadSingle(),
                Damage = r.ReadSingle(),
                ImpactImpulse = r.ReadSingle(),
                HeadshotDamageMultiplier = r.ReadSingle(),
                Penetration = r.ReadSingle(),
                ArmorDamage = r.ReadSingle(),
                BleedChance = r.ReadSingle(),
                TargetedEntityId = r.ReadId(),
                Archetype = (PayloadArchetypeKey)r.ReadInt32(),
                SpawnTime = now,
            };
        }

        public static void WriteHit(this BinaryWriter w, in HitSignal hit)
        {
            w.WriteId(hit.ProjectileId);
            w.WriteId(hit.TargetId);
            w.Write(hit.Damage);
            w.Write(hit.Penetration);
            w.Write(hit.ArmorDamage);
            w.Write(hit.BleedChance);
            w.WriteVector(hit.HitPoint);
            w.WriteId(hit.TargetedEntityId);
        }

        public static HitSignal ReadHit(this BinaryReader r)
        {
            return new HitSignal
            {
                ProjectileId = r.ReadId(),
                TargetId = r.ReadId(),
                Damage = r.ReadSingle(),
                Penetration = r.ReadSingle(),
                ArmorDamage = r.ReadSingle(),
                BleedChance = r.ReadSingle(),
                HitPoint = r.ReadVector(),
                TargetedEntityId = r.ReadId(),
            };
        }

        public static void WriteEvent(this BinaryWriter w, in RaidEvent e)
        {
            w.Write((byte)e.Type);
            w.WriteId(e.Id);
            w.WriteId(e.KillerId);
            w.WriteVector(e.Position);
            w.WriteVector(e.Direction);
            w.WriteVector(e.Velocity);
            w.WriteVector(e.ImpactImpulse);
            w.Write(e.CurrentHp);
            w.Write(e.MaxHp);
            w.Write(e.Damage);
            w.WriteText(e.StringPayload);
            w.WriteText(e.StringPayload2);
            w.Write((int)e.DeliveryPattern);
            w.Write((int)e.Archetype);
        }

        public static RaidEvent ReadEvent(this BinaryReader r)
        {
            return new RaidEvent
            {
                Type = (RaidEventType)r.ReadByte(),
                Id = r.ReadId(),
                KillerId = r.ReadId(),
                Position = r.ReadVector(),
                Direction = r.ReadVector(),
                Velocity = r.ReadVector(),
                ImpactImpulse = r.ReadVector(),
                CurrentHp = r.ReadSingle(),
                MaxHp = r.ReadSingle(),
                Damage = r.ReadSingle(),
                StringPayload = r.ReadText(),
                StringPayload2 = r.ReadText(),
                DeliveryPattern = (FiringPattern)r.ReadInt32(),
                Archetype = (PayloadArchetypeKey)r.ReadInt32(),
                IsReplicated = true,
            };
        }

        public static void WriteMotion(this BinaryWriter w, in RemoteMotionSample s)
        {
            w.WriteVector(s.Position);
            w.WriteVector(s.Velocity);
            w.WriteVector(s.Facing);
            w.WriteVector(s.Aim);
            w.WriteVector(s.RollDirection);
            w.Write((byte)((s.IsRolling ? 1 : 0) | (s.IsSprinting ? 2 : 0)));
        }

        public static RemoteMotionSample ReadMotion(this BinaryReader r, float now)
        {
            var sample = new RemoteMotionSample
            {
                Time = now,
                Position = r.ReadVector(),
                Velocity = r.ReadVector(),
                Facing = r.ReadVector(),
                Aim = r.ReadVector(),
                RollDirection = r.ReadVector(),
            };
            byte flags = r.ReadByte();
            sample.IsRolling = (flags & 1) != 0;
            sample.IsSprinting = (flags & 2) != 0;
            return sample;
        }
    }
}
