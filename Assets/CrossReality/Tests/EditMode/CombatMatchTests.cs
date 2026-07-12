using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using CrossReality.Core;
using CrossReality.Testing;
using NUnit.Framework;

namespace CrossReality.Tests.EditMode
{
    /// <summary>The cases in section 8 of combat-spec.md, then the finer rules.</summary>
    public sealed class CombatMatchTests
    {
        private static readonly CombatInput Nothing = default;
        private static readonly CombatInput Attack = new CombatInput(Vector2.Zero, attackPressed: true);
        private static readonly CombatInput Dodge = new CombatInput(Vector2.Zero, dodgePressed: true);
        private static readonly CombatInput Block = new CombatInput(Vector2.Zero, blockHeld: true);

        private CombatMatch _match;
        private List<CombatEvent> _log;

        [SetUp]
        public void SetUp()
        {
            _match = new CombatMatch();
            _log = new List<CombatEvent>();
        }

        [Test]
        public void HitsAnOpponentWhoStandsStill()
        {
            Start(1.5f);
            Run(60, AttackAt(0), _ => Nothing);
            AssertOnly(CombatEventType.Hit, 20, 10);
            Assert.AreEqual(90, _match.GetFighter(1).Health);
        }

        [Test]
        public void MissesFromTooFarAway()
        {
            Start(2.9f);
            Run(60, AttackAt(0), _ => Nothing);
            AssertOnly(CombatEventType.Whiffed, 24, 0);
            Assert.AreEqual(100, _match.GetFighter(1).Health);
        }

        [TestCase(0f, 1f)]
        [TestCase(1f, 0f)]
        [TestCase(-1f, 0f)]
        public void WalkingAwayDoesNotEscape(float x, float y)
        {
            Start(1.5f);
            Run(60, AttackAt(0), _ => new CombatInput(new Vector2(x, y)));
            Assert.AreEqual(90, _match.GetFighter(1).Health);
        }

        [Test]
        public void SidewaysDodgeAvoidsDamage()
        {
            Start(1.5f);
            Run(60, AttackAt(0), t => t == 15 ? new CombatInput(Vector2.UnitX, dodgePressed: true) : Nothing);
            Assert.AreEqual(100, _match.GetFighter(1).Health);
        }

        [Test]
        public void BlockReducesDamageAndCostsStamina()
        {
            Start(1.5f);
            Run(21, AttackAt(0), _ => Block);
            AssertOnly(CombatEventType.Blocked, 20, 2);
            Assert.AreEqual(98, _match.GetFighter(1).Health);
            Assert.AreEqual(200 - 21 - 60, _match.GetFighter(1).Stamina);
        }

        [Test]
        public void CounterNineTicksAfterABlockIsGuaranteed()
        {
            Start(1.5f);
            Run(60, t => t == 0 ? Attack : Block, t => t < 29 ? Block : t == 29 ? Attack : Nothing);
            Assert.IsTrue(_log.Any(e => e.Type == CombatEventType.Hit && e.Attacker == 1 && e.Tick == 49));
        }

        [Test]
        public void CounterOneTickLaterCanBeBlocked()
        {
            Start(1.5f);
            Run(60, t => t == 0 ? Attack : Block, t => t < 30 ? Block : t == 30 ? Attack : Nothing);
            Assert.IsTrue(_log.Any(e => e.Type == CombatEventType.Blocked && e.Attacker == 1 && e.Tick == 50));
        }

        [Test]
        public void BlockingWithLowStaminaBreaksTheGuard()
        {
            Start(1.5f, stamina1: 80);
            Run(21, AttackAt(0), _ => Block);
            AssertOnly(CombatEventType.GuardBroken, 20, 2);
            Assert.AreEqual(FighterAction.GuardBroken, _match.GetFighter(1).Action);

            Run(48, _ => Nothing, _ => Nothing);
            Assert.AreEqual(FighterAction.GuardBroken, _match.GetFighter(1).Action);
            Run(1, _ => Nothing, _ => Nothing);
            Assert.AreEqual(FighterAction.Free, _match.GetFighter(1).Action);
        }

