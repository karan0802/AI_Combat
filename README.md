# Cross-reality combat game

One arena, one trained enemy, four moves. Desktop and tabletop AR now, VR later.

**Status: starter project, never opened in Unity yet.** See [What has been checked](#what-has-been-checked).

## First run

1. In Unity Hub, install **6000.3.30f1** (Unity 6.3 LTS). Add **Android Build Support** when you start AR, and **iOS Build Support** too (the final iOS build needs a Mac with Xcode).
2. In the Hub, choose **Add > Add project from disk** and pick this folder. The first import can take several minutes.
3. If Unity asks to enable the new input backends and restart, choose **Yes**. If it doesn't ask, set **Edit > Project Settings > Player > Active Input Handling** to **Input System Package (New)**.
4. Choose **Cross Reality > Create starter scene**, then press Play.
5. Commit the `.meta` files, `Packages/packages-lock.json` and `ProjectSettings` files that Unity creates. Unity uses `.meta` files to link assets, so a missing one breaks references.

You should see two capsules, with health and stamina in the corner. Move with WASD, attack with the left mouse button, hold the right one to block, and dodge with Space. R restarts. Capsules change colour with their action: yellow attack, blue block, white dodge, magenta stunned.

To run the tests, open **Window > General > Test Runner**.

The project starts on Unity's built-in renderer. To use URP, which is installed, create **Assets > Create > Rendering > URP Asset (with Universal Renderer)** and select it in **Project Settings > Graphics**. Do this before making materials.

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

## Training setup

ML-Agents' Python package needs **Python 3.10.12**:

```
conda create -n mlagents python=3.10.12
conda activate mlagents
pip install -r Training/requirements.txt
mlagents-learn --help
```

To train, choose **Cross Reality > Create training scene** in Unity, run the command below, then press Play when it asks:

```
mlagents-learn Training/fighter.yaml --run-id=fighter01 --torch-device cpu
```

When it finishes, drag `results/fighter01/Fighter.onnx` into `Assets/CrossReality/Models`. On the `Match` object in the arena scene, set **Fighter 1** to **Agent** and drop the file into **Agent Model**.

The network is small, so training runs on the CPU. These settings were tried on a Python copy of the fight, not in Unity: the enemy beat a scripted bot in 94% of fights after 1.2 million steps.

## CI

`.github/workflows/unity.yml` runs the tests and then makes a Windows build, on pull requests and pushes to `main`. Add three repository secrets first, under **Settings > Secrets and variables > Actions**:

- `UNITY_LICENSE`: the contents of `C:\ProgramData\Unity\Unity_lic.ulf`. If the file is missing, use **Unity Hub > Preferences > Licenses > Add > Get a free personal license**.
- `UNITY_EMAIL` and `UNITY_PASSWORD`: your Unity sign-in.

Never commit these. GameCI explains the details in its [activation guide](https://game.ci/docs/github/activation).

## What has been checked

| Checked | How |
|---|---|
| All C# is valid | Compiled outside Unity against Unity 2021 reference libraries. Input System, ML-Agents, the editor API and the PlayMode test attribute were replaced by hand-written stand-ins, and everything was one assembly, so the `.asmdef` boundaries are untested |
| Combat rules, bot and agent action mapping | 31 EditMode test cases pass outside Unity, including every case in the rules spec and 200 bot matches |
| Package versions | Unity 6.3 docs, and Unity's own AR sample project for 6.3 |
| CI container images exist for 6000.3.30f1 | Docker Hub |

**Not checked:** opening the project, package installation, the other EditMode tests, the PlayMode tests, the starter scene, the CI workflow, any build, any phone, and any training in Unity.

**Guesses:** the bot's odds, the camera position, and three combat details the spec leaves open:

- Fighters keep turning while dodging, but not while stunned or recovering.
- A press is remembered through the 8th tick after it.
- A dodge pressed without enough stamina does nothing, even if attack was pressed on the same tick.

**Known rough edge:** holding block at zero stamina makes the guard flicker on and off, because the spec lets block restart as soon as 1 stamina returns.
