// The trained enemy. The same component plays both sides during training and one side in the real game.
// Spec: training-spec.md. Uses AgentInputProvider.cs and CombatContract.cs.
using CrossReality.Core;
using Unity.MLAgents;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Policies;
using Unity.MLAgents.Sensors;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;

namespace CrossReality.AI
{
    public sealed class FighterAgent : Agent
    {
        public const string BehaviorName = "Fighter";
        public const int ObservationSize = 29;
        public const int DecisionPeriod = 5;     // ticks, so 10 decisions per second
        public const int ReactionDelayTicks = 10; // 0.2 s. The agent sees the opponent this late, like a person would

        private const float DamageReward = 0f; // off. Try 0.5 (per full health bar) if learning stalls early
        private const float KnockoutReward = 1f;
        private const float TimeoutReward = 0.5f;

        private IMatchView _match;
        private int _self;

        // Opponent snapshots for the last ReactionDelayTicks + 1 ticks. The next slot to write is the oldest.
        private readonly FighterSnapshot[] _seen = new FighterSnapshot[ReactionDelayTicks + 1];
        private int _nextSeen;
        private int _lastSelfHealth;
        private int _lastOtherHealth;

        public AgentInputProvider Input { get; private set; }

        /// <summary>
        /// Adds an agent to a new GameObject. The object stays inactive until everything is set,
        /// because ML-Agents reads the settings as soon as the agent is enabled.
        /// </summary>
        public static FighterAgent Create(IMatchView match, int self, Transform parent)
        {
            var go = new GameObject($"FighterAgent {self}");
            go.SetActive(false);
            go.transform.SetParent(parent, false);

            var behavior = go.AddComponent<BehaviorParameters>();
            behavior.BehaviorName = BehaviorName;
            behavior.TeamId = self;
            behavior.BrainParameters.VectorObservationSize = ObservationSize;
            behavior.BrainParameters.ActionSpec = ActionSpec.MakeDiscrete(
                AgentInputProvider.MoveActions, AgentInputProvider.CombatActions);

            var agent = go.AddComponent<FighterAgent>();
            agent._match = match;
            agent._self = self;
            agent.Input = new AgentInputProvider(match, self);
            agent.OnMatchReset();

            var requester = go.AddComponent<DecisionRequester>();
            requester.DecisionPeriod = DecisionPeriod;
            requester.TakeActionsBetweenDecisions = false;

            go.SetActive(true);
            return agent;
        }

        /// <summary>Call after every rules reset.</summary>
        public void OnMatchReset()
        {
            var other = _match.GetFighter(1 - _self);
            for (var i = 0; i < _seen.Length; i++) _seen[i] = other;
            _nextSeen = 0;
            _lastSelfHealth = _match.GetFighter(_self).Health;
            _lastOtherHealth = other.Health;
            Input.SetDecision(0, 0);
        }

        /// <summary>Call once after every rules step, in training and in the real game.</summary>
        public void AfterTick()
        {
            var self = _match.GetFighter(_self);
            var other = _match.GetFighter(1 - _self);
            _seen[_nextSeen] = other;
            _nextSeen = (_nextSeen + 1) % _seen.Length;

            var dealt = _lastOtherHealth - other.Health;
            var taken = _lastSelfHealth - self.Health;
            AddReward(DamageReward * (dealt - taken) / CombatRules.MaxHealth);
            _lastSelfHealth = self.Health;
            _lastOtherHealth = other.Health;
        }

        /// <summary>Training only. Call for both fighters when Result leaves Running, then reset the rules.</summary>
        public void OnMatchEnded()
        {
            var result = _match.Result;
            var sign = result == MatchResult.Draw ? 0f
                : (result == MatchResult.Fighter0Wins) == (_self == 0) ? 1f : -1f;
            var knockout = _match.GetFighter(0).Health <= 0 || _match.GetFighter(1).Health <= 0;

            // SetReward, not AddReward: the trainer reads win, draw or loss from the sign of this last reward,
            // so leftover damage reward must not be mixed into it.
            SetReward(sign * (knockout ? KnockoutReward : TimeoutReward));
            EndEpisode();
        }

        // Forward = toward where the agent last saw the opponent. Right = clockwise from it, seen from above.
        private void GetFrame(out Vec2 forward, out Vec2 right, out float distance)
        {
            var d = _seen[_nextSeen].Position - _match.GetFighter(_self).Position;
            distance = d.Length();
            forward = distance > 1e-4f ? d / distance : Vec2.UnitY;
            right = new Vec2(forward.Y, -forward.X);
        }

        public override void CollectObservations(VectorSensor sensor)
        {
            var self = _match.GetFighter(_self);
            var seen = _seen[_nextSeen];
            GetFrame(out var f, out var r, out var distance);

            // Self, live: 14 values
            sensor.AddObservation(self.Health / (float)CombatRules.MaxHealth);
            sensor.AddObservation(self.Stamina / (float)CombatRules.MaxStamina);
            sensor.AddOneHotObservation((int)self.Action, 6); // Dead becomes all zeros
            sensor.AddObservation(Mathf.Min(self.TicksInAction / 50f, 1f));
            sensor.AddObservation(self.TicksLeft / 50f);
            AddLocal(sensor, self.Velocity / CombatRules.ForwardSpeed, r, f);
            AddLocal(sensor, -self.Position / CombatRules.ArenaRadius, r, f); // toward the arena centre

            // Opponent, delayed: 14 values
            sensor.AddObservation(seen.Health / (float)CombatRules.MaxHealth);
            sensor.AddObservation(seen.Stamina / (float)CombatRules.MaxStamina);
            sensor.AddOneHotObservation((int)seen.Action, 6);
            sensor.AddObservation(Mathf.Min(seen.TicksInAction / 50f, 1f));
            sensor.AddObservation(distance / (2f * CombatRules.ArenaRadius));
            AddLocal(sensor, seen.Velocity / CombatRules.ForwardSpeed, r, f);
            AddLocal(sensor, seen.Facing, r, f);

            // Match: 1 value
            sensor.AddObservation(1f - _match.Tick / (float)CombatRules.MatchTicks);
        }

        private static void AddLocal(VectorSensor sensor, Vec2 v, Vec2 right, Vec2 forward)
        {
            sensor.AddObservation(Vec2.Dot(v, right));
            sensor.AddObservation(Vec2.Dot(v, forward));
        }

        public override void WriteDiscreteActionMask(IDiscreteActionMask actionMask)
        {
            var self = _match.GetFighter(_self);
            actionMask.SetActionEnabled(1, AgentInputProvider.Attack, self.CanAttack);
            actionMask.SetActionEnabled(1, AgentInputProvider.Block, self.CanBlock);
            actionMask.SetActionEnabled(1, AgentInputProvider.Dodge, self.CanDodge);
        }

        public override void OnActionReceived(ActionBuffers actions)
        {
            Input.SetDecision(actions.DiscreteActions[0], actions.DiscreteActions[1]);
        }

        /// <summary>Used when there is no trainer and no model: walk forward and attack.</summary>
        public override void Heuristic(in ActionBuffers actionsOut)
        {
            var discrete = actionsOut.DiscreteActions;
            GetFrame(out _, out _, out var distance);
            var inRange = distance < 2.3f;
            discrete[0] = inRange ? 0 : 1;
            discrete[1] = inRange && _match.GetFighter(_self).CanAttack ? AgentInputProvider.Attack : 0;
        }
    }
}
