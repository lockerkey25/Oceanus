# Oceanus: project context for a new assistant

Read this first. It covers what the game is, how the code is organised, the decisions already made, how the user likes to work, what is untested, and what is left to do. It was written by the previous assistant (Kiro) at hand-off. Where it says "untested", nobody has run it in Unity.

---

## 1. The project in one paragraph

**Oceanus** is a 2D pixel-art ocean game made in **Unity 6 (6000.6.2f1), URP 2D**, for a class project by two people (the user is a Unity beginner; a classmate also edits files). The player is a butterflyfish. The game is about ocean harm: plastic, hunger, predators, overfishing and coral decline. Stages: **1 Shark Chase**, **2 Coral Reef**, **3 Overfishing** (pelican, not built), **4 Oceanus boss** (a goddess; the canister the player seeks is in her heart, not built). The game is a class project and an alpha demo has been shown; a first playtest has been run.

- Workspace root (UVCS / Plastic SCM): `/Users/yyz/wkspaces/Oceanus-oceanus` (has `.plastic`)
- Unity project and git repo: `/Users/yyz/wkspaces/Oceanus-oceanus/Oceanus`
- GitHub: `https://github.com/lockerkey25/Oceanus` (private), branch `main`. The classmate also commits (including to files the assistant wrote), so **always re-read a file before editing it** and `git fetch` / `git status` before large work.
- Platform: macOS, zsh. Builds go to Mac and Windows.
- Packages in use: Input System (`UnityEngine.InputSystem`), URP 2D, Cinemachine (Reef camera), Video module (intro cutscene).

---

## 2. How the user likes to work (important)

- Terse replies. Plain language. The user is a beginner: say what changed and where, not theory.
- **UI text must be minimal.** "Don't add useless text or descriptions on menus." Instructions on screen should be a few words ("Press SPACE to dash"). Exception: catalogue entries may be long.
- Style: **pixel art, blue UI theme**, strong **game juice** (shakes, flashes, pops, sounds).
- **Propose options and ask before big design decisions.** Small fixes: just do them.
- Do not add tests unless asked.
- Make things **easy to swap** (public fields, Resources files, clearly named constants).
- No scene wrecking: the user's Inspector tweaks and the classmate's files must survive. Prefer code that **builds its own objects at runtime** over editing scene YAML.
- Never invent playtest data, quotes or numbers for the class write-ups.
- Placeholder content is fine for now, but be **specific** (real species names, real facts), not "lorem ipsum".

---

## 3. Critical environment facts and pitfalls