        [Test]
        public void SimultaneousAttacksBothHit()
        {
            Start(1.5f);
            Run(21, AttackAt(0), AttackAt(0));
            Assert.AreEqual(90, _match.GetFighter(0).Health);
            Assert.AreEqual(90, _match.GetFighter(1).Health);
            Assert.AreEqual(2, _log.Count(e => e.Type == CombatEventType.Hit && e.Tick == 20));
        }

        [Test]
        public void SimultaneousKnockoutIsADraw()
        {
            Start(1.5f, health0: 10, health1: 10);
            Run(30, AttackAt(0), AttackAt(0));
            Assert.AreEqual(MatchResult.Draw, _match.Result);
            Assert.AreEqual(1, _log.Count(e => e.Type == CombatEventType.MatchEnded));
        }

        [Test]
        public void KnockoutEndsTheMatchAndStopsTheClock()
        {
            Start(1.5f, health1: 10);
            Run(100, AttackAt(0), _ => Nothing);
            Assert.AreEqual(MatchResult.Fighter0Wins, _match.Result);
            Assert.AreEqual(21, _match.Tick);
            Assert.AreEqual(FighterAction.Dead, _match.GetFighter(1).Action);
            Assert.IsEmpty(_match.Events);
        }

        [TestCase(100, 90, MatchResult.Fighter0Wins)]
        [TestCase(90, 100, MatchResult.Fighter1Wins)]
        [TestCase(100, 100, MatchResult.Draw)]
        public void TimeLimitGoesToTheHealthierFighter(int health0, int health1, MatchResult expected)
        {
            Start(6f, health0: health0, health1: health1);
            Run(CombatRules.MatchTicks - 1, _ => Nothing, _ => Nothing);
            Assert.AreEqual(MatchResult.Running, _match.Result);
            Run(1, _ => Nothing, _ => Nothing);
            Assert.AreEqual(expected, _match.Result);
        }

        [Test]
        public void ACleanHitLeavesBothFreeOnTheSameTick()
        {
            Start(1.5f);
            Run(39, AttackAt(0), _ => Nothing);
            Assert.AreEqual(FighterAction.Attack, _match.GetFighter(0).Action);
            Assert.AreEqual(FighterAction.HitStun, _match.GetFighter(1).Action);
            Run(1, _ => Nothing, _ => Nothing);
            Assert.AreEqual(FighterAction.Free, _match.GetFighter(0).Action);
            Assert.AreEqual(FighterAction.Free, _match.GetFighter(1).Action);
        }

        [Test]
        public void DodgeMovesTheFullDistanceAndCostsStamina()
        {
            Start(4f);
            Run(15, _ => Nothing, t => t == 0 ? new CombatInput(Vector2.UnitX, dodgePressed: true) : Nothing);
            Assert.AreEqual(2.5f, _match.GetFighter(1).Position.X, 0.001f);
            Assert.AreEqual(160, _match.GetFighter(1).Stamina);
            Assert.AreEqual(FighterAction.Free, _match.GetFighter(1).Action);
        }

        [Test]
        public void DodgeWithoutDirectionGoesStraightBack()
        {
            Start(4f);
            Run(15, _ => Nothing, t => t == 0 ? Dodge : Nothing);
            Assert.AreEqual(4.5f, _match.GetFighter(1).Position.Y, 0.001f);
        }

        [Test]
        public void DodgeNeedsEnoughStamina()
        {
            Start(4f, stamina1: 39);
            Run(1, _ => Nothing, _ => Dodge);
            Assert.AreEqual(FighterAction.Free, _match.GetFighter(1).Action);
            Assert.AreEqual(40, _match.GetFighter(1).Stamina);
        }

        [TestCase(42, true)]
        [TestCase(41, false)]
        public void EarlyPressIsRememberedForEightTicks(int pressTick, bool remembered)
        {
            // A missed attack recovers until tick 50.
            Start(6f);
            Run(51, t => t == 0 || t == pressTick ? Attack : Nothing, _ => Nothing);
            Assert.AreEqual(remembered, _log.Any(e => e.Type == CombatEventType.AttackStarted && e.Tick == 50));
        }

