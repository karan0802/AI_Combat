using System;
using System.Collections.Generic;
using System.Numerics;

namespace CrossReality.Core
{
    /// <summary>Where and how one fighter starts. The other fighter is always faced.</summary>
    public readonly struct FighterStart
    {
        public readonly Vector2 Position;
        public readonly int Health;
        public readonly int Stamina;

        public FighterStart(Vector2 position, int health = CombatRules.MaxHealth, int stamina = CombatRules.MaxStamina)
        {
            Position = position;
            Health = health;
            Stamina = stamina;
        }
    }

    /// <summary>
    /// The whole fight, one tick at a time, following combat-spec.md. It has no Unity code and no
    /// randomness, so the same inputs always give the same match.
    /// </summary>
    public sealed class CombatMatch : IMatchView
    {
        private const int WindupAndActive = CombatRules.AttackWindup + CombatRules.AttackActive;
        private const float TickSeconds = 1f / CombatRules.TicksPerSecond;

        private enum Press { None, Attack, Dodge }
        private enum Contact { None, Evaded, Hit, Blocked, GuardBroken }

        private sealed class Fighter
        {
            public Vector2 Position;
            public Vector2 Facing;
            public Vector2 Velocity;
            public int Health;
            public int Stamina;
            public FighterAction Action;
            public int TicksInAction;
            public int Duration;         // 0 for actions with no fixed length
            public bool AttackConnected; // each attack hits at most once
            public bool AttackEvaded;    // would have hit, but the opponent was dodging
            public Vector2 DodgeDirection;
            public Press Buffered;
            public int BufferedAt;
            public CombatInput Input;

            public bool CanAct => Action == FighterAction.Free || Action == FighterAction.Block;

            public bool IsWindingUp => Action == FighterAction.Attack && TicksInAction < CombatRules.AttackWindup;

            public bool IsAttackActive => Action == FighterAction.Attack && !AttackConnected
                && TicksInAction >= CombatRules.AttackWindup && TicksInAction < WindupAndActive;

            public void Begin(FighterAction action, int duration = 0)
            {
                Action = action;
                TicksInAction = 0;
                Duration = duration;
            }
        }

        private readonly Fighter[] _fighters = { new Fighter(), new Fighter() };
        private readonly List<CombatEvent> _events = new List<CombatEvent>();

        public int Tick { get; private set; }
        public MatchResult Result { get; private set; }

        /// <summary>Events from the latest Step only.</summary>
        public IReadOnlyList<CombatEvent> Events => _events;

        public CombatMatch() => Reset();

        public void Reset()
        {
            Reset(new FighterStart(new Vector2(0f, -CombatRules.SpawnDistance)),
                  new FighterStart(new Vector2(0f, CombatRules.SpawnDistance)));
        }

        /// <summary>Starts from a chosen position, for tests and varied training starts.</summary>
        public void Reset(FighterStart fighter0, FighterStart fighter1)
        {
            Tick = 0;
            Result = MatchResult.Running;
            _events.Clear();
            var direction = DirectionOr(fighter1.Position - fighter0.Position, Vector2.UnitY);
            Place(_fighters[0], fighter0, direction);
            Place(_fighters[1], fighter1, -direction);
        }

        public FighterSnapshot GetFighter(int index)
        {
            var f = _fighters[index];
            var ticksLeft = f.Duration > 0 ? f.Duration - f.TicksInAction : 0;
            return new FighterSnapshot(f.Position, f.Facing, f.Health, f.Stamina, f.Action,
                f.TicksInAction, ticksLeft, f.Velocity);
        }

        /// <summary>Advances one tick. Does nothing once the match has a result.</summary>
        public void Step(IInteractionProvider fighter0, IInteractionProvider fighter1)
        {
            _events.Clear();
            if (Result != MatchResult.Running) return;

            // Read both inputs before changing anything, so both sides see the same state.
            _fighters[0].Input = fighter0.ReadInput(Tick);
            _fighters[1].Input = fighter1.ReadInput(Tick);

            StartActions(0);
            StartActions(1);
            TurnAndMove();
            ResolveHits();
            UpdateTimers(_fighters[0]);
            UpdateTimers(_fighters[1]);

            var tick = Tick++;
            Result = FindResult();
            if (Result != MatchResult.Running)
            {
                _events.Add(new CombatEvent(tick, CombatEventType.MatchEnded, -1));
            }
        }

        private static void Place(Fighter fighter, FighterStart start, Vector2 facing)
        {
            fighter.Position = start.Position;
            fighter.Facing = facing;
            fighter.Velocity = Vector2.Zero;
            fighter.Health = start.Health;
            fighter.Stamina = start.Stamina;
            fighter.Buffered = Press.None;
            fighter.Begin(FighterAction.Free);
        }

