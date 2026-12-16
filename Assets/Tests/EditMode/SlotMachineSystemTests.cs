using NUnit.Framework;
using Session;
using State;
using Systems;
using UnityEngine;

public class SlotMachineSystemTests
{
    RaidState _state;
    Player _wallet;
    WorkbenchState _machine;

    [SetUp]
    public void Setup()
    {
        _wallet = new Player();
        _wallet.ProfileState.Credits = 10;
        _state = RaidState.Create(() => new EId(2));
        _machine = WorkbenchState.Create(_state.AllocateEId(), Vector3.zero, BuildingKind.SlotMachine);
        _state.Workbenches.Add(_machine);
        _state.PlayerEntity = PlayerEntityState.Create(new EId(1), Vector3.forward);
        _state.PlayerEntity.CraftTargetId = _machine.Id;
    }

    [TestCase(0, 1, 2, 0)]
    [TestCase(7, 0, 1, 3)]
    [TestCase(2, 1, 8, 5)]
    [TestCase(1, 8, 2, 6)]
    [TestCase(8, 2, 8, 7)]
    [TestCase(7, 0, 7, 7)]
    public void HighlightsOnlyPaidSymbols(int a, int b, int c, int mask)
    {
        Assert.IsTrue(SlotMachineSystem.TrySpin(_state, _wallet, SlotConfig.Default,
            a + 9 * b + 81 * c, out var spin));
        Assert.AreEqual(mask, spin.WinningReels);
    }

    [TestCase(0, 1, 2, 0)]
    [TestCase(2, 1, 8, 10)]
    [TestCase(8, 2, 8, 120)]
    [TestCase(7, 0, 7, 300)]
    public void SettlesByVisibleSymbols(int a, int b, int c, int expected)
    {
        int roll = a + 9 * b + 81 * c;
        Assert.IsTrue(SlotMachineSystem.TrySpin(_state, _wallet, SlotConfig.Default, roll, out var spin));
        Assert.AreEqual((a, b, c, expected), (spin.Left, spin.Middle, spin.Right, spin.Payout));
        Assert.AreEqual(expected, _wallet.Credits);
        Assert.AreEqual(expected, _wallet.ToSaveData().Credits);
    }

    [TestCase(0, 1, 2, 0)]
    [TestCase(2, 1, 8, 25)]
    [TestCase(8, 2, 8, 175)]
    [TestCase(7, 0, 7, 500)]
    public void UsesConfiguredBetAndMultipliers(int a, int b, int c, int expected)
    {
        _wallet.ProfileState.Credits = 25;
        var config = new SlotConfig { Bet = 25, Triple = 7, Jackpot = 20 };
        Assert.IsTrue(SlotMachineSystem.TrySpin(_state, _wallet, config, a + 9 * b + 81 * c, out var spin));
        Assert.AreEqual(expected, spin.Payout);
        Assert.AreEqual(expected, _wallet.Credits);
    }

    [TestCase(9, 0)]
    [TestCase(10, -1)]
    [TestCase(10, 729)]
    [TestCase(int.MaxValue, 0)]
    public void RejectsWithoutCharging(int credits, int roll)
    {
        _wallet.ProfileState.Credits = credits;
        Assert.IsFalse(SlotMachineSystem.TrySpin(_state, _wallet, SlotConfig.Default, roll, out _));
        Assert.AreEqual(credits, _wallet.Credits);
    }

    [Test]
    public void RequiresAnActiveNearbyMachine()
    {
        _machine.Kind = BuildingKind.Stash;
        Assert.IsFalse(SlotMachineSystem.TrySpin(_state, _wallet, SlotConfig.Default, 0, out _));
        _machine.Kind = BuildingKind.SlotMachine;
        _state.PlayerEntity.Position = Vector3.right * 10;
        Assert.IsFalse(SlotMachineSystem.TrySpin(_state, _wallet, SlotConfig.Default, 0, out _));
        _state.PlayerEntity.Position = Vector3.forward;
        _state.PlayerEntity.CraftTargetId = EId.None;
        Assert.IsFalse(SlotMachineSystem.TrySpin(_state, _wallet, SlotConfig.Default, 0, out _));
        Assert.AreEqual(10, _wallet.Credits);
    }
}
