using CrossReality.Core;
using UnityEngine;

namespace CrossReality.Input
{
    /// <summary>
    /// Input for the touch overlay. The joystick and buttons (not built yet) call the Set and Press
    /// methods. This class does not need AR Foundation, so it can also be tested on desktop.
    /// </summary>
    public sealed class ARInputProvider : IInteractionProvider
    {
        private readonly Transform _camera;
        private readonly Transform _arena;
        private PressLatch _attack;
        private PressLatch _dodge;
        private Vector2 _stick;
        private bool _block;

        public ARInputProvider(Transform arCamera, Transform arena)
        {
            _camera = arCamera;
            _arena = arena;
        }

        public void SetStick(Vector2 stick) => _stick = stick;
        public void SetBlock(bool held) => _block = held;
        public void PressAttack() => _attack.Press();
        public void PressDodge() => _dodge.Press();

        public CombatInput ReadInput(int tick)
        {
            var move = ArenaDirection.FromStick(_stick, _camera, _arena);
            return new CombatInput(move, _attack.Consume(), _dodge.Consume(), _block);
        }
    }
}
