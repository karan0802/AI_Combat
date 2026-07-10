// Put this on one empty GameObject in the training scene. It runs many fights at once with no visuals.
// Spec: training-spec.md.
using CrossReality.Core;
using Unity.MLAgents;
using UnityEngine;

namespace CrossReality.AI
{
    // Runs after ML-Agents' own FixedUpdate, so a decision is used on the same tick it is made.
    [DefaultExecutionOrder(100)]
    public sealed class TrainingRunner : MonoBehaviour
    {
        [SerializeField] private int _fights = 32;

        private CombatMatch[] _matches;
        private FighterAgent[] _agents; // fight i uses 2i and 2i + 1
        private StatsRecorder _stats;

        private void Awake()
        {
            Time.fixedDeltaTime = 1f / CombatRules.TicksPerSecond;
            _stats = Academy.Instance.StatsRecorder;
            _matches = new CombatMatch[_fights];
            _agents = new FighterAgent[_fights * 2];
            for (var i = 0; i < _fights; i++)
            {
                _matches[i] = new CombatMatch();
                _matches[i].Reset();
                _agents[2 * i] = FighterAgent.Create(_matches[i], 0, transform);
                _agents[2 * i + 1] = FighterAgent.Create(_matches[i], 1, transform);
            }
        }

        private void FixedUpdate()
        {
            for (var i = 0; i < _fights; i++)
            {
                var match = _matches[i];
                var a = _agents[2 * i];
                var b = _agents[2 * i + 1];

                match.Step(a.Input, b.Input);
                a.AfterTick();
                b.AfterTick();
                RecordEvents(match);
                if (match.Result == MatchResult.Running) continue;

                var knockout = match.GetFighter(0).Health <= 0 || match.GetFighter(1).Health <= 0;
                _stats.Add("Fight/Knockout Rate", knockout ? 1f : 0f);
                _stats.Add("Fight/Seconds", match.Tick / (float)CombatRules.TicksPerSecond);

                // End both episodes before resetting, so each agent's last observation is the finished fight.
                a.OnMatchEnded();
                b.OnMatchEnded();
                match.Reset();
                a.OnMatchReset();
                b.OnMatchReset();
            }
        }

        // Averages are shares of attacks that hit, were blocked or missed. Interrupted attacks do not count.
        private void RecordEvents(CombatMatch match)
        {
            foreach (var e in match.Events)
            {
                var hit = e.Type == CombatEventType.Hit;
                var blocked = e.Type == CombatEventType.Blocked || e.Type == CombatEventType.GuardBroken;
                var missed = e.Type == CombatEventType.Dodged || e.Type == CombatEventType.Whiffed;
                if (!hit && !blocked && !missed) continue;
                _stats.Add("Fight/Attacks Hit", hit ? 1f : 0f);
                _stats.Add("Fight/Attacks Blocked", blocked ? 1f : 0f);
                _stats.Add("Fight/Attacks Missed", missed ? 1f : 0f);
            }
        }
    }
}