1. **The assistant cannot run Unity.** All code is checked only by a compile harness (section 11). Everything is "untested in Unity" unless the user said otherwise. Say so honestly.
2. **Domain reload is OFF** (Enter Play Mode Options). Static fields survive between Play sessions. Every static cache/flag must be reset in a method marked `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]`. Event subscriptions must be `-=` then `+=`.
3. **Serialized scene values override script defaults.** Changing a `public` field's default in code does nothing for a component already saved in a scene. Brand-new fields use the new default until the scene is re-saved by Unity. If a value must change in an existing scene, edit the `.unity` YAML too (Unity then asks to reload). `Reef.unity` and `SharkChase.unity` are large; `SharkChase.unity` shows a ~4000 line diff whenever Unity re-saves it. Do not hand-merge it.
4. **Runtime-built UI and objects.** Most newer features are not in any scene. They create themselves via `SceneManager.sceneLoaded` hooks (pattern in section 5). That is deliberate.
5. **`Time.timeScale` is touched by many systems** (tutorial cards, catalog, coral cards, hunger card, pause menu, game over, slow-motion in the chase). Always guard with `Time.timeScale > 0f` before opening anything, set `Time.timeScale = 0f` again each frame while your overlay is open (another system may be easing it), restore the *saved* value on close, and use `Time.unscaledTime` / `unscaledDeltaTime` for UI. `CatalogUI.CardOpened()` / `CardClosed()` must wrap any card so the catalog toast steps aside.
6. **Esc and F are shared keys.** F = "read more" (catalog toast, coral guide). Esc = pause, catalog back, hunger-card continue. `PauseMenu` ignores Esc for 2 frames after another overlay closes.
7. **Unity API gotchas in this version:** `Object.GetInstanceID()` is a compile error (use object references in sets); `FindObjectsByType<T>()` takes no sort-mode argument (the sort-mode overload is deprecated); `FindAnyObjectByType` / `FindFirstObjectByType` are the non-obsolete finders.
8. **Fonts and shaders for runtime code must live in `Resources/`** (or be referenced) so builds include them. Jersey 10 (title font) is copied to `Assets/Resources/Fonts/Jersey10-Regular.ttf`; Press Start 2P is `Resources/Fonts/PressStart2P.ttf`. The flat-colour sprite shader is `Assets/Resources/Shaders/OceanusFlatSprite.shader`.
9. **URP 2D sprite colour:** a SpriteRenderer's tint reaches shaders through `unity_SpriteColor`, not vertex colour. Custom sprite shaders must copy Unity's `Sprite-Unlit-Default` structure (see `OceanusFlatSprite.shader`).
10. **Tags in use:** `Food`, `Trash`, `prey`, `pred`, `shelter`, `terrain` (+ `Player`-like logic via components). **Sorting layers used:** `terrain`, `shelter`, `overlay`, `Default`. Obstacles/solid things use the `terrain` tag and `TerrainBlocker.Move` (circle casts) for movement; fish use that, not Rigidbody physics.
11. **Meta files:** new assets get `.meta` generated by Unity. The classmate once committed scripts without metas. Always remind the user to check metas in (UVCS and git).
12. **Stray files** in `Assets/Scenes/`: `SharkChase.unity.private.0` and `SharkChase.unity.meta.private.0` look like version-control conflict leftovers. Ask before deleting.
13. A shell tool used by the previous assistant rejected some very long heredocs; irrelevant for you, but if a multi-line edit fails to apply, check for blank lines (the source files have blank lines between members that grep output hides).

---

## 4. Scene flow and progression

`SceneFlow.cs` holds scene names and loading: `MainMenu` → `Intro` → `SharkChase` (`SceneFlow.Chase`) → `Reef` (`SceneFlow.Game`). Build order in Build Settings is exactly that.

- **Main menu:** START GAME, ENDLESS, CATALOG, OPTIONS (buttons matched by label text in `MainMenu.cs`).
- **Intro:** `IntroCutscene` plays `Assets/StreamingAssets/Video/first_section.mp4` (must be **H.264 + AAC**; HEVC often fails on Windows), cinematic bars, a SKIP button (the only way to skip), then types "The main character turns into a fish." If the video is missing it types fallback `lines`. Marks the intro seen, then loads the chase. The video is 1280x720, ~26.7 s, with sound. Web builds are handled (URL, not `File.Exists`).
- **Chase to Reef:** the chase ending swims the fish right, fades the title theme in, covers the screen with `BubbleWipe`, sets `SceneFlow.TitleCardPending = true`, loads `Reef`. `TitleCardSequence` then plays the OCEANUS title card (sky, camera rolls down into the water, fish dropped at `dropX`), then control returns.
- **Reef ending:** `NetFinale` (story only): after the fish has swum `distanceToNet` (140 units) a net drops, the fish is hauled away, "TO BE CONTINUED", `Progress.Complete("Reef")`, back to main menu. This is a placeholder for stage 3.
- **Endless modes:** `SceneFlow.StartEndless(region)`. Shark Chase endless works. Reef endless unlocks when the Reef is completed (the net finale marks it). Unlock rule: finish the story stage. `Progress.cs` stores completions and bests in PlayerPrefs.
- **Dev menu (editor only, `Oceanus > Dev`):** skip intro, skip shark chase, skip chase tutorial, play from main menu, test open scene only (Cmd+Opt+P), reset first play, unlock all regions + catalog, reset progress, **Play Title Card When Reef Starts**. These use `EditorPrefs`, never affect builds.

---

## 5. The "auto-build" pattern (used by most systems)

```csharp
[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
static void Hook() { SceneManager.sceneLoaded -= OnSceneLoaded; SceneManager.sceneLoaded += OnSceneLoaded; }
static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
{
    if (scene.name != SceneFlow.Game && scene.name != SceneFlow.Chase) return;
    new GameObject("Thing").AddComponent<Thing>();
}
```

