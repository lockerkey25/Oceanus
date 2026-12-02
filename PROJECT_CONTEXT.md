# Oceanus: project context for a new assistant

Read this first. It covers what the game is, how the code is organised, the decisions already made, how the user likes to work, what is untested, and what is left to do. It was written by the previous assistant (Kiro) at hand-off. Where it says "untested", nobody has run it in Unity.

---

## 0. LOCKED: decided by the user, do not change or "fix"

These were asked for directly by the user, sometimes more than once after they were undone. Do not change them, add a setting that overrides them by default, or reintroduce the old behaviour. If a playtest seems to argue against one, ask the user first.

**Shark chase**
- **Touching the shark = 100% damage.** Swimming into its body or shut mouth (`ChaseShark.Touched` → `ChaseDirector.OnTouchedShark`, `touchDamageFraction` 1). `touchCappedAtBite` must stay **off**.
- **The open-jaw bite = 50 damage** (`ChaseDirector.biteDamage` 50, also saved in `SharkChase.unity`).
- **The lunge reach never grows after the warning starts.** It is locked when the telegraph begins (`ChaseShark.lockedReach`, `StartLunge`), for every lunge including the tutorial warm-ups. Only the guided lunges with `trackDuringSurge` (dash lesson, coral ending) follow the fish. `aimTracksFish` must stay **off**: it made the X follow the fish during the warning, so a dash stretched the lunge.
- **The lunge X marks where the jaws actually stop**, warm-up lunges included (they stop short of the fish, and so does their X). `MarkerShift()` returns 0; do not move the warm-up X onto the fish.

- **The tutorial's first net fills the water from surface to floor** (`ChaseLevel.fullHeightLessonNet`, `WallNet`): the player must dash through it or get caught.
- **Slow motion only when caught in that first net** (`ChaseDirector.OnFirstNetCaught`, `firstNetSlow` 0.3, zooms in like the dash lesson). Dashing through it never triggers it; later nets never do.

**Bird stage (Overfishing)**
- The bird **floats on the water surface when it dies** (`BirdController`, `deadFloatOffset`, `deadFloatAngle`); it does not sink.
- **More oil on the bird = it flies clearly lower** (`BirdStage.maxHeightLoss` 2.6, `heightLossCurve` 0.6, `minAboveWater` 0.8).

**Reef**
- The net finale also triggers near the **right edge of the map**, whatever the distance swum (`NetFinale.rightEdgeTrigger` 4).
- Coral-breaking sounds play **only when that coral is on screen** (`AudioManager.SfxIfVisible`, used by `ShelterDecay`).

- The fish **starts at the left end of the map** (x -50), where the seafloor shows on screen (`Reef.unity` player position and `TitleCardSequence.dropX`).

- **No canister marker or distance in Endless mode** (`CanisterGoal` is not created when `SceneFlow.Endless`).

**Distance counter (whole story)**
- **Keep the journey counter** (`JourneyHud`): one countdown across the story, 12,000 m at the shark chase, 11,650 Reef, 11,400 bird (time skips drop it to 3,600), whale to 40 m, the dive to 0, at real scale (1 unit = 1 m). The user chose this over the older per-stage numbers (Reef ~6,000, bird ~5,000): do not bring those back. `CanisterGoal.reefGoal` / `reefMetresPerUnit` and `BirdStage.metresPerUnit` are only fallbacks / the Endless score.

**Main menu**
- **Continue + stage select:** a first-time player sees START GAME (intro, then the chase). Once they have been into the story, START GAME becomes CONTINUE (back to the last story stage loaded, saved by `SceneFlow` on every story scene load; the stage is shown beside it, e.g. "STAGE 2 - CORAL REEF", and under the title in the canister menu). Once stage 1 is completed a STAGE SELECT option is added under it (copied from the START button at runtime by `MainMenu.EnsureStoryOptions`), opening the SELECT STAGE map (`EndlessMenu.storyMode`): stage 1 always open, each later stage once the one before it is completed. `MainMenu.continueOption` off = the old START GAME that opened the stage select.

**Canister main menu**
- The highlight box is sized from the letters' measured on-screen position (`CanisterMenu`, `measA0`/`measA1`); it was too short on first entry. Keep the measurement.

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
- **Editor menus (editor only, never in builds; all in `Assets/Editor/OceanusDevToggles.cs` except setup):** `Oceanus > Play` (From Main Menu on/off, Open Scene Only Cmd+Opt+P, Shark Chase / Coral Reef / Bird Stage launch that stage once); `Oceanus > Test Shortcuts` (Skip Intro Cutscene, Skip Chase Tutorial, Reef Title Card Every Time, Reef Net Comes Quickly, Bird Stage Starts Near The End, Unlock Everything, Turn All Off; EditorPrefs); `Oceanus > Save Data` (**Reset To First Run** = wipe PlayerPrefs + all shortcuts off + play from menu, optionally plays; Reset Story Progress Only; Show Saved Data); `Oceanus > Visual Effects` (project switches); `Oceanus > Art Tools`; `Oceanus > Scene Setup (already done)` (one-time scene builders). A stage launched straight from Play never changes the CONTINUE save (`SceneFlow` ignores the scene Play started in). Removed: Skip Shark Chase (use Play > Coral Reef), Reset First Play (the intro always plays), Show/Reset Karma.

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
- `ChaseDirector`: the stage script. Order: Reveal (shark charges in) → SwimLesson (WASD card) → OpenWater (food and trash lessons) → DashLesson → endless phase with scheduled lunges → after `shelterTime` (20 s) a shelter coral appears → cutscene (fish hides, shark gives up, "ESCAPED!") → swim-out + bubble wipe → Reef. Easy-start knobs: `calmStartSeconds` 5, `easeInSeconds` 100, `earlyLungeSpacing`, `earlyTelegraphBonus`, `earlySpeedScale`, `lungeFrequency` 2.4, `rampSpeedUp` 1.6, `chainLungeChance` (0.15 to 0.45). Shark damage: open-jaw bite = `biteDamage` **50**; touching the shark's body or shut mouth = **100%** (`touchDamageFraction` 1). See section 0. `PauseAllowed` becomes true after the dash lesson. Chase music: `AudioManager.PlayChaseMusic()` at "SWIM!", faded out when the fish hides or dies.
- `ChaseShark`: lunge phases Telegraph, Surge, Hold, Retreat. The open mouth bites (50 damage); touching the body or shut mouth costs 100% HP (section 0). If a bite doesn't kill, `Recoil()` (backs off, `recoilSeconds` 2.2 s lock). Pixel-art lunge marker (dashes + X, `markerPixel` 0.03).
- `ChaseCamera`, `ChaseLevel` (scrolling floor, trash/food patterns, decor; harmless decor is off, sand mounds are off via `sandMounds`), `ChaseSandMound` (generated sand bumps, disabled), `ChaseTutorialUI` (cards, letterbox, fades, red edge flash and danger vignette; **keep the smooth fade, the user rejected a pixelated version**), `ContinueIndicator` (ENTER mark and `Pressed()`), `FlashHighlight` (blinks tagged objects in lessons; ignores objects named "Outline"), `CoralGlow` (halo + sparkles on the shelter coral), `SpeedBubbles`, `TrashSinker`, `ParallaxLoop`, `ParallaxScatter`.
- Tutorial card texts are short on purpose: "Press SPACE to dash." etc. Their values are serialized in `SharkChase.unity` (edit both script default and scene).

