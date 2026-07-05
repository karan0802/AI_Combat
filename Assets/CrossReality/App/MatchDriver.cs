using System;
using System.Collections.Generic;
using CrossReality.AI;
using CrossReality.Core;
using CrossReality.Input;
using CrossReality.Testing;
using Unity.InferenceEngine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CrossReality.App
{
    public enum DriverKind { Desktop, Bot, Agent }

    /// <summary>
    /// Runs one match: polls input every frame, steps the rules every physics tick, and shows two
    /// placeholder capsules with a basic health display. Press R to restart. This object's transform is the arena, so AR can place and shrink it.
    /// </summary>
    // Runs after ML-Agents' own FixedUpdate, so a decision is used on the same tick it is made.
    [DefaultExecutionOrder(100)]
    public sealed class MatchDriver : MonoBehaviour
    {
        [SerializeField] private DriverKind fighter0 = DriverKind.Desktop;
        [SerializeField] private DriverKind fighter1 = DriverKind.Bot;
        [SerializeField] private int botSeed = 1;
        [Tooltip("The trained .onnx file. Without it, an Agent fighter only walks forward and attacks.")]
        [SerializeField] private ModelAsset agentModel;

        private readonly IInteractionProvider[] _providers = new IInteractionProvider[2];
        private readonly Transform[] _bodies = new Transform[2];
        private readonly Material[] _materials = new Material[2];
        private readonly List<FighterAgent> _agents = new List<FighterAgent>();
        private DesktopInputProvider _desktop;
        private CombatMatch _match;

        public IMatchView Match => _match;

        /// <summary>Creates a match from code. Used by the PlayMode tests.</summary>
        public static MatchDriver Create(DriverKind fighter0, DriverKind fighter1, int botSeed = 1)
        {
            var go = new GameObject("Match");
            go.SetActive(false);
            var driver = go.AddComponent<MatchDriver>();
            driver.fighter0 = fighter0;
            driver.fighter1 = fighter1;
            driver.botSeed = botSeed;
            go.SetActive(true);
            return driver;
        }

        private void Awake()
        {
            Time.fixedDeltaTime = 1f / CombatRules.TicksPerSecond;
            _match = new CombatMatch();
            _providers[0] = CreateProvider(fighter0, 0);
            _providers[1] = CreateProvider(fighter1, 1);
            _bodies[0] = CreateBody("Fighter 0", 0);
            _bodies[1] = CreateBody("Fighter 1", 1);
            UpdateBodies();
        }

        private void Update()
        {
            _desktop?.Poll();
            if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame) Restart();
        }

        private void Restart()
        {
            _match.Reset();
            foreach (var agent in _agents) agent.OnMatchReset();
        }

        private void OnDestroy()
        {
            // Unity does not free materials created from code by itself.
            foreach (var material in _materials) Destroy(material);
        }

        private void OnGUI()
        {
            for (var i = 0; i < 2; i++)
            {
                var fighter = _match.GetFighter(i);
                GUI.Label(new Rect(20f, 20f + 25f * i, 500f, 25f),
                    $"Fighter {i}   Health {fighter.Health}   Stamina {fighter.Stamina}   {fighter.Action}");
            }

            if (_match.Result != MatchResult.Running)
            {
                GUI.Label(new Rect(20f, 75f, 500f, 25f), $"{_match.Result}. Press R to restart.");
            }
        }

        private void FixedUpdate()
        {
            if (_match.Result != MatchResult.Running) return;
            _match.Step(_providers[0], _providers[1]);
            foreach (var agent in _agents) agent.AfterTick();
            UpdateBodies();
        }

        private IInteractionProvider CreateProvider(DriverKind kind, int index)
        {
            switch (kind)
            {
                case DriverKind.Desktop:
                    if (_desktop != null) throw new InvalidOperationException("Only one fighter can use the desktop controls.");
                    var mainCamera = Camera.main;
                    if (mainCamera == null) throw new InvalidOperationException("Desktop controls need a camera tagged MainCamera.");
                    _desktop = new DesktopInputProvider(mainCamera.transform, transform);
                    return _desktop;
                case DriverKind.Bot:
                    return new BotInputProvider(_match, index, botSeed + index);
                case DriverKind.Agent:
                    var agent = FighterAgent.Create(_match, index, transform);
                    if (agentModel != null) agent.SetModel(FighterAgent.BehaviorName, agentModel);
                    _agents.Add(agent);
                    return agent.Input;
                default:
                    throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
            }
        }

        private Transform CreateBody(string bodyName, int index)
        {
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = bodyName;
            // Hits are calculated by the rules, so the physics collider is not wanted.
            Destroy(body.GetComponent<Collider>());
            _materials[index] = body.GetComponent<Renderer>().material;
            body.transform.SetParent(transform, false);
            body.transform.localScale = new Vector3(2f * CombatRules.BodyRadius, 0.9f, 2f * CombatRules.BodyRadius);
            return body.transform;
        }

        private void UpdateBodies()
        {
            for (var i = 0; i < _bodies.Length; i++)
            {
                var fighter = _match.GetFighter(i);
                _bodies[i].localPosition = new Vector3(fighter.Position.X, 0.9f, fighter.Position.Y);
                _bodies[i].localRotation = Quaternion.LookRotation(new Vector3(fighter.Facing.X, 0f, fighter.Facing.Y));
                _materials[i].color = ActionColor(fighter.Action, i);
            }
        }

        /// <summary>Stands in for animation until there are character models.</summary>
        private static Color ActionColor(FighterAction action, int index)
        {
            switch (action)
            {
                case FighterAction.Attack: return Color.yellow;
                case FighterAction.Dodge: return Color.white;
                case FighterAction.Block: return Color.blue;
                case FighterAction.HitStun: return Color.magenta;
                case FighterAction.GuardBroken: return Color.magenta;
                case FighterAction.Dead: return Color.black;
                default: return index == 0 ? Color.cyan : Color.red;
            }
        }
    }
}