Each one finds what it needs in `Awake` (`FindAnyObjectByType<PlayerMovement>()` etc.), builds a canvas with `UIKit.NewCanvas(name, sortingOrder, parent)`, and destroys itself if its dependencies are missing. Scenes affected:

| Component | Scenes |
|---|---|
| `TitleCardSequence` | Reef (only after the chase, or the dev toggle once per session) |
| `ReefCoralGuide`, `CoralHazard` (off), `FishCollisions`, `ReefDeathAudio`, `NetFinale` (story) | Reef |
| `CanisterGoal` (quest marker), `HungerIndicator`, `ItemOutlines`, `PauseMenu` | Reef and SharkChase |
| `AmbientSounds` | every scene (persistent) |
| `BubbleWipe`, `HurtFlash` | created on demand, persist across scene loads |

---

## 6. Code map (all under `Assets/` unless noted)

### Player
- `controls.cs`: **`PlayerMovement`** (Reef fish). `playermovement_chase.cs`: **`PlayerMovement_chase`** (chase fish; the classmate also edits it). Both: WASD swim with inertia, `inputEnabled`, `constrainPosition` delegate, `carrierVelocity`, tilt, dash, death float, trigger pickups (Food heals, Trash/microplastic damages). Both implement **`IDashCooldown`** (`DashCooldownFraction`, `DashCount`, `IsDead`).
- **Dash:** Space. Double dash (`doubleDash`, `doubleDashWindow` 0.6 s: second press right after the first; the cooldown after a pair is two cooldowns from the first dash, so dashes per second are unchanged). Input buffer `dashBufferTime` 0.25 s. Scene cooldown 1.5 s, dash speed 4; Reef dash 0.15 s, chase 0.3 s.
- `FishDashSprite` shows `Resources/Fish/fish_dash.png` for 0.5 s on each dash (auto-added by `DashCooldownBar`). `DashCooldownBar` is the energy bar under the fish.
- Fish art: `Assets/fish1.png`, `fish2.png` (2-frame loop in `fish_move.anim`), 60 PPU, point filter. Colliders on the player are polygon hulls of the sprite (trigger).
- `TerrainBlocker.cs`: shared movement blocking against `terrain` colliders. `RadiusOf` uses the smallest collider extent.
- **Collisions between fish:** `FishCollisions` (Reef): prey-prey, pred-pred and player-prey bounce with mass-weighted elastic response, kept out of walls. Predator vs prey/player is the bite/meal, not a collision. Uses `Bump(Vector2)` / `PushBy(Vector2)` added to `Prey`, `Pred`, `PlayerMovement`.

### Health, hunger, feedback
- `FishHealth`: max 100; **hunger** drains `decayAmount` 5 every `decayInterval` 5 s, only while the player has control, with `firstBiteGrace` 10 s before the first bite; **food** also resets the hunger clock (`foodRefillsHunger`). Events: `OnDamaged`, `OnHealed`, `OnDied`, `OnHpChangedBy(amount, cause)`. `Damage(amount, cause)` / `Heal(amount, cause)` take a cause string ("Food", "Trash", "Microplastic", "Hunger", "Shark bite", "Predator bite").
- `HpPopups`: floating "-15 Trash" numbers (auto-added by `FishHealth`). `HPBar`: sliced sprite bar, top left. `DamageFlash`: fish flashes red. `HurtFlash.Play()`: full-screen red flash.
- `HungerIndicator`: thin pixel-block bar under the HP bar (follows it), fish-skeleton icon, outline, "HUNGRY!" warning near an empty bar; shows a one-time pausing **tutorial card** the first time it drains (per play session).

