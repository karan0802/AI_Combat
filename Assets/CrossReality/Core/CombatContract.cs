// Shared contract between the combat rules and everything that drives or watches a fighter.
// Rules and reasoning: combat-spec.md. No UnityEngine here, so the rules and
// their tests also run with plain `dotnet test`. Drivers convert to and from UnityEngine.Vector2.
using System.Numerics;

namespace CrossReality.Core
{
    /// <summary>What one fighter wants to do on one simulation tick.</summary>
    public readonly struct CombatInput
    {
        /// <summary>Arena space: X = arena right, Y = arena forward (Unity z). Length 0..1.</summary>
        public readonly Vector2 Move;

        /// <summary>Arena-space facing request. Zero means "auto-face the opponent". Reserved for VR.</summary>
        public readonly Vector2 Aim;

        /// <summary>True only on the tick the press is delivered, never while held.</summary>
        public readonly bool AttackPressed;

        /// <summary>True only on the tick the press is delivered, never while held.</summary>
        public readonly bool DodgePressed;

        /// <summary>True on every tick the block control is down.</summary>
        public readonly bool BlockHeld;

        public CombatInput(Vector2 move, bool attackPressed = false, bool dodgePressed = false,
                           bool blockHeld = false, Vector2 aim = default)
        {
            Move = move.LengthSquared() > 1f ? Vector2.Normalize(move) : move;
            Aim = aim;
            AttackPressed = attackPressed;
            DodgePressed = dodgePressed;
            BlockHeld = blockHeld;
        }
    }

    /// <summary>
    /// Implemented by the desktop, touch, VR, trained-agent and test-bot drivers.
    /// The match calls ReadInput exactly once per fighter per tick.
    /// </summary>
    public interface IInteractionProvider
    {
        CombatInput ReadInput(int tick);
    }

    public enum FighterAction { Free, Attack, Dodge, Block, HitStun, GuardBroken, Dead }

    /// <summary>Read-only copy of one fighter, for the agent, bot, HUD and animation.</summary>
    public readonly struct FighterSnapshot
    {
        public readonly Vector2 Position;      // metres, arena space, centre = (0,0)
        public readonly Vector2 Facing;        // unit vector, arena space
        public readonly int Health;            // 0..CombatRules.MaxHealth
        public readonly int Stamina;           // 0..CombatRules.MaxStamina
        public readonly FighterAction Action;
        public readonly int TicksInAction;     // 0 on the tick the action starts
        public readonly int TicksLeft;         // 0 for Free, Block, Dead. Attack assumes a miss until it hits
        public readonly Vector2 Velocity;      // metres per second, arena space

        // Would this action start if requested now? Use these for the agent's action mask.
        public bool CanAttack => Action == FighterAction.Free || Action == FighterAction.Block;
        public bool CanDodge => CanAttack && Stamina >= CombatRules.DodgeStamina;
        public bool CanBlock => CanAttack && Stamina > 0;

        public FighterSnapshot(Vector2 position, Vector2 facing, int health, int stamina,
                               FighterAction action, int ticksInAction, int ticksLeft, Vector2 velocity)
        {
            Position = position;
            Facing = facing;
            Health = health;
            Stamina = stamina;
            Action = action;
            TicksInAction = ticksInAction;
            TicksLeft = ticksLeft;
            Velocity = velocity;
        }
    }

    public enum MatchResult { Running, Fighter0Wins, Fighter1Wins, Draw }

    /// <summary>What drivers may see. Pass it to the agent and bot constructors.</summary>
    public interface IMatchView
    {
        int Tick { get; }
        MatchResult Result { get; }
        FighterSnapshot GetFighter(int index); // 0 or 1
    }

    public enum CombatEventType { AttackStarted, Hit, Blocked, GuardBroken, Dodged, Whiffed, MatchEnded }

    /// <summary>Emitted by the rules. Used by rewards, tests, sound and effects.</summary>
    public readonly struct CombatEvent
    {
        public readonly int Tick;
        public readonly CombatEventType Type;
        public readonly int Attacker;          // fighter index, or -1 for MatchEnded
        public readonly int Damage;            // health removed by this event

        public CombatEvent(int tick, CombatEventType type, int attacker, int damage = 0)
        {
            Tick = tick;
            Type = type;
            Attacker = attacker;
            Damage = damage;
        }
    }

    /// <summary>All tunable numbers. Times are ticks: 1 tick = 0.02 s.</summary>
    public static class CombatRules
    {
        public const int TicksPerSecond = 50;  // Unity's default Fixed Timestep

        public const int MaxHealth = 100;
        public const int MaxStamina = 200;
        public const int MatchTicks = 4500;    // 90 s

        public const float ArenaRadius = 6f;
        public const float SpawnDistance = 3f; // each fighter, from the centre
        public const float BodyRadius = 0.4f;

        public const float ForwardSpeed = 4f;  // m/s
        public const float StrafeBackSpeed = 3f;
        public const float BlockMoveSpeed = 1.5f;
        public const float TurnSpeed = 540f;   // degrees/s
        public const float WindupTurnSpeed = 180f;

        public const int AttackWindup = 20;
        public const int AttackActive = 5;
        public const int AttackRecoveryHit = 15;
        public const int AttackRecoveryMiss = 25; // whiffed or blocked
        public const float AttackReach = 1.8f;    // centre to centre
        public const float AttackHalfAngle = 45f;
        public const float AttackLunge = 1f;      // spread evenly over the windup
        public const int AttackDamage = 10;
        public const int HitStunTicks = 20;

        public const int DodgeTicks = 15;
        public const int DodgeInvulnerable = 10;  // first ticks of the dodge
        public const float DodgeDistance = 2.5f;
        public const int DodgeStamina = 40;

        public const float BlockHalfAngle = 90f;
        public const int BlockChipDamage = 2;
        public const int BlockHitStamina = 60;
        public const int BlockHoldStamina = 1;    // per tick
        public const int StaminaRegen = 1;        // per tick, except while blocking or dodging
        public const int GuardBrokenTicks = 50;

        public const int InputBufferTicks = 8;
    }
}