### Coral Reef
- Map: `Assets/ReefMaze/` generated art (rock, decor with painted corals, back) + `ReefMaze_Colliders.json`, built by `Editor/ReefMazeSetup.cs`. Camera bounds object `CameraBounds` (about x -23..23, y -21..11). Player start (-50, 1.5) at the left end, where the seafloor is in view (scene position and `TitleCardSequence.dropX` -50; the camera clamps to x about -51 there). Map now spans about x -56.4..53.4. Sky tiles up to y about 11; water level 3.095.
- `EcosystemKeeper`: spawns hiding corals (15), predators, prey; predators keep `minPredatorDistanceFromPlayer` 7. `Pred` / `Prey`: wander freely (`limitWander` off), prey flees to shelters; **predator bite = `biteDamage` 40 HP** (user decision, 2026-11-27), then it leaves the player alone for `biteCooldown` 3.5 s; predators never enter hiding corals (`ShelterZones`), `ItemSpawner` never places trash inside them.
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
- `PauseMenu`: Esc in every stage (in the chase after the dash lesson). Rows: RESUME, OPTIONS, RESTART, MAIN MENU. OPTIONS: music and sound effects on/off, both volumes (1 to 10), BACK. W/S, A/D, Enter/Space, Esc, mouse.
- `CanisterGoal`: the **quest marker** (canister picture tilted 45 degrees in a round frame, Genshin style): sticks to the screen edge pointing at `reefGoal` (22, -62) with a distance in the Reef; chase has a fixed offset goal with no distance. The canister is in the Oceanus goddess's heart at the end of the game, so nothing is reachable yet. Picture: `Resources/Goal/canister.png`.
- `ItemOutlines`: faint green outline on food, red on trash (8 flat-colour copies behind the sprite, 2 screen pixels, unlit flat shader). Microplastics are deliberately **not** outlined (kept faint, alpha raised from 0.14 to 0.26 on the prefab and scene instances). `ItemOutlines.Track(go, colour)` outlines other objects.
- Catalog: `Catalog`, `CatalogDatabase` (`Resources/CatalogDatabase.asset`), `CatalogUI` (toast + reader, `CardOpened/CardClosed`), `CatalogWatcher`, `CatalogMenu` (full screen list, used by the main menu and the Reef's C key), `Progress`. Five entries: seaweed, trash, microplastics, predator, coral.
- `EndlessMenu` (stage map; boxes joined by paths drawn underneath), `OptionsMenu` (music/sound on/off + volume), `GameOverMenu` (plays `lose_level`, freezes the world; shared by both scenes), `MainMenu`, `MenuSelector`, `MenuCameraDrift`, `MouseParallax`, `ParallaxDepth`, `ScrollingBackground`, `CameraFollow` (old).
- Editor setup menus (`Assets/Editor/`): `ChaseSetup`, `MainMenuSetup`, `GameOverMenuSetup`, `AudioSetup`, `CatalogEndlessSetup`, `ReefFixesSetup`, `ReefMazeSetup`, `OceanusDevToggles`, `WaterSetup`, `SpawnerSetup`, `TrashTypesSetup`, `OceanusFixes`, `CoralLayerFix`, `HPBarSetup`, `SpriteBorderSync`. These rebuild scenes; running them overwrites hand edits, so avoid unless needed.

### Audio
- `AudioManager` (persistent singleton, mixer groups, saved volumes). Music: one `LoopingSource` (seamless loops, points in `Resources/AudioLoops.txt`). API: `PlayMusic`, `FadeMusicTo`, `EnsureMusic`, `FadeOutMusic(seconds, thenAmbience)`, `PlayChaseMusic`, `MusicLocked` (the Reef locks it so `MusicStarter` can't swap the title theme out), `Sfx(name, volume, pitchJitter, minGap)` loads `Resources/SFX/<name>.wav`.
- Tracks: `Resources/Music/menu_theme.mp3` (also the title theme and the whole Reef stage), `chase_theme.mp3` (F-Zero GX/AX "Time For Kill", a **copyright placeholder**, each track has its own `gain=` in `Resources/AudioLoops.txt`). All music loops.
- SFX in `Resources/SFX/`; level_clear was boosted +4 dB. Ambient water layers and one-shots in `Resources/Ambient/` (`loop_`, `shot_`, `whale_` prefixes), played by `AmbientSounds`.
- Source packs live in `~/Downloads/Oceanus Assets/` (ESM Ocean Game pack, music, art). The pack is licensed; keep it out of public repos if that matters.

---

## 7. Design decisions already made

- Reef cannot be "won"; it ends in a net (distance-based, not timer-based). Transition stage 1 to 2 should feel continuous (map changes planned).
- **Food heals AND refills hunger.** Hunger drain is not slowed (slowing "defeats the picture"); it is shown instead. Hunger bar sits under the HP bar, light colours, pixel blocks, with the fish-bone icon and a dark outline.
- Shark: bite 50, touch 100% (section 0); lunge reach fixed once the warning starts; frequent lunges; easy but not empty start. Red range marker is pixel art; the screen-edge red fade is smooth (keep).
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
| Predator bite damage and cooldown | `Pred` (`biteDamage` 40, `biteCooldown`) |
| Dash, double dash, buffer | `PlayerMovement` / `PlayerMovement_chase` |
| Fish collision bounce | `FishCollisions` |
| Net distance and look | `NetFinale` |
| Quest marker size/goal | `CanisterGoal` |
| Outline thickness/opacity | `ItemOutlines` |
| Coral decay timers and cues | `ShelterDecay` (classmate's file; keep edits additive) |
| Loudness of each music track | `gain=` in `Resources/AudioLoops.txt` |
| Loop points of every music track and loop | `Resources/AudioLoops.txt` |
| Talking voices (speed, spacing, volume) | `DialogueVoice.styles`; sounds in `Resources/Voice/` |
| Whale scene calls and music cues | `Resources/Dialogue/whale.txt` (`@sound`, `@music`) |
| Dive sound levels and how muffled the music gets | `DiveAmbience`; `AudioManager.DeepPitch`, `DeepCutoff` |
| Turtle speed, dash, cooldown | `TurtleController` |
| Shield pickups: how often, how much | `OceanusSnacks` |
| How much the boss fight eases after repeated deaths | `BossAssist` (`enabled`, `freeDeaths`, `steps`, multipliers) |
| Oceanus's bar | `BossBar` (`Enabled` off = the old KNOTS count; size constants at the top) |
| Coral facts text | `ReefCoralGuide.kinds` |
| Painted-coral positions | `Resources/ReefCorals.json` |
| Hunger card text | `HungerIndicator.cardTitle` / `cardBody` |

---

## 14. Rules of thumb for the next assistant

- Re-read a file immediately before editing. The user and the classmate edit files while you work.
- Prefer runtime-built, self-contained components; mention any `.meta` files and scene reloads.
- After every change: run the compile harness, then tell the user plainly what is untested.
- Keep UI text tiny, keep the pixel/blue look, add juice, and ask before big design choices.
- Do not undo user-approved choices (smooth red edge flash, microplastics unchanged, no coral damage in stage 2, and everything in section 0).
- **Whenever you finish a change, add it to the change log at the end of this file** (date, what, where), and add anything the user insists on to section 0.

## Stage 3: Overfishing (bird)
- Scene `Overfishing` (`SceneFlow.Bird`), made by `Oceanus > Create Bird Stage (Overfishing)` (camera + Global Light 2D only). `Assets/Bird/BirdStage.cs` builds the rest at run time: camera scroll, sky, water, depth gradient, oil surface, bird, fish, HUD, ending.
- `BirdController` (swoop parabola, stamina via `IDashCooldown`, oil effects), `OilSurface` (3 perspective rows of oil/clean cells, `coverage` 0..1), art in `Resources/Bird/`.
- Fish species are the `species` array on `BirdStage` (all are food, none bite). Story length `storyMeters` (700). Endless coverage caps at 0.9.
- Story: at coverage >= 0.97 fish stop; when the bird starves, a placeholder line, `Progress.Complete("Overfishing")`, then scene "Oceanus" if it exists, else the main menu. Earlier death: TRY AGAIN / MENU panel.
- `NetFinale` ends with a placeholder line and a bubble wipe into this stage.
- `HungerIndicator` and `PauseMenu` are created by `BirdStage` itself (not by their sceneLoaded hooks), so the bird exists first.
- Testing: `Oceanus > Play > Bird Stage`; `Oceanus > Test Shortcuts > Bird Stage Starts Near The End`, `Reef Net Comes Quickly`.

---

## Change log (newest last)

Kept by both assistants. One line per change: date, what changed, where. Anything the user insisted on also goes in section 0.

- 2026-11-17 Canister menu: stair-step labels, rust, lid turning with the can, labels behind the swimming fish (`CanisterMenu`, `AbyssalBackdrop`).
- 2026-11-17 Reef map extended to the right with a natural slope (`Tools/ReefMaze/extend_right.py`, new tile column `_2_0`, `ReefMaze_Colliders.json`, `ReefCorals.json`).
- 2026-11-17 Canister quest marker pinned at about 25% from the bottom right (`CanisterGoal.reefPinned`, `reefPinnedHeight`).
- 2026-11-17 Net finale also triggers near the right map edge (`NetFinale.rightEdgeTrigger`).
- 2026-11-17 Shark: lunge reach locked at the warning for all lunges; touching the shark costs 100% (`ChaseShark`, `ChaseDirector.touchDamageFraction`).
- 2026-11-17 Catalogue: item text moved below the picture (`CatalogMenu`, body at (225,-160), 900x440).
- 2026-11-17 Bird stage: progress bar with a mini bird (since redesigned by the classmate into the top oil track); dead bird floats on the surface; oil makes the bird fly lower (`BirdStage`, `BirdController`).
- 2026-11-19 Canister menu: highlight box measured from the real letters, re-layout on window resize (`CanisterMenu`).
- 2026-11-19 `ChaseShark.aimTracksFish` default off (it let dashes stretch the lunge).
- 2026-11-19 Coral-break sound only when on screen (`AudioManager.SfxIfVisible`, `ShelterDecay`).
- 2026-11-19 Turtle sprite added: `Assets/boss/turtle.png` (69x37, Point filter, 40 PPU).
- 2026-11-25 `ChaseDirector.touchCappedAtBite` default off: touch = 100%, bite = 50 (user decision, section 0).
- 2026-11-25 Warm-up lunge X shows where the jaws actually stop, not on the fish (`ChaseShark.MarkerShift` returns 0).
- 2026-11-25 Added section 0 (locked decisions) and this change log.
- 2026-11-25 Reef start moved to the left end, x -50, so the seafloor is on screen (`Reef.unity` player + both camera positions, `TitleCardSequence.dropX` -50, was -14.5).
- 2026-11-25 Pause menu: option text centred in each bar, the > arrow stays at the left (`PauseMenu`).
- 2026-11-25 Vertical dashes: an upward dash is only halved near the surface, not everywhere underwater (`controls.cs`, as `playermovement_chase.cs` already did); chase `verticalDashForward` 0.9 -> 0.35 so up/down dashes really go up/down (script + `SharkChase.unity`).
- 2026-11-25 Normal-mode stage select: `EndlessMenu.storyMode` (SELECT STAGE, CLEAR/PLAY/LOCKED), made by `MainMenu` (`stageMenu`) and opened by START GAME once the Shark Chase is completed; `SceneFlow.StartStoryAt(stage)` starts a story stage directly.
- 2026-11-25 Distance numbers scaled for display: Reef canister marker x30 (`CanisterGoal.reefMetresPerUnit`, start reads ~6000 m); bird distance x11.1 (`BirdStage.metresPerUnit`, full story flight ~5000 m, endless score/best). Gameplay distances unchanged.
- 2026-11-25 Reef canister distance back to 1 m per unit (real swim speed); the canister goal moved to (5950, -24) so the start reads ~6000 m (`CanisterGoal.reefGoal`).
- 2026-11-25 Canister quest marker and its distance removed from Endless mode, chase and Reef (`CanisterGoal.OnSceneLoaded`).
- 2026-11-25 Reef death: the dead fish floats up at one steady slow speed at any depth (`PlayerMovement.deathRiseSpeed` 0.9 u/s in `controls.cs`; was "reach the surface in 1.3 s from any depth").
- 2026-11-25 Reef death rise 1.2 u/s; the game over menu opens when the dead fish reaches the surface or after 5 s, whichever is first (`GameOverMenu.maxFloatWait`, `PlayerMovement.DeathFloatDone`). Other stages keep `menuDelay`.
- 2026-11-25 Shark chase tutorial: first net is a full-height wall net (`ChaseLevel.WallNet`, `LessonNet`); getting caught in it (not dashing through) slows time to 0.3 and zooms in until the fish breaks free (`ChaseDirector.OnFirstNetCaught`, `FirstNetSlowMo`).
- 2026-11-25 Tutorial wall net 60% thinner (`ChaseLevel.lessonNetWidth` 0.4, width only; floats keep their shape).
- 2026-11-25 Reef coral decay timers 30% shorter: grey after 17.5-28 s (was 25-40), break 10.5-17.5 s later (was 15-25) (`ShelterDecay` defaults, `EcosystemKeeper` templates, `Editor/ReefFixesSetup`, all 6 corals in `Reef.unity`).

## Whale scene (after the bird)
- Scene `Whale` (camera + light only); `Assets/Story/WhaleStage.cs` builds it. Flow: bird story ending -> Whale -> Oceanus -> ending A/B by karma -> main menu.
- Dialogue text, choices, karma (`++`) and branches live in `Assets/Resources/Dialogue/whale.txt` (format at the top of the file). Lines marked `[placeholder: ...]` still need writing.
- Box art: `Resources/Dialogue/` (drawn at 1/5 size). Whale art: `Resources/Whale/whale.png`.
- Ending (`Assets/Story/StoryEndings.cs`): total `Karma.Value` >= `goodEndingKarma` (6; fish freed from nets count too) = ending A. Saved in PlayerPrefs `Oceanus.Ending`. CONTINUE keeps karma; stage select / START GAME reset it.
- Test: `Oceanus > Play > Whale (dialogue)`.

## Oceanus phase (after the whale)
- Scene `Oceanus` (camera + light only); `Assets/Story/OceanusStage.cs` builds it: she emerges from the dark, two frames alternate, SPACE goes to the ending.
- Art: `Resources/Oceanus/oceanus_0/1.png` (+ `_n` normal maps), exported from the user's `Untitled_Artwork.psd` (the two top groups; hidden background left out). The normal maps were generated per PSD layer from the drawn lines.
- The teammate's `bossfightph1` scene and `Assets/boss` are untouched.
- Test: `Oceanus > Play > Oceanus (goddess)`.
- Puppet: `Assets/Story/OceanusRig.cs` deforms layers `rig_back/mid/face/front(_n)` (face_glare = narrowed eyes). `OceanusStage.liveRig` off = the two flat frames.
- **Polish pass (Nov 2026).** All switchable; originals of recoloured/edited art are in `Tools/originals/`.
  - Game Over tips: text and conditions in `Resources/Tips.txt`, picked by `GameTips`. The Game Over screen stays **black** (asked for).
  - Health: `TideGauge` (porthole heart + water tube; `TideGauge.Enabled` off = old sprites). Hunger shows as bubbles.
  - Markers (2026-11-27): the floating `CanisterGoal` pointer in **every** story stage with the metres under it; the top-right card and stage blocks are off (`JourneyHud.ShowCard`, asked for: it broke immersion). Metres start at 12,000 and count at **real scale** while swimming/flying (1 unit = 1 m); the big jumps are the bird's time skips and the whale (`JourneyHud.From/To`; the dive is the last 40 m). Reef sub-goals: `ReefQuests` + `Resources/Quests.txt`.
  - Bird ending (`BirdStage.Swipes`, `Bird/TimeSkipView.cs`): the flight you control keeps the original length (`storyMeters * successCoverage`) and ends at `flownOil` (0.5) sea oil. Then a cutscene (bars, no HUD): `swipes` (3) day-night clock wipes drawn as pixel water, under the cinematic bars (the glowing hand was removed at the user's request),, one at a time with flying between, each adding oil and dropping the metres, until the sea is all oil. Control returns, the sea starves the bird (`drainDelay`), it **plunges** in and floats up. A dead bird always shows `bird_0`. Speed and hunger follow the original curve (`Wear`). **Not mid-flight** (asked for: it broke the flow).
  - Dive pips ride **under the bird** (`BirdStage.UpdateDivePips`; `divesOnHud` off).
  - Shark chase: the shark breaks everything it touches (`ChaseShark.SmashThings`, `ChaseLevel.Smash`, `Chase/ShatterFX.cs`; `smashSound` is a **stand-in**, `net_shark_break`).
  - Reef ending (`NetFinale.InTheSea`, `Nets/TrawlNet.cs`, `StageHandover.cs`): a world-space bag net closes round the fish, SPACE struggle, it is **hauled to the surface**, a seabird (world sprite, bird-stage size) dives and eats it, the camera climbs to the bird stage's opening framing and the scene **crossfades** into it, no cutscene (the story line shows as a caption). `inWorld` off = the old screen net and card. The fish is `invulnerable` during it; Cinemachine is switched off at the catch.
  - Reef sub-goals skip anything done before it was asked for (`ReefQuests`). Seaweed sway skips the outline copies (named "Outline").
  - Phase 1: only the two side strands lash when a knot is freed; the three upward ones (top, upper pair) never swing (`Strand.lashes`).
  - Hunger bubbles: green, turning the `HpPopups` damage red as the timer runs low.
  - Blue outlines: `Tools/blue_outlines.py` (`--restore` undoes), `UIKit.Ink`, `BlueInk` for scene UI. Completed reef corals: `Tools/fix_reef_corals.py` (`--restore`).
  - Bird sea: layered perspective surface (`BirdStage.perspectiveSea`), one oil sheet that covers the whole sea near the end (`OilSurface`), litter/glints/boats (`SeaSurfaceLife`).
  - Oceanus: joined hair locks move together; the freed-knot sweep swings her real lock. Phase 2 art (profile, 2 frames x 4 layers, oil barrel) is in `Resources/Oceanus/phase2/`, not used yet.
- Oceanus arrival (`Story/OceanusDescent.cs`, `OceanusStage.descent`): the turtle dives into the dark (HOLD S), sinking trash fades out near the bottom (`clearTrashFrom`), cutscene to screen centre while the camera comes in close, she emerges **seen close** (`talkZoom`, `talkCentre`), dialogue from `Resources/Dialogue/oceanus.txt` (**draft placeholder lines**), then the camera **pulls back** (`pullOutSeconds`) and phase 1 starts. First visit only; retries fade in. Journey card: the last 400 m are this dive, 0 on reaching her.
- Her irises are the **pale shape** in each eye (the mid-blue round it is the eye). Layered, as asked: the face (`rig_face_open`, `rig_face_glare_open`) has the eyes cut out, and behind it `Story/OceanusEyes.cs` draws the plain eye with a **full round iris** that follows `rig.lookAt` with lag. Rerun `Tools/oceanus_eyes.py` if the face art changes. Dialogue uses the flat box (`Dialogue/box_flat`) and zooms on her face (`OceanusDescent.talkZoom`). The health heart (`TideGauge`) shows the current animal. The circle is drawn and moves in **whole drawing pixels (2x2 texels)**, matching her art; don't draw it finer. As in the drawing, the iris keeps a one-pixel margin of the eye colour from the lids (`MARGIN` in the tool, `show` in eyes.json).
- Rope hair (`OceanusRig.ropeHair`, on): middle and front hair are 19 locks in `Resources/Oceanus/strands/`, each on a spring-joint rope with a skinned mesh (`Assets/Story/HairRopes.cs`). `rig.Tug` whips a lock. Recut after changing the layer art: `python3 Tools/oceanus_cut_strands.py` (lock centre lines are listed in it). Locks run 200 drawing px past the screen edge (`EXTEND`), so no end shows when they swing or sweep.
- Bending a sprite mesh: use `SpriteMesh.Bend` (positions **and** the resting UVs). Setting positions alone leaves the picture still and only moves its outline. `OverrideGeometry` only works inside the game loop (Start/Update, not Awake on the first scene).
- **Phase 1 (built):** `Assets/Story/Boss/` - `OceanusPhase1` (5 hair strands, 12 trash knots, outer first, E starts a WASD quick time event, freed strand sweeps the screen, HUD, how-to card), `TurtleController` (WASD, SPACE dash with invulnerability, shield 50 then FishHealth 100, shared Game Over menu), `OceanusHazards` (bubbles: mash SPACE; lionfish; shark charge with warning; hair sweeps). Art in `Resources/Oceanus/` (turtle from `Assets/boss/turtle.png` plus blue outline; lionfish from the whale PSD). `OceanusStage.fight` off skips it.
- Knots (2026-11-27): no halo or rings. Each is trash with a shadow and uneven loose strands in the hair's own colour snagged across it; open ones rock and glint. `OceanusPhase1.Prepare` puts them in as she appears (before the fight; `Started` marks the fight).
- Health gauge juice (`TideGauge`): heart + animal are one layer that thumps (`beatPunch`) with a ring, glow, tube pulse and starfish bump; hit/heal bursts, hunger flash. Animal icons have **blue** outlines.
- **Phase 2 (not built):** dash into her heart to free the canister while dodging trash from her hair; hits push back and drop more trash. A placeholder card stands in, then the ending.

## Colour rule
- Shadows are never grey or black: `Assets/ShadowTint.cs` + `Resources/Shaders/OceanusShadowTint.shader` lift darks to blue-violet over every scene and menu.
- 2026-11-27 User decision: keep the `JourneyHud` journey counter (12,000 m to 0 across the story); it replaces the per-stage Reef ~6,000 / bird ~5,000 numbers (section 0).
- 2026-11-28 Memory: long audio set to Streaming (music: bird/chase themes; loops: loop_bubbles, loop_rumble, deep_rumble, reefloop_underwater, underwater_ambience_loop; Bird/ocean_waves); SFX over 1 MB set to Compressed In Memory (chase_start, catalog_add, level_clear, shark_passby, achievement, shark_growl, shark_lunge, splash_in, coral_break, lose_level, shark_open, card_show). Short SFX stay Decompress On Load.
- 2026-11-28 Memory: the 12 Reef map tiles (`Assets/ReefMaze/`) use High Quality compression (BC7 on desktop) instead of none (~134 MB -> ~34 MB). The 4 Back tiles were padded from 1406 to 1408 px tall with 2 transparent rows at the top (compressed formats need sizes divisible by 4; the bottom-left pivot keeps them in place). If the tiles are regenerated, keep heights a multiple of 4 and the import set to High Quality.
- 2026-11-28 Oceanus (turtle) stage: dash cooldown bar under the turtle (`TurtleController` implements `IDashCooldown`, adds `DashCooldownBar`, `dashBar` switch) and damage details: shield hits pop up in blue as "-N CAUSE (SHIELD)" (`HpPopups.ShowShield`), HP hits in red as before.
- 2026-11-28 Oceanus phase 1 knots: the quick time event asks you to type a word (A-Z keys) from `Resources/Oceanus/untangle_words.txt` (one per line, # comments, editable) instead of random WASD; length = `firstKnotKeys` + knot depth (closest length if none); a wrong letter costs `wrongLetterPenalty` 0.4 s instead of restarting; SPACE still lets go (`OceanusPhase1.PickWord`, `LetterPressed`).
- 2026-11-28 Untangle words: knots asking for 4+ letters take any word of 4 letters or more (no exact length or upper limit; `OceanusPhase1.openLengthFrom` 4). Outer knots still use 3-letter words.
- 2026-11-28 Voices (Undertale / Deltarune style): `Story/DialogueVoice.cs` repeats one very short sound per typed letter; speaker `whale` uses a 68 ms slice of the user's `whale_cut.mov`, `mc` three synthesised bubble "blu"s. Silent on spaces, punctuation and text between *asterisks*; short rests at , . ! ?. A speaker with no `Resources/Voice/<name>_N` file is silent.
- 2026-11-28 Seamless loops: `LoopingSource.cs` cross-fades two copies at the points in `Resources/AudioLoops.txt` (the chase, bird and underwater ambience files ended in seconds of silence).
- 2026-11-28 Music (**copyright placeholders**, OMORI soundtrack, replace before any release): `whale_theme`, `whale_ending_good`, `whale_ending_bad` (cued by `@music` in `whale.txt`; "ending" uses the karma rule of `StoryEndings`), `dive_theme` (descent; pitched down and low-pass filtered with depth, no filter in web builds). Dive layers: `Story/DiveAmbience.cs`.
- 2026-11-28 Whale calls `SFX/whale_high`, `whale_low` play through one voice (`WhaleCry`): they never stack, duck the music, and sit under speech.
- 2026-11-28 Generated sounds come from `Tools/make_audio.py`; turtle frames from `Tools/export_turtle.py` (the final leatherback drawing: 4 swim frames and a dash frame; old `turtle.png` kept, unused).
- 2026-11-28 User decision: turtles are slow: speed 3.4 (was 5.2), softer dash (8.5 for 0.28 s, little glide), cooldown 1.8 s (was 0.65). Shield amount unchanged.
- 2026-11-28 User picked **jellyfish vs bags** for the turtle's shield (`Story/Boss/OceanusSnacks.cs`): a jellyfish +10 shield (left alone when full), a look-alike plastic bag -10 shield and slowed 2 s, never HP. First one is a jellyfish, never more than two of a kind running. Art `Resources/Oceanus/jelly_*`, `bag_*` from `Tools/make_pickups.py` (placeholders). User said not to worry about it being too easy: the fight is hard.
- Test runs on a scratch copy must be silent and must patch `companyName` in `Assets/Settings/Build Profiles/*.asset` too (the web profile overrides it, so tests were writing to the real saved game).
- 2026-11-28 User decision: the boss fight eases for a player who keeps dying (`BossAssist`): nothing after the first death, then three steps to damage x0.65, attacks 1.45x further apart, 0.82x speed, longer warnings, fewer bubble presses, 1.35x typing time, more jellyfish. Not shown on screen. Cleared on winning or at the main menu. Boss fight only.
- 2026-11-29 Oceanus bar (`Story/Boss/BossBar.cs`), user request: top centre, long and slim, blue water in a glass tube like `TideGauge`, no portrait, starfish at both ends (decoration symmetrical), **drains normally towards the left** (the user did NOT want the fill symmetrical), **no tick marks** (looked like lab equipment), tab under it "OCEANUS - PHASE 1 / 2". Knots near the top middle are held lower (`BossBar.KnotCeiling`).
- 2026-11-29 The talk with Oceanus has its own music, `Resources/Music/oceanus_talk.mp3` ("Great One's Nightmare", a Bloodborne-inspired track the user supplied: **copyright placeholder**). Starts with the first line, fades when the turtle moves off. `AudioLoops.txt` has a `from=` option to skip a silent opening.
- 2026-11-29 Pause menu has OPTIONS (music / sound effects on-off and volume), built in `PauseMenu.BuildOptions` and run by `OptionsMenu`.
- 2026-11-29 User: music was too loud against the sound effects (the whale theme most). Every track now has a `gain=` that puts it well under the effects even at volume 10; keep new tracks in line. New tracks start at once (short fades; `oceanus_talk` begins 7 s in, past its silent creep).
- 2026-11-29 User: the bird's time swipe has no glow; it is a pixel water wave (foam, bands, spray, bubbles), and wipes and effects sit behind the cinematic bars (canvas order 240, bars 250).
- 2026-12-01 Oceanus's fight music (her OST, user-supplied `boss fight.mov`, a 15 minute video's audio; **copyright status unknown, treat as a placeholder**): `Resources/Music/oceanus_fight.mp3` is its first 109 s only (cut on MP3 frame boundaries, 36 MB down to 4 MB). It starts at full strength; the music repeats every 99.995 s, so `AudioLoops.txt` loops it 6 s to 105.995215 s, `gain=0.45`. `OceanusPhase1.Run` starts it right after the how-to card (the chase theme if the file is missing); the phase's end fades it to the ambience. The untrimmed original is not in the project.
- 2026-12-01 User decision, first stage easier: the tutorial's practice lunges after the two fakes still lock on to the fish (the reach stays locked from the start of the warning, as in section 0), but the jaws stop `ChaseDirector.warmUpRealShortfall` (0.7) short of it, the X shows where, and there is `warmUpRealLag` (0.25 s) more warning plus slower height line-up (`aimLag` 3). Later lunges are unchanged.
- 2026-12-01 The goal canister icon (HUD pointer, journey counter, time-swipe plate) is rust red like the main menu's can, not lavender: `Tools/rust_canister.py` (`--restore` puts the lavender back; original in `Tools/originals/Assets/Resources/Goal/canister_lavender.png`). Any new canister art should use the menu's rust colours (`CanisterMenu.rustDark/rustMid/rustLight`).
- 2026-12-01 Tutorials show **once, ever** (user request): `Tutorials.cs` keeps "seen" flags in PlayerPrefs (`Oceanus.Tutorial.<id>`: chase, chase.net, reef.predator / microplastic / net, hunger, bird.dive, bird.trash, oceanus.howto). `SceneFlow` no longer re-arms them on START GAME, STAGE SELECT or CONTINUE; "Reset To First Run" wipes them with the rest of PlayerPrefs. `ChaseDirector.ResetTutorial` / `BirdStage.ResetTutorial` still exist and forget theirs (nothing calls them now).
- 2026-12-01 Reef net tip ("NET - dash through, or spam SPACE") removed: `ReefTutorial.showNetHint` false (the player was told in the chase).
- 2026-12-01 Reef counters: **story** has no FREED text; a `FishPointer` (round orange badge, fish icon) points at the nearest net with a trapped fish, and the coral quest pointer (`ReefQuests`, mint diamond) now wears a coral icon, so the two read apart. **Endless** shows "FREED x/y" and "DISCOVERED x/y" under the HP bar and hunger bubbles (`ReefNets.BuildCounter`).
- 2026-12-01 The sea floor's blue top outline in the shark chase is 2 px (was 5): `Tools/thin_ground_outline.py` (`--restore`, original in `Tools/originals/Assets/Chase/ground_strip.png`).
- 2026-12-01 The health gauge shows a skull in place of the animal once it has died (`TideGauge.SkullShape`).
- 2026-12-01 The water surface (`WaterSurface.pixelSize` = 1/60, the fish's pixel) is drawn in whole fish-pixels: level runs with upright steps, all three meshes (water, tint, white line); the simulation underneath is still smooth. 0 = the old smooth curve.
- 2026-12-01 User: music a bit louder again (every `gain=` in `AudioLoops.txt` x1.35, capped at 1), **Tubby's voice very much louder** (`DialogueVoice` whale volume 1, blip pushed with `punch()` in `Tools/make_audio.py`) and the main character's louder (0.7). `Voice/*.wav` were re-saved with the same push.
- 2026-12-01 The bird's time swipe is a **clock** now (user: "make the swipe a clock"): `Bird/TimeSkipView.cs` draws a pixel clock whose hands spin through a day, noon to noon, stopping at midnight, with a sun/moon on its face, while the sky goes dark and light again as a dither (stars, moon). The water-wave wipe is gone (`Tools` has nothing for it; the old file is in git history).
- 2026-12-01 Nets: trapped fish are drawn **in front of** their net (`NetTrap.AddTrappedFish`, order +2; behind the cords they were lost). The ending's net (`Nets/TrawlNet.cs`) is now an **industrial sheet over the whole screen** (floats along the head rope, chain of weights along the foot) that drops, then is gathered up from the foot and sides into the bag, hauled to a **ship** (`Nets/FishingShip.cs`: a stand-in drawn in code; drop a picture at `Resources/Nets/ship.png`, bow right, and it replaces it; crane tip is over the left end unless changed there). The ship steams off right before the hand-over to the bird stage.
- 2026-12-01 Rays are blue-tinted (`DepthFX.raysColor`, never pure white) and brighter in bird/whale/menu; Oceanus stage has none (black cinematic). Catalog pages (`CatalogPage.cs`): living things = tall card with a category tab, name below, text beside; others = tilted picture left, title/divider/text right; both end with an underlined "Learn more" (`Catalog.UrlFor`, NOAA sources, not Wikipedia). One-time cards `StoryCard` for the whale talk and the Oceanus dive (`whale.talk`, `oceanus.dive`). `WaterFX` has an underwater air plume after a fall into the water. A water-bubble restyle of all menus was tried and **reverted at the user's request**: UI keeps the navy/ink boxes.
- 2026-12-01 UI shapes: boxes and buttons have rounded pixel corners and a few small ring bubbles on their frame (UIKit.Box / Round / Decorate), colours unchanged. Danger red = UIKit.Danger (the health bar's red): outlines on trash, predators, sharks and nets, spiky coral glow, predator warning ring, tutorial flashes and the shark lunge marker (its dark outline is gone).
- 2026-12-01 Sounds from the ESM Ocean pack (`Tools/import_ocean_sfx.py`): the shark smashing trash/seaweed plays `smash_1..3` (Metal Tech Box 01/02, Huge Crate; ChaseShark.SmashThings, volume .45); the fish dash picks `fish_dash_1..3` (Creature Small Move 08 and 02, Water Small Dive), never the same twice. Picked by waveform, not by ear. Waves: `SurfaceLayers.shader` underwater layers now overlap, farthest on top, each with a pixel-stepped wobbly top edge instead of a ruler-straight slice boundary.
- 2026-12-01 Round of fixes: bird "COMBO LOST" popup gone (just OUCH); nets no longer red-outlined; placeholder ship only appears if `Resources/Nets/ship.png` exists; net gathers slower and eased (dropSeconds 4.4); `DashCooldownBar` is a pixel capsule (blue-ink outline, glassy fill); stage select has no numbers and is tighter; quest pointer aims straight at the object's centre and is a thin line; chase has a `ChaseShelterMarker` (coral icon, "CORAL IN n s", then "REACH THE CORAL"); the target coral has a blue outline (`ReefCoralGuide.UpdateRim`); painted corals now wear down, hide the fish, show a thin bar and die (`PaintedCoralLife`; dead = bleached, no [F], no marker; **a kind can run out in Endless**); coral/timer bars thinner; plume/bubbles reduced; waves under water are drawn smaller with distance and each layer is shifted/mirrored/stretched; rays light the floor (`raysFloorGlow`, uses the terrain mask); underwater distortion (`Resources/Shaders/OceanusDistortion.shader`, needs Renderer2D "Camera Sorting Layers Texture", now on; `DepthFX.waterDistortion`).
- 2026-12-01 **Bird to whale (new)**: the bird's clock swipes are off (`BirdStage.timeSkips=false`, the sea fills as you fly). On the bird's death the HP bar stays, the progress track (now just under the HP bar, still centred) fades with drifting sparks, the camera looks down, the main character's **spirit** (`Story/Spirit.cs`: golden flame, glow, sparks, point light) slips out of the bird and sinks, and a whale rises nose-first from below (`BirdStage.WhaleRises`, whale_low call), then a cut to the Whale scene. `Story/WhaleJourney.cs`: the dead bird lies on the whale's back at the surface with the spirit over it; four slow clock swipes (`TimeSkipView.showPlate=false`) each followed by a different scene (morning, golden evening, grey dusk, dawn); then the whale descends (water darkens, rays thin, global light dims, the spirit burns brighter and lights the whale); the spirit says "..." in a bubble that pops; then the dialogue. The fish-to-bird switch in `NetFinale` now shows the spirit leaving the fish and entering the bird. Underwater distortion strength cut to 0.0007. Spirit halo needs sorting order well below its body (order-30), or it draws over it.
- 2026-12-01 Whale part reworked: reuses the textured layered sea (WaterSurface + DepthFX surface plane), no bird on the whale (the spirit alone follows; it leads the dive), depth stops at a gentle 0.55, the spirit is a plain glowing circle and only shows closed eyes + plus mole after the main character wakes (first MC line). Music gains levelled up (see header of AudioLoops.txt for how to adjust); default music volume 0.8.
- 2026-12-01 **Bird-to-whale is now one continuous scene**: `Bird/BirdStageFarewell.cs` (BirdStage is `partial`) runs the whale rising, the whale carrying the spirit over the oiled sea (camera scrolls, the distance counts down; the dead bird stays where it fell), four slow clock swipes with different scenes, then the dive (the spirit leads; the old whale water and specks fade in; the whale settles into its talking pose) and a short cut into the Whale scene (`WhaleHandoff`). `WhaleStage` is the old scene again (gradient in the dark of the turtle's dive, drifting specks, rays), starts close on the whale and pulls back when Tubby introduces himself; the spirit sits ahead of the nose and says "..." (`SpiritSpeech`). The spirit is a small soft pixel circle with a stepped pixel glow; closed eyes are two dashes + the plus mole after the MC wakes. Dialogue choices are a short stack at the right (sliced art). Oceanus: HP bar top-left, boss bar at the bottom, word bank max 5 letters (3 / 4 / 5 for outer / middle / innermost knots), some knots tucked behind the front hair, turtle has a spirit-like glow and orange outline, her talk music starts as the screen goes dark, canister marker + pointer under "HOLD S TO DIVE". Bird: deeper sea and fish at all depths, no forced starvation. Waves bigger and bent so they repeat less; a few specks in every stage (marine snow turned on, thin). God-ray shadow mask is now looked up by world position (the can's ghost lighting was probably the mask upside down in the game view). NOT done: the hair-attack outline (could not tell what is wrong from the picture).
- 2026-12-01 Round 2 of bird/whale/Oceanus fixes (compiled, not run; the user tests by hand from now on, no probes): bird camera follows it down so it can't dive off screen; dizzy stars when no dives are left; thinner dive pips; bird sprites forced to Point filter (blur); more trash (shorter spawn intervals); the oil's look on the sea/screen clears gradually (`oilClear`) while the whale rises; farewell: whale slower (4.2), bigger (4.1) and low (back on the lower third), swipes are clock then a `BubbleWipe` with the camera jumping 90 units and a new pose under it; spirit clamped in frame, over the whale's back, smooth brighter glow (no stepped pixels), ahead-left of the choices in the talk; quest marker hidden during the whale talk and Oceanus talk (`CanisterGoal.Hidden`); dialogue choices narrower (500 px); Oceanus talk music keeps going until the fight music crossfades in; turtle sprite slightly green, yellowish-orange outline and smooth glow.
- 2026-12-01 Round 3 (compiled only; no probes from now on): the farewell's screen change is the original **fan wipe** in one black colour (`Bird/FanWipe.cs`, the old water-swipe's sweep) with the clock turning on the black, only two skips; whale and spirit never move between scenes (only the sea jumps 90 units and the light changes); whale back on the lower third, spirit always on top of its back (also in the talk: `WhaleHandoff.PoseOffY`), choices narrower; SKIP >> button for the whole ending; stage sounds fade; dialogue water is the turtle dive's blue, rays fainter; oil 20% more see-through; tips are "reminders" in a box sized to the text; Oceanus game over backdrop is the eyes-open frame of the first cutscene (`Resources/Oceanus/gameover_eyes.png`); a whale calls now and then over her talk music; the lashing hair uses her line colour with a thin outline and a smoother chain. Still unclear: which hair strands "do not work" beyond the lashing outline.
- 2026-12-01 Round 4 (compiled only): clock was on grey because the night sheet was never filled (hidden now); the fan wipe, clock and whale/spirit tick together every frame (no jump after the wipe; spirit shifted with the camera jump); disabled Depth Tint / Water Distortion / Oil Under Water overlays during the farewell (hard dark band over the whale); spirit smaller, brighter, on the `overlay` sorting layer (above the blue multiply); whale talk scene brighter (scene light kept, lighter water); choice boxes size to their words and sit just above the dialogue box; whale-to-turtle continuous handoff (`SpiritHandoff`, `WhaleStage.Ending`, `OceanusDescent` orb + `TurtleController.shapeAlpha`); turtle no longer swims to a start spot before the fight; trash tuck reverted (hid pieces); game over plays her eyes opening from 15 frames of the first cutscene (`Resources/Oceanus/eyes/*.jpg`, `GameOverMenu.FramePlayer`).
- 2026-12-01 Round 5: the hard dark band in the farewell dive was the layered sea's horizon (`Surface Plane`), hidden as the dive begins; the whale scene was black because the spirit's Light2D was the only light in a scene with none, so it now makes a Global Light 2D, and its water is the bright blue of the dive; "reminder" is "tip" again (box still sized to the text); oil more see-through (rows .6, sheet .72, under-water .35).
- 2026-12-01 Round 6: the hard dark band was the WaterFX strip ("Water Surface FX") laid over the farewell (found by switching overlays off in a test); it is switched off with the other overlays when the farewell starts. The spirit now clearly leaves the bird (starts inside it, a flash on the bird, a thread of light, a blue dusk dims the sea, dark-blue rim, grows as it rises); the spirit follow uses one steady rate and starts in its final place in the whale scene (no snap). The fan wipe IS the clock: hands whirl through one sweep over and one back, no black hold; clock recoloured as a porthole (aqua, foam, coral second hand). Quest marker only at the start of the dive (hidden in the whale scene and after half the dive). Dive is 15 s; the spirit stays a spirit until ~24 m, then becomes the turtle. Whale calls over her talk music: none at the start, every 18-28 s. Bird game over bug: the 5 s music fade now only runs for the story ending (it was still fading when the retry started its music).
- 2026-12-01 Round 7: **the dark band** was the layered sea plane: `DepthFX` switches its GameObject back on every frame, so `SetActive(false)` never held; it is now switched off through its renderers (`KillRenderers`, also Depth Tint, the Depth quad, Oil Sheet, Sea Life boats/litter; a probe that toggled every renderer found it, and a later probe showed it gone). Bird hunger gets worse the longer it goes without a fish (up to 4x after 60 s: afk dies faster); all fish are smaller than the bird (0.55 / 0.75 / 0.95 / 1.2 wide, same food values); fish and trash fade out when the bird's story ending starts; "TIP:" with a colon; the BETA menu link is gone; the boss bar's white specks and dashes are small waves, still faint; the last knot's word is always ATONE.
- 2026-12-01 Round 8: the pale rectangle in the farewell was the oil's "clean" cells (white at 35%): they now fade with the oil clearing and are switched off once clear; bird combo is a 6 s time window that runs on across dives (the CHAIN popup shows when it runs out); MC's dialogue name plate is orange (runtime recolour, textures set readable), the chosen answer's outline turns yellowish orange; a predator's bite bursts the bubble the turtle is caught in.

## Round: skulls, dusk, dialogue size (latest)
- TideGauge: animal-specific skulls (fish bone, bird beak, turtle) via SkullOf(owner).
- Bird farewell: whale now Default/25 (under the blue tint, 30); dusk tint fades in over ~9 s to alpha 0.26.
- DialogueUI: box/name plate drawn at 4 px per art pixel (was 5), body font 26; Say() chunks long text into boxes that fit (sentence-first); Choose() sorts answers by length, longest at the bottom (result mapped back).
- WhaleHandoff.PoseOffY -1.9 -> -1.3 (whale higher, eyes clear of the box); whale-scene spirit sits a quarter of the screen height further right.

## Round: seamless scene changes
- New `Assets/SceneHold.cs`: photographs the last frame, keeps it on a DontDestroyOnLoad overlay across LoadScene, melts it away (0.3 s wait + 1 s) over the new scene. Used bird->whale (replaces the black cut) and whale->Oceanus.
- Whale scene: seamless start has no black fade; its spirit glow 1.5 matches the bird's ending. Oceanus orb: glow 1.5, Awaken(false) (face, no flash) to match the whale scene's spirit.
- Whale scene: spirit rides the whale's back until Tubby introduces himself, then floats to 80%/26% of the screen; whale PoseOffX -1.0 (shared with the bird farewell).