### Shark Chase (`Assets/Chase/`)
- `ChaseDirector`: the stage script. Order: Reveal (shark charges in) → SwimLesson (WASD card) → OpenWater (food and trash lessons) → DashLesson → endless phase with scheduled lunges → after `shelterTime` (20 s) a shelter coral appears → cutscene (fish hides, shark gives up, "ESCAPED!") → swim-out + bubble wipe → Reef. Easy-start knobs: `calmStartSeconds` 5, `easeInSeconds` 100, `earlyLungeSpacing`, `earlyTelegraphBonus`, `earlySpeedScale`, `lungeFrequency` 2.4, `rampSpeedUp` 1.6, `chainLungeChance` (0.15 to 0.45). `biteDamageFraction` is currently **1** (shark bite = death). `PauseAllowed` becomes true after the dash lesson. Chase music: `AudioManager.PlayChaseMusic()` at "SWIM!", faded out when the fish hides or dies.
- `ChaseShark`: lunge phases Telegraph, Surge, Hold, Retreat. **Only an open mouth kills** (body/closed mouth are safe). If a bite doesn't kill, `Recoil()` (backs off, `recoilSeconds` 2.2 s lock). Pixel-art lunge marker (dashes + X, `markerPixel` 0.03).
- `ChaseCamera`, `ChaseLevel` (scrolling floor, trash/food patterns, decor; harmless decor is off, sand mounds are off via `sandMounds`), `ChaseSandMound` (generated sand bumps, disabled), `ChaseTutorialUI` (cards, letterbox, fades, red edge flash and danger vignette; **keep the smooth fade, the user rejected a pixelated version**), `ContinueIndicator` (ENTER mark and `Pressed()`), `FlashHighlight` (blinks tagged objects in lessons; ignores objects named "Outline"), `CoralGlow` (halo + sparkles on the shelter coral), `SpeedBubbles`, `TrashSinker`, `ParallaxLoop`, `ParallaxScatter`.
- Tutorial card texts are short on purpose: "Press SPACE to dash." etc. Their values are serialized in `SharkChase.unity` (edit both script default and scene).

