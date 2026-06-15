using UnityEngine;

namespace CrossReality.Input
{
    public static class ArenaDirection
    {
        /// <summary>
        /// Turns a camera-relative stick direction into arena space (X = arena right, Y = arena forward).
        /// Only directions are converted, so the arena's scale (small in AR) does not change the result.
        /// </summary>
        public static System.Numerics.Vector2 FromStick(Vector2 stick, Transform camera, Transform arena)
        {
            stick = Vector2.ClampMagnitude(stick, 1f);
            if (stick.sqrMagnitude < 0.0001f) return System.Numerics.Vector2.Zero;

            var up = arena.up;
            var forward = Vector3.ProjectOnPlane(camera.forward, up);
            // Looking straight down leaves no forward, so use the top of the screen instead.
            if (forward.sqrMagnitude < 0.0001f) forward = Vector3.ProjectOnPlane(camera.up, up);
            forward.Normalize();
            var right = Vector3.Cross(up, forward);

            var local = arena.InverseTransformDirection(right * stick.x + forward * stick.y);
            return new System.Numerics.Vector2(local.x, local.z);
        }
    }
}
