using System;
using System.Numerics;
using CrossReality.Core;

namespace CrossReality.Testing
{
    /// <summary>
    /// Simple scripted fighter for automated matches. It walks in, then attacks, blocks or dodges.
    /// The same seed always gives the same choices, so a failed run can be repeated.
    /// </summary>
    public sealed class BotInputProvider : IInteractionProvider
    {
        private const int DecisionTicks = 10;

        private readonly IMatchView _match;
        private readonly int _self;
        private readonly Random _random;
        private bool _block;

        public BotInputProvider(IMatchView match, int self, int seed)
        {
            _match = match;
            _self = self;
            _random = new Random(seed);
        }

        public CombatInput ReadInput(int tick)
        {
            var toOpponent = _match.GetFighter(1 - _self).Position - _match.GetFighter(_self).Position;
            var distance = toOpponent.Length();
            var direction = distance > 0.0001f ? toOpponent / distance : Vector2.UnitY;
            var inReach = distance <= CombatRules.AttackReach * 0.9f;

            var move = inReach ? Vector2.Zero : direction;
            var attack = false;
            var dodge = false;
            if (!inReach)
            {
                _block = false;
            }
            else if (tick % DecisionTicks == 0)
            {
                var roll = _random.NextDouble();
                attack = roll < 0.6;
                _block = roll >= 0.6 && roll < 0.8;
                dodge = roll >= 0.95;
                if (dodge) move = new Vector2(-direction.Y, direction.X);
            }

            return new CombatInput(move, attack, dodge, _block);
        }
    }
}