        private void StartActions(int index)
        {
            var f = _fighters[index];

            // The newest press replaces an older one. On the same tick, dodge beats attack.
            if (f.Input.DodgePressed || f.Input.AttackPressed)
            {
                f.Buffered = f.Input.DodgePressed ? Press.Dodge : Press.Attack;
                f.BufferedAt = Tick;
            }
            else if (Tick - f.BufferedAt > CombatRules.InputBufferTicks)
            {
                f.Buffered = Press.None;
            }

            if (!f.CanAct) return;

            var press = f.Buffered;
            f.Buffered = Press.None;

            if (press == Press.Attack)
            {
                f.AttackConnected = false;
                f.AttackEvaded = false;
                f.Begin(FighterAction.Attack, WindupAndActive + CombatRules.AttackRecoveryMiss);
                _events.Add(new CombatEvent(Tick, CombatEventType.AttackStarted, index));
            }
            else if (press == Press.Dodge && f.Stamina >= CombatRules.DodgeStamina)
            {
                f.Stamina -= CombatRules.DodgeStamina;
                f.DodgeDirection = DirectionOr(f.Input.Move, -f.Facing);
                f.Begin(FighterAction.Dodge, CombatRules.DodgeTicks);
            }
            else if (f.Input.BlockHeld && f.Stamina > 0)
            {
                if (f.Action != FighterAction.Block) f.Begin(FighterAction.Block);
            }
            else if (f.Action == FighterAction.Block)
            {
                f.Begin(FighterAction.Free);
            }
        }

        private void TurnAndMove()
        {
            var a = _fighters[0];
            var b = _fighters[1];
            var toB = b.Position - a.Position;
            Turn(a, toB);
            Turn(b, -toB);

            var newA = KeepInside(a.Position + Movement(a));
            var newB = KeepInside(b.Position + Movement(b));
            Separate(ref newA, ref newB);

            a.Velocity = (newA - a.Position) * CombatRules.TicksPerSecond;
            b.Velocity = (newB - b.Position) * CombatRules.TicksPerSecond;
            a.Position = newA;
            b.Position = newB;
        }

        private static void Turn(Fighter f, Vector2 toOpponent)
        {
            float degreesPerSecond;
            if (f.CanAct || f.Action == FighterAction.Dodge) degreesPerSecond = CombatRules.TurnSpeed;
            else if (f.IsWindingUp) degreesPerSecond = CombatRules.WindupTurnSpeed;
            else return; // locked while striking, recovering or stunned

            var wanted = f.Input.Aim != Vector2.Zero ? f.Input.Aim : toOpponent;
            if (wanted == Vector2.Zero) return;

            var cross = f.Facing.X * wanted.Y - f.Facing.Y * wanted.X;
            var angle = MathF.Atan2(cross, Vector2.Dot(f.Facing, wanted));
            var limit = Radians(degreesPerSecond) * TickSeconds;
            angle = Math.Clamp(angle, -limit, limit);

            var cos = MathF.Cos(angle);
            var sin = MathF.Sin(angle);
            f.Facing = Vector2.Normalize(new Vector2(
                f.Facing.X * cos - f.Facing.Y * sin,
                f.Facing.X * sin + f.Facing.Y * cos));
        }

        /// <summary>How far this fighter tries to move this tick, in metres.</summary>
        private static Vector2 Movement(Fighter f)
        {
            switch (f.Action)
            {
                case FighterAction.Free:
                    var forward = IsWithin(f.Facing, f.Input.Move, 45f);
                    var speed = forward ? CombatRules.ForwardSpeed : CombatRules.StrafeBackSpeed;
                    return f.Input.Move * speed * TickSeconds;
                case FighterAction.Block:
                    return f.Input.Move * CombatRules.BlockMoveSpeed * TickSeconds;
                case FighterAction.Dodge:
                    return f.DodgeDirection * CombatRules.DodgeDistance / CombatRules.DodgeTicks;
                case FighterAction.Attack when f.IsWindingUp:
                    return f.Facing * CombatRules.AttackLunge / CombatRules.AttackWindup;
                default:
                    return Vector2.Zero;
            }
        }

        private static void Separate(ref Vector2 a, ref Vector2 b)
        {
            const float minimum = 2f * CombatRules.BodyRadius;
            // Repeated because the arena edge can push a fighter back into the other one.
            for (var i = 0; i < 8; i++)
            {
                var gap = b - a;
                var overlap = minimum - gap.Length();
                if (overlap <= 0.0001f) return;

                var push = DirectionOr(gap, Vector2.UnitY) * overlap / 2f;
                a = KeepInside(a - push);
                b = KeepInside(b + push);
            }
        }

        private static Vector2 KeepInside(Vector2 position)
        {
            const float limit = CombatRules.ArenaRadius - CombatRules.BodyRadius;
            return position.Length() > limit ? Vector2.Normalize(position) * limit : position;
        }

        private void ResolveHits()
        {
            // Decide both results first, then apply them, so neither side has an advantage.
            var by0 = FindContact(_fighters[0], _fighters[1]);
            var by1 = FindContact(_fighters[1], _fighters[0]);
            UpdateAttacker(0, by0);
            UpdateAttacker(1, by1);
            HurtDefender(0, by0);
            HurtDefender(1, by1);
        }

