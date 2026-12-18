---
description: Project structure, search scope, and Unity coding rules for the CapStone project to save tokens and avoid editing wrong files.
---

# CapStone — Unity Project Rules

## 1. Engine & Tech Stack
- **Unity Version:** `6000.5.4f1` (Unity 6)
- **Render Pipeline:** URP (`com.unity.render-pipelines.universal` 17.5.0) + Shader Graph
- **Key Packages:** Input System (`1.19.0`), Cinemachine (`3.1.8`), AI Navigation (`2.0.13`), uGUI (`2.5.0`), ProBuilder (`6.1.2`), Timeline (`1.8.13`)

## 2. Token-Saving & Search Scope Rules (STRICT)
- **NEVER search, grep, or read** inside generated or third-party folders unless the user explicitly asks:
  - `Library/`, `Temp/`, `Logs/`, `UserSettings/`, `ProfilerCaptures/`, `.vs/`
  - Root `*.csproj` and `CapStone.slnx` files
  - `Assets/TextMesh Pro/`, `Assets/StarterAssets/`, `Assets/HierarchyDecorator/`, `Assets/MobileDependencyResolver/`, `Assets/TutorialInfo/`, `Assets/URPDefaultResources/`, `Assets/ProBuilder Data/`, `Assets/_Recovery/`
  - `Assets/Phu-Asset/ASSETSTORE/`, `Assets/Nghia Asset/living birds/`
  - Binary/large serialized assets (`*.unity`, `*.prefab`, `*.mat`, `*.asset`, `*.fbx`, `*.png`, `*.meta`) unless specifically debugging serialized Inspector references.
- **Search only inside the 4 team script folders** by default (see Section 3).
- **Large files — read targeted line ranges only:**
  - `Assets/Phu-Asset/Scripts/Inspection/NPCInspectionManager.cs` (~105 KB)
  - `Assets/Phu-Asset/Scripts/Inspection/NPCDialogueLibrary.cs` (~36 KB)
  - `Assets/Phu-Asset/Scripts/Interactable/BedInteractable.cs` (~31 KB)
  - Grep for the method/field name first, then read only the relevant line range instead of loading the entire file.

## 3. Team Codebase Map
Team C# scripts (~124 files) are split across 4 member folders:

- **`Assets/Phu-Asset/Scripts/`** (84 scripts — primary game systems)
  - `Inspection/` — Core refugee/NPC inspection loop (`NPCInspectionManager`, `NightNPCQueueGenerator`, `NPCRosterDatabase`, `NPCDialogueLibrary`, `DocumentInspectionUI`, `ControlPanelBiometricsDisplay`, `InspectionDeskInteractable`, `RefugeeTruckArrivalCutscene`)
  - `P-NPC/` — Base NPC behavior (`NPCBaseBehavior`, `NPCFootstepAudio`) and anomaly/mutant variants (`Npc-Crawler`, `Npc-DetachedLimbs`, `Npc-DogBark`, `Npc-Exploder`, `Npc-Floating`, `Npc-Glitch`, `Npc-HeadSpin`, `Npc-Jumper`, `Npc-Normal`, `Npc-Screamer`, `Npc-SpinningLeg`)
  - `Interactable/` — World interactables (doors, drawers, bed, generator, gate button, commander phone, shift report clipboard, hideout, equipment pickup, etc.)
  - `Player/` — `PlayerController`, `PlayerInteract`, `Interactable`, `PlayerPersist`, `PlayerSpawnManager`, `PlayerBodyRotator`
  - `HUD/` — `PlayerHUDManager`, `PauseMenuController`, `TaskManager`, `HorrorImageJumpscareUI`
  - `UI/` — `LevelManager`, `SaveSlotManager`, `SettingManager`, `KeybindManager`, `LocalizationManager`, `GameOutcomeManager`, `SceneFader`, `ButtonManager`
  - `AudioManager/`, `Camera/`, `Environment/`, `FlashLight/`, `JumpScare/`, `Editor/`
- **`Assets/Loc asset/scripts/`** (24 scripts)
  - Alternative/scene-specific player & interaction scripts (`PlayerMovement`, `PlayerInteraction`, `MouseLook`, `IInteractable`, `IDamageable`, `PlayerGun`, `NPCHealth`, `DialogueUI`, `TaskManager`, `MainMenuManager`, doors/interactables, `CharacterDesigner/`)
- **`Assets/Nghia Asset/`** (15 scripts)
  - `Ghost/Scripts/` — Ghost horror triggers & behaviors (`GhostRush`, `GhostWalk`, `GhostFlicker`, `GhostLookAt`, `BackGhostAppear`, `GhostDisappear`)
  - `DeadBody LITE/Scripts/` — `BathTub`, `DeadBodyHanging`
  - `Map/Prebab/Camera/` — `CCTVInteract`
- **`Assets/Quan Asset/Scipts/`** (1 script; note folder spelling `Scipts`)
  - `ShapeshifterNPC.cs`

## 4. Known Naming Collisions & Unity Gotchas
- **Duplicate/similar script names exist across folders** — always confirm which folder/scene the user is working in before editing:
  - `TaskManager.cs` exists in **both** `Assets/Phu-Asset/Scripts/HUD/` and `Assets/Loc asset/scripts/`.
  - Player/interaction pairs: `Phu-Asset/Scripts/Player/` (`PlayerController`, `PlayerInteract`, `Interactable`) vs `Loc asset/scripts/` (`PlayerMovement`, `PlayerInteraction`, `IInteractable`).
  - `Assets/Phu-Asset/Scripts/JumpScare/CharacterController.cs` shares a name with `UnityEngine.CharacterController` — disambiguate explicitly if referenced.
- **Inspector & Serialization Safety:**
  - Never rename or remove `[SerializeField]` fields or `public` fields on `MonoBehaviour`/`ScriptableObject` without warning the user (breaks Scene/Prefab Inspector bindings) or using `[FormerlySerializedAs("...")]`.
  - Never manually edit `.meta` files or move/rename assets via shell commands without preserving their `.meta` files.
  - Remember that `UnityEvent` callbacks, Prefab references, and Animator parameters may be wired in the Inspector and won't show up in C# grep searches.

## 5. Response & Editing Guidelines
- Keep edits minimal and scoped to the requested folder/feature; do not refactor unrelated scripts.
- When fixing a bug, verify references in the same module first before proposing cross-folder changes.
- Do not run `dotnet build` blindly on Unity `.csproj` files unless requested; Unity compiles via the Editor.
