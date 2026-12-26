# GameFlow and historical game_v2 integration

This directory currently contains the order model, inventory, story and market interactions,
minigame views, snapshots, and session-related code as well as the intro/outro integration below.
See [code organization](../../../../docs/code-organization.md) for the current ownership map and
editor-tool inventory. The material below describes the earlier game_v2 integration; it is not a
complete description of this directory or a verification guide for the current village layout.

## Dialogue/order integration

`NpcDialogueInteraction` uses the existing `Player/Interact` Input System action,
`SceneTransitionManager.TryConsumeInteractPress()`, and `InteractionPromptUI`. It uses a configurable
horizontal interaction radius, so no trigger or Rigidbody is added to the NPC.

Assign a `MonoBehaviour` that implements `IDialogueEntryPoint` to **Dialogue Entry Point**:

```csharp
public sealed class DialogueBridge : MonoBehaviour, IDialogueEntryPoint
{
    public bool TryBeginDialogue(NpcDialogueInteraction source, System.Action onDialogueClosed)
    {
        // Open the teammate-owned dialogue/order UI for source.GetComponent<NpcCharacter>().
        dialogueSystem.OpenForNpc(source.gameObject, onDialogueClosed);
        return true;
    }
}
```

Return `false` if the dialogue cannot open. Invoke `onDialogueClosed` exactly once after the UI closes;
the adapter then restores the player's prior enabled state and releases shared interaction input.
`TemporaryDialogueEntryPoint` is also used by the current story flow; check its callers before changing
or replacing it.

## Settlement integration

Keep `SettlementExitController` on an always-active object, not on the panel it will deactivate.
The settlement owner may either assign a view root and call `OpenSettlement()`, or call
`BeginSettlement(yourSettlementRoot)`. Wire confirmation/close to `ConfirmAndExit()`.

The call is idempotent: repeated confirmations cannot start multiple transitions. Use
`CloseAndResume()` for an explicit close-only path. **Close And Resume** is the default and avoids an
unnecessary reload. **Load Configured Scene** delegates to the existing `SceneTransitionManager` and
`SceneTransitionFader`.

Valid game_v2 return pairs include:

- `WorldScene` / `WorkshopNorth`
- `WorldScene` / `WorkshopSouth`
- `WorldScene` / `HomeExterior`
- `WorldScene` / `HomeExteriorEast`
- `WorkshopScene` / `WorkshopEntrance` or `WorkshopEntranceSouth`
- `HomeScene` / `HomeEntrance` or `HomeEntranceEast`

The controller restores the previous `PlayerController.enabled`, cursor lock/visibility, settlement
view visibility, and shared interaction gate. It never enables a player that was disabled before the
settlement began.

`SettlementDevelopmentHarness` is active only in the Editor or Development builds. F9 simulates order
completion; Enter, Space, or Esc confirms. It contains no economy, inventory, scoring, or order logic.

## Historical game_v2 manual verification

The coordinates and test flow in this section belong to the old whitebox layout. Do not use them to
reposition objects or validate the current Riverside scene. For the current game and route, see the
[project README](../../../../README.md) and [Riverside scene guide](../../../河湾场景说明.md).

Use Unity `6000.3.27f1` and open the `Game/` project.

1. Open `Assets/Scenes/WorldScene.unity`. Confirm the Player begins at `(72, 1, 76)` and the two
   existing NPCs (`舅舅` and `村口大爷`) are visible at their game_v2 positions.
2. Enter Play Mode and move with WASD/arrow keys. Approach `村口大爷` near `(77.4, 1, 71.2)`.
3. Confirm **Press E to talk** appears. Press E once; confirm the temporary dialogue opens and player
   movement stops.
4. Release E, then press E, Enter, or Esc. Confirm dialogue closes and movement resumes. Walk out of
   range and back, then repeat once to verify no stale state.
5. Press F9. Confirm the development settlement panel opens, movement stops, and the cursor is
   unlocked/visible. Press Enter, Space, or Esc repeatedly; confirm there is one close, movement and
   prior cursor state return, and F9 starts a second clean cycle.
6. Walk into each World door trigger without pressing E. Confirm the existing fade plays and the
   correct `WorkshopScene` or `HomeScene` entrance is used. Walk back through both variants and confirm
   automatic transitions still work.
7. During dialogue or settlement, confirm no door transition starts. After closing, confirm automatic
   door behavior resumes.
8. To test configured settlement return, change the controller to **Load Configured Scene**, choose a
   valid pair above, start from another gameplay scene, and repeat step 5. Restore **Close And Resume**
   afterward unless production flow requires a scene change.

The Editor menu item **Tools > Game Flow > Verify Intro Outro game_v2** performs compilation-safe scene
and configuration checks. It does not replace the manual movement/input/fade Play Mode pass.
