# Cross-reality combat game

One arena, one trained enemy, four moves. Desktop and tabletop AR now, VR later.

**Status: starter project, never opened in Unity yet.** See [What has been checked](#what-has-been-checked).

## Layout

An assembly definition (`.asmdef`) is Unity's version of a library target: it sets what may depend on what, and speeds up compiling.

| Folder in `Assets/CrossReality` | Contents | Depends on |
|---|---|---|
| `Core` | The combat rules (`CombatMatch`), shared input interface and tuning numbers. No Unity code | Nothing |
| `Input` | Desktop, touch and VR input | Core, Input System |
| `AI` | ML-Agents fighter | Core, ML-Agents |
| `Testing` | Scripted bot | Core |
| `App` | `MatchDriver`, which runs a match in a scene | All of the above |
| `Editor` | Scene creation and the CI build | App |
| `Tests` | EditMode and PlayMode tests | All of the above |

Player, agent and bot all implement `IInteractionProvider.ReadInput(tick)`, so the match cannot tell them apart. Pick who controls each fighter on the `Match` object in the Inspector.

| Class | State |
|---|---|
| `DesktopInputProvider` | Written |
| `BotInputProvider` | Written, simple |
| `ARInputProvider` | Logic written. The on-screen joystick and buttons are not built |
| `AgentInputProvider`, `FighterAgent`, `TrainingRunner` | Written, including rewards. Never trained in Unity, so the enemy has no model yet and uses a simple fallback |
| `VRInputProvider` | Placeholder that throws, for Phase 2 |

There is no AR Foundation code yet. Plane detection and placement get their own `AR` assembly when that work starts.
