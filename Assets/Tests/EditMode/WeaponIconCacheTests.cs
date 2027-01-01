using NUnit.Framework;
using State;
using View.UI;

namespace Tests.EditMode
{
    public class WeaponIconCacheTests
    {
        static WeaponConfiguration Build(string payload = "BallisticRound", string delivery = "Auto") =>
            new(new PayloadCoreInstance(payload, default), new DeliveryCoreInstance(delivery, default), null, 0);

        static string Key(WeaponConfiguration build) =>
            WeaponIconCache.VisualKey(build, id => id == "RedDot" || id == "MuzzleBrake");

        [Test]
        public void BothCoreIdsAffectPicture()
        {
            Assert.AreNotEqual(Key(Build()), Key(Build("LaserCharge")));
            Assert.AreNotEqual(Key(Build()), Key(Build(delivery: "Scatter")));
        }

        [Test]
        public void AmmunitionRarityAndInvisibleModsReusePicture()
        {
            var build = Build();
            build.AmmoInMagazine = 7;
            build.AmmoId = "Ammo_Rifle_Ultra";
            build.Payload = new PayloadCoreInstance("BallisticRound", RarityTier.Uncommon);
            build.Attachments = new[] { new AttachmentInstance(AttachmentSlot.Grip, "VerticalGrip") };
            Assert.AreEqual(Key(Build()), Key(build));
        }

        [Test]
        public void VisibleModsAffectPictureRegardlessOfInstallOrder()
        {
            var scope = new AttachmentInstance(AttachmentSlot.Optic, "RedDot");
            var brake = new AttachmentInstance(AttachmentSlot.Muzzle, "MuzzleBrake");
            var build = Build();
            build.Attachments = new[] { scope };
            var scoped = Key(build);
            Assert.AreNotEqual(Key(Build()), scoped);
            build.Attachments = new[] { scope, brake };
            var both = Key(build);
            Assert.AreNotEqual(scoped, both);
            build.Attachments = new[] { brake, scope };
            Assert.AreEqual(both, Key(build));
        }

        [Test]
        public void RequestsForSameAssemblySharePendingWork()
        {
            using var cache = new WeaponIconCache(null);
            var first = cache.Request(Build());
            Assert.NotNull(first);
            Assert.AreSame(first, cache.Request(Build()));
            Assert.AreNotSame(first, cache.Request(Build("LaserCharge")));
            Assert.IsNull(cache.Request(default));
        }
    }
}
