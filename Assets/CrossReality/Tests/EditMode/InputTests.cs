using CrossReality.AI;
using CrossReality.Core;
using CrossReality.Input;
using CrossReality.Testing;
using NUnit.Framework;
using UnityEngine;

namespace CrossReality.Tests.EditMode
{
    public sealed class InputTests
    {
        private GameObject _camera;
        private GameObject _arena;

        [SetUp]
        public void SetUp()
        {
            _camera = new GameObject("Camera");
            _arena = new GameObject("Arena");
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_camera);
            Object.DestroyImmediate(_arena);
        }

        [Test]
        public void TouchPressIsDeliveredExactlyOnce()
        {
            var input = new ARInputProvider(_camera.transform, _arena.transform);
            input.PressAttack();
            input.PressDodge();

            var first = input.ReadInput(0);
            var second = input.ReadInput(1);

            Assert.IsTrue(first.AttackPressed);
            Assert.IsTrue(first.DodgePressed);
            Assert.IsFalse(second.AttackPressed);
            Assert.IsFalse(second.DodgePressed);
        }

        [Test]
        public void StickUpMeansAwayFromTheCameraAtAnyArenaScale()
        {
            _arena.transform.localScale = Vector3.one * 0.05f;
            _camera.transform.rotation = Quaternion.Euler(35f, 90f, 0f);
            var input = new ARInputProvider(_camera.transform, _arena.transform);
            input.SetStick(Vector2.up);

            var move = input.ReadInput(0).Move;

            Assert.AreEqual(1f, move.X, 0.001f);
            Assert.AreEqual(0f, move.Y, 0.001f);
        }

        [Test]
        public void VrProviderIsNotAvailableYet()
        {
            Assert.Throws<System.NotSupportedException>(() => new VRInputProvider().ReadInput(0));
        }
    }

    public sealed class DriverTests
    {
        [Test]
        public void AgentPressIsSentOnceAndBlockRepeats()
        {
            var agent = new AgentInputProvider(new CombatMatch(), 0);

            agent.SetDecision(0, AgentInputProvider.Attack);
            Assert.IsTrue(agent.ReadInput(0).AttackPressed);
            Assert.IsFalse(agent.ReadInput(1).AttackPressed);

            agent.SetDecision(0, AgentInputProvider.Block);
            Assert.IsTrue(agent.ReadInput(2).BlockHeld);
            Assert.IsTrue(agent.ReadInput(3).BlockHeld);
        }

        [TestCase(0, 1f)]
        [TestCase(1, -1f)]
        public void AgentMoveOneGoesTowardTheOpponent(int self, float expectedY)
        {
            var agent = new AgentInputProvider(new CombatMatch(), self);
            agent.SetDecision(1, 0);

            var move = agent.ReadInput(0).Move;

            Assert.AreEqual(0f, move.X, 0.001f);
            Assert.AreEqual(expectedY, move.Y, 0.001f);
        }

        [Test]
        public void SameBotSeedRepeatsTheSameMatch()
        {
            var first = PlayBots(7, out var firstPresses);
            var second = PlayBots(7, out var secondPresses);

            Assert.AreEqual(first.Tick, second.Tick);
            Assert.AreEqual(first.Result, second.Result);
            Assert.AreEqual(first.GetFighter(0).Position, second.GetFighter(0).Position);
            Assert.AreEqual(first.GetFighter(1).Position, second.GetFighter(1).Position);
            Assert.AreEqual(firstPresses, secondPresses);
            Assert.Greater(firstPresses, 0, "The bots never got close enough to attack.");
        }

        private static CombatMatch PlayBots(int seed, out int attackPresses)
        {
            var match = new CombatMatch();
            var first = new CountingProvider(new BotInputProvider(match, 0, seed));
            var second = new CountingProvider(new BotInputProvider(match, 1, seed + 1));
            for (var i = 0; i < CombatRules.MatchTicks; i++) match.Step(first, second);
            attackPresses = first.Attacks + second.Attacks;
            return match;
        }

        private sealed class CountingProvider : IInteractionProvider
        {
            private readonly IInteractionProvider _inner;
            public int Attacks { get; private set; }

            public CountingProvider(IInteractionProvider inner) => _inner = inner;

            public CombatInput ReadInput(int tick)
            {
                var input = _inner.ReadInput(tick);
                if (input.AttackPressed) Attacks++;
                return input;
            }
        }
    }
}
