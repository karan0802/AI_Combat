using System;
using CrossReality.Core;

namespace CrossReality.Input
{
    /// <summary>
    /// Phase 2 placeholder. It will read OpenXR controllers and fill CombatInput.Aim as well.
    /// It throws so that nobody ships it by accident.
    /// </summary>
    public sealed class VRInputProvider : IInteractionProvider
    {
        public CombatInput ReadInput(int tick)
        {
            throw new NotSupportedException("VR input is planned for Phase 2.");
        }
    }
}