        [Test]
        public void DodgeBeatsAttackAndAttackBeatsBlock()
        {
            Start(4f);
            Run(1, _ => new CombatInput(Vector2.Zero, true, true, true), _ => new CombatInput(Vector2.Zero, true, false, true));
            Assert.AreEqual(FighterAction.Dodge, _match.GetFighter(0).Action);
            Assert.AreEqual(FighterAction.Attack, _match.GetFighter(1).Action);
        }

        [Test]
        public void BlockDropsWithoutAStunWhenStaminaRunsOut()
        {
            Start(4f, stamina1: 5);
            Run(5, _ => Nothing, _ => Block);
            Assert.AreEqual(0, _match.GetFighter(1).Stamina);
            Assert.AreEqual(FighterAction.Free, _match.GetFighter(1).Action);
        }

        [Test]
        public void SpeedDependsOnDirectionAndBlocking()
        {
            Start(5f);
            Run(1, _ => new CombatInput(Vector2.UnitY), _ => new CombatInput(Vector2.UnitY));
            Assert.AreEqual(4f, _match.GetFighter(0).Velocity.Length(), 0.01f);
            Assert.AreEqual(3f, _match.GetFighter(1).Velocity.Length(), 0.01f);
            Run(1, _ => Nothing, _ => new CombatInput(Vector2.UnitX, blockHeld: true));
            Assert.AreEqual(1.5f, _match.GetFighter(1).Velocity.Length(), 0.01f);
        }

        [Test]
        public void BodiesStayApartAndInsideTheArena()
        {
            Start(6f);
            var walls = new CombatInput(Vector2.UnitY);
            for (var i = 0; i < 300; i++)
            {
                Run(1, _ => walls, _ => walls);
                var a = _match.GetFighter(0).Position;
                var b = _match.GetFighter(1).Position;
                Assert.LessOrEqual(Math.Max(a.Length(), b.Length()), 5.601f);
                Assert.GreaterOrEqual((a - b).Length(), 0.79f);
            }
        }

        [Test]
        public void EveryBotMatchFinishesInTime()
        {
            for (var seed = 0; seed < 200; seed++)
            {
                _match.Reset();
                var bot0 = new BotInputProvider(_match, 0, seed * 2);
                var bot1 = new BotInputProvider(_match, 1, seed * 2 + 1);
                while (_match.Result == MatchResult.Running) _match.Step(bot0, bot1);
                Assert.Less(_match.Tick, CombatRules.MatchTicks, $"Seed {seed} ran out of time.");
            }
        }

        private void Start(float distance, int health0 = 100, int health1 = 100, int stamina1 = 200)
        {
            _match.Reset(
                new FighterStart(new Vector2(0f, -distance / 2f), health0),
                new FighterStart(new Vector2(0f, distance / 2f), health1, stamina1));
        }

        private void Run(int ticks, Func<int, CombatInput> fighter0, Func<int, CombatInput> fighter1)
        {
            var first = new Script(fighter0);
            var second = new Script(fighter1);
            for (var i = 0; i < ticks; i++)
            {
                _match.Step(first, second);
                _log.AddRange(_match.Events);
            }
        }

        /// <summary>The attack had this one outcome and nothing else happened.</summary>
        private void AssertOnly(CombatEventType type, int tick, int damage)
        {
            var outcomes = _log.Where(e => e.Type != CombatEventType.AttackStarted).ToList();
            Assert.AreEqual(1, outcomes.Count);
            Assert.AreEqual(type, outcomes[0].Type);
            Assert.AreEqual(tick, outcomes[0].Tick);
            Assert.AreEqual(damage, outcomes[0].Damage);
        }

        private static Func<int, CombatInput> AttackAt(int tick) => t => t == tick ? Attack : Nothing;

        private sealed class Script : IInteractionProvider
        {
            private readonly Func<int, CombatInput> _input;
            public Script(Func<int, CombatInput> input) => _input = input;
            public CombatInput ReadInput(int tick) => _input(tick);
        }
    }
}