        private static Contact FindContact(Fighter attacker, Fighter defender)
        {
            if (!attacker.IsAttackActive) return Contact.None;

            var toDefender = defender.Position - attacker.Position;
            if (toDefender.Length() > CombatRules.AttackReach) return Contact.None;
            if (!IsWithin(attacker.Facing, toDefender, CombatRules.AttackHalfAngle)) return Contact.None;

            if (defender.Action == FighterAction.Dodge && defender.TicksInAction < CombatRules.DodgeInvulnerable)
            {
                return Contact.Evaded;
            }

            if (defender.Action == FighterAction.Block && IsWithin(defender.Facing, -toDefender, CombatRules.BlockHalfAngle))
            {
                return defender.Stamina > CombatRules.BlockHitStamina ? Contact.Blocked : Contact.GuardBroken;
            }

            return Contact.Hit;
        }

        private void UpdateAttacker(int index, Contact contact)
        {
            var f = _fighters[index];
            if (contact == Contact.Evaded) f.AttackEvaded = true;

            if (contact == Contact.Hit || contact == Contact.GuardBroken)
            {
                f.Duration = WindupAndActive + CombatRules.AttackRecoveryHit;
            }

            if (contact == Contact.Hit || contact == Contact.GuardBroken || contact == Contact.Blocked)
            {
                f.AttackConnected = true;
            }
            else if (f.IsAttackActive && f.TicksInAction == WindupAndActive - 1)
            {
                // The last chance to hit has passed. Each attack reports exactly one outcome.
                var type = f.AttackEvaded ? CombatEventType.Dodged : CombatEventType.Whiffed;
                _events.Add(new CombatEvent(Tick, type, index));
            }
        }

        private void HurtDefender(int attacker, Contact contact)
        {
            var f = _fighters[1 - attacker];
            switch (contact)
            {
                case Contact.Hit:
                    AddDamage(attacker, f, CombatEventType.Hit, CombatRules.AttackDamage);
                    f.Begin(FighterAction.HitStun, CombatRules.HitStunTicks);
                    break;
                case Contact.Blocked:
                    AddDamage(attacker, f, CombatEventType.Blocked, CombatRules.BlockChipDamage);
                    f.Stamina -= CombatRules.BlockHitStamina;
                    break;
                case Contact.GuardBroken:
                    AddDamage(attacker, f, CombatEventType.GuardBroken, CombatRules.BlockChipDamage);
                    f.Stamina = 0;
                    f.Begin(FighterAction.GuardBroken, CombatRules.GuardBrokenTicks);
                    break;
                default:
                    return;
            }

            if (f.Health == 0) f.Begin(FighterAction.Dead);
        }

        private void AddDamage(int attacker, Fighter defender, CombatEventType type, int damage)
        {
            damage = Math.Min(damage, defender.Health);
            defender.Health -= damage;
            _events.Add(new CombatEvent(Tick, type, attacker, damage));
        }

        private static void UpdateTimers(Fighter f)
        {
            if (f.Action == FighterAction.Dead) return;

            if (f.Action == FighterAction.Block)
            {
                f.Stamina = Math.Max(0, f.Stamina - CombatRules.BlockHoldStamina);
                if (f.Stamina == 0)
                {
                    f.Begin(FighterAction.Free);
                    return;
                }
            }
            else if (f.Action != FighterAction.Dodge)
            {
                f.Stamina = Math.Min(CombatRules.MaxStamina, f.Stamina + CombatRules.StaminaRegen);
            }

            f.TicksInAction++;
            // Ending here rather than next tick keeps CanAttack, CanDodge and CanBlock right for the next input.
            if (f.Duration > 0 && f.TicksInAction >= f.Duration) f.Begin(FighterAction.Free);
        }

        private MatchResult FindResult()
        {
            var health0 = _fighters[0].Health;
            var health1 = _fighters[1].Health;
            if (health0 > 0 && health1 > 0 && Tick < CombatRules.MatchTicks) return MatchResult.Running;
            if (health0 == health1) return MatchResult.Draw;
            return health0 > health1 ? MatchResult.Fighter0Wins : MatchResult.Fighter1Wins;
        }

        private static bool IsWithin(Vector2 facing, Vector2 direction, float halfAngle)
        {
            if (direction == Vector2.Zero) return true;
            // The small margin keeps exact edge angles from depending on rounding.
            return Vector2.Dot(facing, Vector2.Normalize(direction)) >= MathF.Cos(Radians(halfAngle)) - 0.00001f;
        }

        private static Vector2 DirectionOr(Vector2 vector, Vector2 fallback)
        {
            return vector.LengthSquared() > 0.000001f ? Vector2.Normalize(vector) : fallback;
        }

        private static float Radians(float degrees) => degrees * MathF.PI / 180f;
    }
}