### Coral Reef
- Map: `Assets/ReefMaze/` generated art (rock, decor with painted corals, back) + `ReefMaze_Colliders.json`, built by `Editor/ReefMazeSetup.cs`. Camera bounds object `CameraBounds` (about x -23..23, y -21..11). Player start near (-20.9, 1.5); title card drops the fish at `dropX` -14.5. Sky tiles up to y about 11; water level 3.095.
- `EcosystemKeeper`: spawns hiding corals (15), predators, prey; predators keep `minPredatorDistanceFromPlayer` 7. `Pred` / `Prey`: wander freely (`limitWander` off), prey flees to shelters; **predator bite = `biteDamageFraction` 0.6 of max HP**, then it leaves the player alone for `biteCooldown` 3.5 s; predators never enter hiding corals (`ShelterZones`), `ItemSpawner` never places trash inside them.
- `ShelterDecay` (classmate's, extended): hiding coral fades to grey, then shatters. Added: gradual colour drift, pop + crumbs at the turn, shrink + edge crumbling + flicker, small remaining-life bar when the fish is near.
- `ReefTutorial`: pausing cards for predators and microplastics ("Will chase you. Hide in coral reefs." / "Decreases HP."). Uses `FlashHighlight`.
- `PredatorWarning`: vignette and range rings around predators; alert sound `predator_alert.wav` (Bubbly_06).
- **Coral guide:** `ReefCoralGuide` reads `Resources/ReefCorals.json` (14 painted corals found by scanning the decor art by colour) plus every `shelter` sprite (sea fans). F-bubble, glow on the target, a pausing card with name, Latin name, type, fun fact, main threat, and "DISCOVERED n / 6". C opens the catalog (pauses). **Facts were written from general knowledge, not verified; the user should check them.** Species: staghorn, red coral, pillar coral, tube sponge, brain coral, sea fan.
- `CoralHazard`: spiky-coral contact damage. **Disabled** (`hazardTypes` empty) because the user wants no coral to hurt in stage 2.
- `NetFinale`: see section 4. Net art: `Resources/Net/net.png` (transparent PNG, user will supply, the teal line-art net was the chosen style) else a generated pixel net.
- `ReefDeathAudio`: music fades out on death and ambience returns.
- `WaterSurface` + `Shaders/OceanusWater.shader`: spring-wave surface with splashes, plus underwater tint.

### Shared systems
- `UIKit`: helpers for pixel UI (`NewCanvas`, `Image`, `Text`, `Box`, `Center`, `Stretch`, `PixelFont()`, `TitleFont()`). Reference resolution 1920x1080, match 0.5. Colours `Navy`, `Blue`, `LightBlue`.
- `BubbleWipe`: bubble scene transition (`SetBars`, `Cover`, `Reveal`); persists across loads; the Reef or `BubbleRevealOnly` reveals it.
- `PauseMenu`: Esc in the chase (after the dash lesson) and in the Reef. Rows: RESUME, MUSIC (1 to 10), SOUND (1 to 10), RESTART, MENU. W/S, A/D, Enter/Space, mouse.
- `CanisterGoal`: the **quest marker** (canister picture tilted 45 degrees in a round frame, Genshin style): sticks to the screen edge pointing at `reefGoal` (22, -62) with a distance in the Reef; chase has a fixed offset goal with no distance. The canister is in the Oceanus goddess's heart at the end of the game, so nothing is reachable yet. Picture: `Resources/Goal/canister.png`.
- `ItemOutlines`: faint green outline on food, red on trash (8 flat-colour copies behind the sprite, 2 screen pixels, unlit flat shader). Microplastics are deliberately **not** outlined (kept faint, alpha raised from 0.14 to 0.26 on the prefab and scene instances). `ItemOutlines.Track(go, colour)` outlines other objects.
- Catalog: `Catalog`, `CatalogDatabase` (`Resources/CatalogDatabase.asset`), `CatalogUI` (toast + reader, `CardOpened/CardClosed`), `CatalogWatcher`, `CatalogMenu` (full screen list, used by the main menu and the Reef's C key), `Progress`. Five entries: seaweed, trash, microplastics, predator, coral.
- `EndlessMenu` (stage map; boxes joined by paths drawn underneath), `OptionsMenu` (music/sound on/off + volume), `GameOverMenu` (plays `lose_level`, freezes the world; shared by both scenes), `MainMenu`, `MenuSelector`, `MenuCameraDrift`, `MouseParallax`, `ParallaxDepth`, `ScrollingBackground`, `CameraFollow` (old).
- Editor setup menus (`Assets/Editor/`): `ChaseSetup`, `MainMenuSetup`, `GameOverMenuSetup`, `AudioSetup`, `CatalogEndlessSetup`, `ReefFixesSetup`, `ReefMazeSetup`, `OceanusDevToggles`, `WaterSetup`, `SpawnerSetup`, `TrashTypesSetup`, `OceanusFixes`, `CoralLayerFix`, `HPBarSetup`, `SpriteBorderSync`. These rebuild scenes; running them overwrites hand edits, so avoid unless needed.

### Audio
- `AudioManager` (persistent singleton, mixer groups, saved volumes). Music: one looping source. API: `PlayMusic`, `FadeMusicTo`, `EnsureMusic`, `FadeOutMusic(seconds, thenAmbience)`, `PlayChaseMusic`, `MusicLocked` (the Reef locks it so `MusicStarter` can't swap the title theme out), `Sfx(name, volume, pitchJitter, minGap)` loads `Resources/SFX/<name>.wav`.
- Tracks: `Resources/Music/menu_theme.mp3` (also the title theme and the whole Reef stage), `chase_theme.mp3` (F-Zero GX/AX "Time For Kill", a **copyright placeholder**, played at gain 0.55 via `AudioManager.ChaseMusicGain`). All music loops.
- SFX in `Resources/SFX/`; level_clear was boosted +4 dB. Ambient water layers and one-shots in `Resources/Ambient/` (`loop_`, `shot_`, `whale_` prefixes), played by `AmbientSounds`.
- Source packs live in `~/Downloads/Oceanus Assets/` (ESM Ocean Game pack, music, art). The pack is licensed; keep it out of public repos if that matters.

---

## 7. Design decisions already made

- Reef cannot be "won"; it ends in a net (distance-based, not timer-based). Transition stage 1 to 2 should feel continuous (map changes planned).
- **Food heals AND refills hunger.** Hunger drain is not slowed (slowing "defeats the picture"); it is shown instead. Hunger bar sits under the HP bar, light colours, pixel blocks, with the fish-bone icon and a dark outline.
- Shark: mouth-only kills; frequent lunges; easy but not empty start. Red range marker is pixel art; the screen-edge red fade is smooth (keep).
- Corals are a safe space: predators stay out, no trash is spawned in them, nothing damages in stage 2.
- Pickup readability: green outline food, red outline trash, microplastics only slightly more visible.
- Tutorials teach by showing (pause, dim, flash), with minimal words. Key lessons continue only on the taught key (WASD for swim, Space for dash).
- Title screen font: **Jersey 10**, size 200, white, dark outline (6,-6), soft drop shadow. The in-game OCEANUS title card matches it letter for letter.
- The user wants quest marker, pause menu, hunger indicator, catalog access in stage 2, collisions "for everything not in the background" (implemented for fish).

---

## 8. Playtest 1 feedback and status

| Feedback | Status |
|---|---|
| Food vs trash vs background unclear | Outlines added (untested); background seaweed still not calmer |
| Microplastics mistaken for bubbles | Slightly more visible; user said not to change them otherwise |
| Coral health changes unnoticeable | Done in `ShelterDecay` (untested) |
| "What's my goal?" | Quest marker added; Reef goal is intentionally the net/exploration |
| Damage/death cause unclear | `HpPopups` cause labels + hunger bar + hunger card |
| Key prompts missed | F bubbles, `[C] CATALOG` hint, shorter cards; arrow-key movement **not done** |
| Shark chase too punishing early | Easy-start params added, then frequency raised again (balance not settled) |
| Calm intro area | **Not done** (idea: ~30 s of safe practice before the shark; user said the map and pacing will be reworked) |
| Predators spawn on the player | Done (spawn distance 7, relocation after the title card) |
| Dash up/down sluggish, double dash missed | Buffer + double dash done; vertical dash feel **not tuned**; no "second dash ready" cue |
| Stealth in coral unclear | **Not done** (ideas: "HIDDEN" state, "?" over predators) |
| Death physics glitch | Fixed (untested) |
| Seaweed popup sometimes missing | Fixed (waits 20 s, card also shows if the food was eaten first; untested) |

---

## 9. Open work, roughly in priority order

1. Verify everything below in Unity (see section 10) and fix what breaks.
2. Reef difficulty curve (longer, nearly-unfailable tutorial phase, then ramp); the user will specify values later.
3. Stage 1 to 2 continuity: map and transitions (user said "we will continue this later").
4. Net sprite: drop a transparent `Resources/Net/net.png`. Decide the next stage after the net.
5. Canister goal location and meaning; quest marker for stages 3 and 4.
6. Calm tutorial area before the shark; second-dash cue; arrow-key movement; "HIDDEN in coral" cue.
7. Catalogue pictures should match how items look in-game; NPC hint characters; stage 3 (pelican) and stage 4 (Oceanus boss).
8. Replace copyrighted chase music before any public release.
9. Verify the coral facts in `ReefCoralGuide` (`kinds` list).
10. Clean up: stray `.private.0` scene files; commit all `.meta` files; consider git LFS (not installed) for the ~17 MB ambient audio.

---

## 10. Things written but never run in Unity (test these first)

Quest marker (edge pinning, distance, glow), hunger bar (blocks, follow HP bar, card), item outlines and the flat shader (a shader compile error shows in the Console), shark mouth-only bite and recoil, pixel lunge marker, lunge frequency/chain lunges, pause menu (all rows, restart/menu), fish collisions (feel, performance with ~45 prey), predator avoidance of hiding corals, coral decay visuals and timer bar, coral guide (F, glow, C catalog), title card (camera bounds, Cinemachine hand-back via `WarpVirtualCamera`), net finale, Reef death audio, sand mounds (disabled), shelter-coral glow in the chase, double dash and input buffer, Windows build of the video, the new intro video (`1102.mp4`, converted to H.264).

---

## 11. How to verify code without Unity (the compile harness)

From `/Users/yyz/wkspaces/Oceanus-oceanus/Oceanus`:

```bash
python3 - <<'E'
from glob import glob
import re
files = sorted(glob("Assets/*.cs")) + sorted(glob("Assets/Chase/*.cs")) + sorted(glob("Assets/Editor/*.cs"))
t = open("Assembly-CSharp.csproj").read()
items = "  <ItemGroup>\n" + "".join(f'    <Compile Include="{f}" />\n' for f in files) + "  </ItemGroup>"
t = re.sub(r'  <ItemGroup>\s*<Compile Include=.*?</ItemGroup>', lambda m: items, t, count=1, flags=re.S)
t = t.replace("<AssemblyName>Assembly-CSharp</AssemblyName>", "<AssemblyName>OceanusCheck</AssemblyName>")
open("ZZCheck.csproj", "w").write(t)
E
dotnet build ZZCheck.csproj -v q --nologo -o /tmp/oc_out -p:BaseIntermediateOutputPath=/tmp/oc_obj/ 2>&1 | grep -E "error CS|Build succeeded|Error\(s\)"
rm -rf ZZCheck.csproj /tmp/oc_out /tmp/oc_obj
```

Last result: **0 errors** (about 85 C# files). It does not compile shaders, run scenes, or catch serialization problems. Warnings about `ReefMazeSetup` and unassigned JSON fields are harmless.

---

## 12. Build for Mac and Windows

1. Unity Hub: add **Mac Build Support (Mono)** and **Windows Build Support (Mono)** to this Unity version (needed to build Windows from a Mac).
2. `File > Build Profiles`: scenes in order MainMenu, Intro, SharkChase, Reef.
3. Mac: macOS, Architecture Intel + Apple silicon, Build. Windows: Windows, x86_64, Switch Platform, Build. Zip the whole Windows folder (exe + `_Data` + `UnityPlayer.dll`).
4. Mac Gatekeeper blocks unsigned apps: right-click, Open, or `xattr -cr Oceanus.app`. Windows SmartScreen: More info, Run anyway.
5. Play each build from the main menu through the intro video, the chase and the Reef, and listen for audio. Dev menu items do not exist in builds.

---

## 13. Key tunables (where to change them)

| What | Where |
|---|---|
| Shark lunge pace, easy start, ramp | `ChaseDirector` (Inspector) |
| Shark telegraph/surge/recoil, pixel marker | `ChaseShark` |
| Hunger rate, grace, food refill | `FishHealth` |
| Predator bite damage and cooldown | `Pred` (`biteDamageFraction`, `biteCooldown`) |
| Dash, double dash, buffer | `PlayerMovement` / `PlayerMovement_chase` |
| Fish collision bounce | `FishCollisions` |
| Net distance and look | `NetFinale` |
| Quest marker size/goal | `CanisterGoal` |
| Outline thickness/opacity | `ItemOutlines` |
| Coral decay timers and cues | `ShelterDecay` (classmate's file; keep edits additive) |
| Chase music loudness | `AudioManager.ChaseMusicGain` |
| Coral facts text | `ReefCoralGuide.kinds` |
| Painted-coral positions | `Resources/ReefCorals.json` |
| Hunger card text | `HungerIndicator.cardTitle` / `cardBody` |

---

## 14. Rules of thumb for the next assistant

- Re-read a file immediately before editing. The user and the classmate edit files while you work.
- Prefer runtime-built, self-contained components; mention any `.meta` files and scene reloads.
- After every change: run the compile harness, then tell the user plainly what is untested.
- Keep UI text tiny, keep the pixel/blue look, add juice, and ask before big design choices.
- Do not undo user-approved choices (smooth red edge flash, microplastics unchanged, no coral damage in stage 2, shark bite instant death unless the user changes it).

## Stage 3: Overfishing (bird)
- Scene `Overfishing` (`SceneFlow.Bird`), made by `Oceanus > Create Bird Stage (Overfishing)` (camera + Global Light 2D only). `Assets/Bird/BirdStage.cs` builds the rest at run time: camera scroll, sky, water, depth gradient, oil surface, bird, fish, HUD, ending.
- `BirdController` (swoop parabola, stamina via `IDashCooldown`, oil effects), `OilSurface` (3 perspective rows of oil/clean cells, `coverage` 0..1), art in `Resources/Bird/`.
- Fish species are the `species` array on `BirdStage` (all are food, none bite). Story length `storyMeters` (700). Endless coverage caps at 0.9.
- Story: at coverage >= 0.97 fish stop; when the bird starves, a placeholder line, `Progress.Complete("Overfishing")`, then scene "Oceanus" if it exists, else the main menu. Earlier death: TRY AGAIN / MENU panel.
- `NetFinale` ends with a placeholder line and a bubble wipe into this stage.
- `HungerIndicator` and `PauseMenu` are created by `BirdStage` itself (not by their sceneLoaded hooks), so the bird exists first.
- Dev: `Oceanus > Dev > Start Bird Stage`, `Bird Stage Starts Near The End`, `Reef Net Comes Quickly`.
