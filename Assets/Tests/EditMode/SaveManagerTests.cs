using System;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Save;
using State;
using UnityEngine;
using UnityEngine.TestTools;

namespace Tests.EditMode
{
    [TestFixture]
    public class SaveManagerTests
    {
        string _dir;
        string _path;

        [SetUp]
        public void SetUp()
        {
            // Never touch the real profile.
            _dir = Path.Combine(Path.GetTempPath(), "ExtractionRaidTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _path = Path.Combine(_dir, "save.json");
        }

        [TearDown]
        public void TearDown() => Directory.Delete(_dir, true);

        static SaveData WithCredits(int credits) => new SaveData { Credits = credits };

        static void ExpectDamagedFile() =>
            LogAssert.Expect(LogType.Error, new Regex("Save file is damaged"));

        [Test]
        public void EditorProfile_IsIndependentOfExistingPlayerSaveAndBackup()
        {
            var editor = SaveManager.GetProfilePath(_dir, Application.isEditor);
            var player = SaveManager.GetProfilePath(_dir, isEditor: false);
            Assert.AreEqual(_path, player);
            Assert.AreEqual(Path.Combine(_dir, "save_editor.json"), editor);

            Assert.IsTrue(SaveManager.Save(WithCredits(1), player));
            Assert.IsTrue(SaveManager.Save(WithCredits(2), player));
            Assert.IsFalse(SaveManager.HasSave(editor));
            Assert.IsNull(SaveManager.Load(editor));

            Assert.IsTrue(SaveManager.Save(WithCredits(10), editor));
            Assert.IsTrue(SaveManager.Save(WithCredits(20), editor));
            File.Delete(editor);
            Assert.AreEqual(10, SaveManager.Load(editor).Credits);
            SaveManager.Delete(editor);

            Assert.IsFalse(SaveManager.HasSave(editor));
            Assert.AreEqual(2, SaveManager.Load(player).Credits);
            Assert.AreEqual(1, SaveManager.Load(player + ".bak").Credits);
        }

        [Test]
        public void Load_WithoutFiles_ReturnsNull()
        {
            Assert.IsFalse(SaveManager.HasSave(_path));
            Assert.IsNull(SaveManager.Load(_path));
        }

        [Test]
        public void Save_KeepsPreviousSaveAsBackup()
        {
            Assert.IsTrue(SaveManager.Save(WithCredits(1), _path));
            Assert.IsTrue(SaveManager.Save(WithCredits(2), _path));

            Assert.AreEqual(2, SaveManager.Load(_path).Credits);
            Assert.AreEqual(1, SaveManager.Load(_path + ".bak").Credits);
            Assert.IsFalse(File.Exists(_path + ".tmp"));
        }

        [TestCase("")]
        [TestCase("{\"Credits\": 2, \"Inven")]
        public void Load_DamagedFile_UsesBackupAndKeepsDamagedCopy(string damaged)
        {
            SaveManager.Save(WithCredits(1), _path);
            SaveManager.Save(WithCredits(2), _path);
            File.WriteAllText(_path, damaged);

            ExpectDamagedFile();
            Assert.AreEqual(1, SaveManager.Load(_path).Credits);
            Assert.AreEqual(1, Directory.GetFiles(_dir, "*.damaged-*").Length);
        }

        [Test]
        public void Load_MissingFile_UsesBackup()
        {
            SaveManager.Save(WithCredits(1), _path);
            SaveManager.Save(WithCredits(2), _path);
            File.Delete(_path);

            Assert.IsTrue(SaveManager.HasSave(_path));
            Assert.AreEqual(1, SaveManager.Load(_path).Credits);
        }

        [Test]
        public void Load_IgnoresInterruptedWrite()
        {
            SaveManager.Save(WithCredits(1), _path);
            File.WriteAllText(_path + ".tmp", "{\"Credits\": 2");

            Assert.AreEqual(1, SaveManager.Load(_path).Credits);
            Assert.IsTrue(SaveManager.Save(WithCredits(3), _path));
            Assert.AreEqual(3, SaveManager.Load(_path).Credits);
        }

        [Test]
        public void Save_OverDamagedFile_DoesNotReplaceGoodBackup()
        {
            SaveManager.Save(WithCredits(1), _path);
            SaveManager.Save(WithCredits(2), _path);
            File.WriteAllText(_path, "{");

            ExpectDamagedFile();
            Assert.IsTrue(SaveManager.Save(WithCredits(3), _path));

            Assert.AreEqual(3, SaveManager.Load(_path).Credits);
            Assert.AreEqual(1, SaveManager.Load(_path + ".bak").Credits);
        }

        [Test]
        public void Save_WhenWriteFails_LeavesCurrentSaveIntact()
        {
            SaveManager.Save(WithCredits(1), _path);
            Directory.CreateDirectory(_path + ".tmp"); // blocks the temporary file

            LogAssert.Expect(LogType.Error, new Regex("Save failed"));
            Assert.IsFalse(SaveManager.Save(WithCredits(2), _path));
            Assert.AreEqual(1, SaveManager.Load(_path).Credits);
        }

        [Test]
        public void Delete_RemovesBackupToo()
        {
            SaveManager.Save(WithCredits(1), _path);
            SaveManager.Save(WithCredits(2), _path);

            SaveManager.Delete(_path);

            Assert.IsFalse(SaveManager.HasSave(_path));
            Assert.IsNull(SaveManager.Load(_path));
        }

        [Test]
        public void WeaponAttachments_SurviveJsonRoundTrip()
        {
            var config = new WeaponConfiguration(
                new PayloadCoreInstance("BallisticRound", RarityTier.Rare),
                new DeliveryCoreInstance("Auto", RarityTier.Common), null, 17)
            {
                Attachments = new[]
                {
                    new AttachmentInstance(AttachmentSlot.Optic, "TestOptic"),
                    new AttachmentInstance(AttachmentSlot.Muzzle, "TestMuzzle"),
                },
                AmmoId = "Ammo_Rifle_Ultra",
            };

            var json = JsonUtility.ToJson(WeaponConfigSaveData.FromConfig(config));
            var restored = JsonUtility.FromJson<WeaponConfigSaveData>(json).ToConfig();

            CollectionAssert.AreEqual(config.Attachments, restored.Attachments);
            Assert.AreEqual(17, restored.AmmoInMagazine);
            Assert.AreEqual("Ammo_Rifle_Ultra", restored.AmmoId);
        }

        [Test]
        public void LegacyWeaponWithoutAttachments_StillLoads()
        {
            const string json = "{\"PayloadId\":\"BallisticRound\",\"PayloadRarity\":1," +
                                "\"DeliveryId\":\"Auto\",\"DeliveryRarity\":0,\"AmmoInMagazine\":9}";

            var restored = JsonUtility.FromJson<WeaponConfigSaveData>(json).ToConfig();

            Assert.AreEqual("BallisticRound", restored.Payload.DefinitionId);
            Assert.AreEqual(9, restored.AmmoInMagazine);
            Assert.IsNull(restored.Attachments);
        }
    }
}
