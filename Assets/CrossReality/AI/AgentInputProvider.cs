using System;
using System.Numerics;
using CrossReality.Core;

namespace CrossReality.AI
{
    /// <summary>
    /// Turns the agent's two discrete actions into CombatInput.
    /// Presses are sent once per decision. Movement and block repeat until the next decision.
    /// </summary>
    public sealed class AgentInputProvider : IInteractionProvider
    {
        /// <summary>0 = stand still, 1..8 = directions in 45 degree steps, starting toward the opponent.</summary>
        public const int MoveActions = 9;

        /// <summary>0 = none, 1 = attack, 2 = block, 3 = dodge.</summary>
        public const int CombatActions = 4;

        public const int Attack = 1;
        public const int Block = 2;
        public const int Dodge = 3;

        private readonly IMatchView _match;
        private readonly int _self;
        private int _move;
        private int _action;
        private bool _pressPending;

        public AgentInputProvider(IMatchView match, int self)
        {
            _match = match;
            _self = self;
        }

        public void SetDecision(int move, int action)
        {
            _move = move;
            _action = action;
            _pressPending = action == Attack || action == Dodge;
        }

        public CombatInput ReadInput(int tick)
        {
            var press = _pressPending;
            _pressPending = false;
            return new CombatInput(
                MoveDirection(),
                press && _action == Attack,
                press && _action == Dodge,
                _action == Block);
        }

        private Vector2 MoveDirection()
        {
            if (_move == 0) return Vector2.Zero;

            var toOpponent = _match.GetFighter(1 - _self).Position - _match.GetFighter(_self).Position;
            var forward = toOpponent.LengthSquared() > 0.0001f
                ? Vector2.Normalize(toOpponent)
                : _match.GetFighter(_self).Facing;
            var right = new Vector2(forward.Y, -forward.X);
            var angle = (_move - 1) * MathF.PI / 4f;
            return forward * MathF.Cos(angle) + right * MathF.Sin(angle);
        }
    }
}
