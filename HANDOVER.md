# Oceanus handover (bird ending -> whale -> Oceanus dive)

Nothing in this round is committed. `git status` shows the whole story-ending work as modified or new files.
Read `PROJECT_CONTEXT.md` too (it has a section per round). This file is the short version for whoever picks it up.

## What exists now
- **Bird stage ending** (`Assets/Bird/BirdStage.cs`, `BirdStageFarewell.cs`): when the story bird dies after full coverage: progress fades away,
  sea clears, `WhaleRises()` (the spirit leaves the bird, the whale comes up), `Farewell()` (carry, two clock-wipe days, the dive), then
  `SceneHold.Load("Whale")`.
- **Whale scene** (`Assets/Story/WhaleStage.cs`): the spirit rides the whale's back through the shake and first lines; right before Tubby
  introduces himself it floats to a fixed screen spot (80% across, 26.3% down). Whale pose shared with the bird ending through
  `WhaleHandoff.PoseOffX/PoseOffY` (-1.0 / -1.3).
- **Whale -> Oceanus** (`WhaleStage.Ending`, `OceanusDescent`): the spirit flows to the turtle's start point, the water turns to the dive's blue,
  `SceneHold.Load("Oceanus")`; the dive's orb has the same glow (1.5) and face as the whale scene's spirit.
- **`Assets/SceneHold.cs`**: photographs the last frame, keeps it over the scene load, melts it away (0.3 s wait, 1 s fade). No black cuts any more.
- **Dialogue** (`Assets/Story/DialogueUI.cs`): box and name plate at 4 px per art pixel, body font 26, long lines are chunked into boxes that fit
  (`Chunks`), choices are sorted shortest at the top, longest at the bottom (the picked index is mapped back).
- **Health heart skulls** (`Assets/TideGauge.cs`): fish, bird and turtle each have their own skull.
- **Dev tool**: Oceanus > Test Shortcuts > "Bird Stage: Die Straight Away (whale cutscene)" (EditorPref `Oceanus.Dev.BirdDies`, handled in
  `BirdStage.DevDie`: waits 2.5 s, sets coverage full, kills the bird).

## Fixed this round (and why, so it is not undone)
- **Dark sky in the farewell**: the sky is a lit sprite and went black once the spirit's point light existed; it is now drawn unlit
  (`WhaleRises`, `LitSprites.Unlit` on the "Sky" renderers and `sky.material`).
- **Whale under the blue dusk**: whale is `Default` order 25, the dusk tint (`fwTint`) is `Default` 30; the spirit stays on `overlay`.
- **Spirit "blob"** (the ball vanished into its glow once the carry started): the halo sprite drew over the ball even though its sorting order
  was lower. Play-tests with the halo off, and with the ball at order 5000, both showed the ball. `Spirit.Build` now lifts the ball, rim and
  sparks by 4900 orders over the halo. Verification run was started right after this edit (see "To check").
- **Ball look**: orange-yellow ball (core 1,.86,.42 to edge 1,.62,.16), halo alpha 0.5 x glow, sparks more frequent and more orange.

## To check next (I could not confirm these)
1. The blob fix was verified in a play-test of the bird ending (defined orange ball with sparks after the carry begins). Not re-checked in the
   whale scene or the dive after the change: glance at the spirit there.
2. The seamless changes were only compile-checked. Look at: bird to whale (whale and spirit should not jump when the held picture melts),
   whale to Oceanus (the orb should keep its glow and face).
3. The dive: Oceanus starts from black with its own reveal; if a step shows when the held picture ends, that is the place to smooth.
4. The Oceanus orb now sorts 4900 higher on `Default` (order 90 + 4900); if it ever covers UI sprites it should not, so check quickly.

## Standing decisions (do not re-ask)
UI keeps navy/ink boxes. Danger red is the health-bar red. Bird to whale is one story beat. Whale low and big, spirit a small soft circle over
the whale's back until Tubby speaks. Quest marker hidden during whale and Oceanus talks. Choices a short stack on the right. Tests must be
silent and use an isolated save. No Claude attribution lines in commits or PRs. Do not commit unless asked.

## Probe tooling (for play-tests, not part of the game)
Scratch folder (session specific): `.../777786f4-.../scratchpad`. `probe.sh` clones the project into `clone/`, patches `companyName` to
`ScratchProbe` (so the real save is untouched), runs `tools/ProbeBehaviour.cs.txt` in batch mode and saves PNGs to `probe/`.
`compile.sh` builds the game assemblies offline. After probing: `rm -rf clone` and delete `~/Library/Preferences/unity.ScratchProbe.Oceanus.plist`.
The disk is tight (a clone of Library is large); clean up after every run.

## Known rough edges
- Background specks and light rays still differ a little between the bird ending, the whale scene and the dive; the held picture hides it.
- Chunking of long speech uses the text generator's height; very long unbroken words could still overflow (not seen).
