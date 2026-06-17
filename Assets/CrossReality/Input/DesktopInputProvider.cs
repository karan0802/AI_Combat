using CrossReality.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CrossReality.Input
{
    /// <summary>
    /// WASD to move, left mouse to attack, Space to dodge, right mouse to block.
    /// Call Poll() every rendered frame. Presses are kept until the next tick reads them, because
    /// a frame can pass without a tick and the press would otherwise be lost.
    /// </summary>
    public sealed class DesktopInputProvider : IInteractionProvider
    {
        private readonly Transform _camera;
        private readonly Transform _arena;
        private PressLatch _attack;
        private PressLatch _dodge;
        private System.Numerics.Vector2 _move;
        private bool _block;

        public DesktopInputProvider(Transform camera, Transform arena)
        {
            _camera = camera;
            _arena = arena;
        }

        public void Poll()
        {
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;

            var stick = Vector2.zero;
            if (keyboard != null)
            {
                if (keyboard.wKey.isPressed) stick.y += 1f;
                if (keyboard.sKey.isPressed) stick.y -= 1f;
                if (keyboard.dKey.isPressed) stick.x += 1f;
                if (keyboard.aKey.isPressed) stick.x -= 1f;
                if (keyboard.spaceKey.wasPressedThisFrame) _dodge.Press();
            }

            _block = mouse != null && mouse.rightButton.isPressed;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame) _attack.Press();
            _move = ArenaDirection.FromStick(stick, _camera, _arena);
        }

        public CombatInput ReadInput(int tick)
        {
            return new CombatInput(_move, _attack.Consume(), _dodge.Consume(), _block);
        }
    }
}
