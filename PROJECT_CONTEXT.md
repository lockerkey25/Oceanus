# Oceanus: project context for a new assistant

Read this first. It covers what the game is, how the code is organised, the decisions already made, how the user likes to work, what is untested, and what is left to do. It was written by the previous assistant (Kiro) at hand-off. Where it says "untested", nobody has run it in Unity.

---

## 0. LOCKED: decided by the user, do not change or "fix"

These were asked for directly by the user, sometimes more than once after they were undone. Do not change them, add a setting that overrides them by default, or reintroduce the old behaviour. If a playtest seems to argue against one, ask the user first.

**Shark chase**
- **Touching the shark = 100% damage.** Swimming into its body, snout or shut mouth (anything but the OPEN jaws; no "snout counts as a bite" rule) (`ChaseShark.Touched` → `ChaseDirector.OnTouchedShark`, `touchDamageFraction` 1). `touchCappedAtBite` must stay **off**.
- **Exception (user, 2026-12-03): a touch within 1 s after the shark bites costs 50, not 100%** (the player dodged the bite and bumped the closing jaws; `ChaseDirector.touchAfterBiteWindow` 1, `ChaseShark.LastBiteTime` set when the jaws snap at the end of a lunge or on the fish). Outside that second, touch stays 100%.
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

**Oceanus fight**
- **Untangle words: 3 / 4 / 5 letters** (user decision 2026-12-03, replaces the earlier "any word of 4+"): outermost knot 3, middle 4, innermost 5, nothing longer; the last knot is always ATONE (`OceanusPhase1.PickWord`, `openLengthFrom` 99, `Resources/Oceanus/untangle_words.txt`). No near-duplicate words (plural / +y pairs) in the list.

**Main menu**
- **Continue + stage select:** a first-time player sees START GAME (intro, then the chase). Once they have been into the story, START GAME becomes CONTINUE (back to the last story stage loaded, saved by `SceneFlow` on every story scene load; the stage is shown beside it, e.g. "STAGE 2 - CORAL REEF", and under the title in the canister menu). Once stage 1 is completed a STAGE SELECT option is added under it (copied from the START button at runtime by `MainMenu.EnsureStoryOptions`), opening the SELECT STAGE map (`EndlessMenu.storyMode`): stage 1 always open, each later stage once the one before it is completed. `MainMenu.continueOption` off = the old START GAME that opened the stage select.

**Canister main menu**
- The highlight box is sized from the letters' measured on-screen position (`CanisterMenu`, `measA0`/`measA1`); it was too short on first entry. Keep the measurement.

---

- **Small reef fish (user, 2026-12-06):** the four small fish from `Untitled15` (yellow, striped, red, orange) are 2-frame swim animations (`Resources/Prey/prey_<kind>_0/_1`, PPU 60, facing right) and appear as prey in BOTH the Reef (`SmallFish.AddReefTemplates`, called from `EcosystemKeeper.Awake`) and the bird stage (4 extra entries in `BirdStage.DefaultSpecies`, `facesRight = true`). Do not remove them from either stage. They are also in both menus (user): the canister menu's aquarium (`MenuAquarium.smallFishCount`, 6 extra) and the classic main menu (one of each spawned in `EcosystemKeeper.Awake`). All wag at 2.5 fps. Striped, red and orange are drawn 50% larger than their pixel size (user; `SmallFish.Scale`, bird widths 1.05/0.68/0.6).

- **The bird is a gannet (user, 2026-12-06):** `Resources/Dialogue/bird_spirit.txt` calls it a Gannet (was Pelican), pun "Gannet do that (gonna do that)". Don't change it back to pelican.

- **Shiny (pullable) knots stand out more (user, 2026-12-06):** open knots glint about once a second with a bigger rotating glint, a smaller second glint in between, and the piece swells 10% with each glint (`OceanusPhase1.PlaceKnots`, `Knot.glint2`). Still no halo or rings. Don't tone it back down.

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
- **Intro:** `IntroCutscene` plays three clips from `Assets/StreamingAssets/Video/` (all **H.264 + AAC**; HEVC often fails on Windows) under cinematic bars that slide in once and stay: `first_section.mp4` (~26.7 s) -> a quiet "A few years later..." card (muted `TimeSkipView` with `quiet`, no sound) -> `mc_sleep.mp4` (stopped 2 frames early: its last picture is black) -> hard cut to `spirit_curse.mp4`, which plays with its sound while the Spirit speaks (stopped 2 frames early, black last picture) (`Resources/Dialogue/spirit.txt`) -> bubble wipe into the chase (popped by `TitleCardSequence`'s scene hook). A SKIP button is the only way to skip. If no video plays it types fallback lines. Marks the intro seen, then loads the chase. Web builds are handled (URL, not `File.Exists`).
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

- 2026-12-06 Small reef fish: split from `Untitled15` into 4 two-frame swims (`Resources/Prey/`), new `SmallFish.cs` + `SpriteFlipbook.cs`; Reef prey templates gain them (`EcosystemKeeper.Awake`, not in main menus); bird stage gets 4 new species, sprite paths with a `/` load as-is and `<path>_0.._n` load as an animation, `Species.facesRight` flips them, `Fish.kind` drives the tail wag in `MoveFish`. Wag speed 2.5 fps (user).

- 2026-12-06 Small reef fish added to the menus: `MenuAquarium` (6 extra swimmers, right-facing, 2-frame wag swaps the body normal too; tiny art uses 1 texture pixel per art pixel and 4x-size normals) and the classic `MainMenu` (templates plus one of each spawned in `EcosystemKeeper.Awake`).

- 2026-12-06 Striped, red and orange small fish 50% larger in the Reef, bird stage and both menus (`SmallFish.Scale`).

- 2026-12-06 Bird-stage spirit dialogue: Pelican -> Gannet, description and pun line rewritten (`bird_spirit.txt`).

- 2026-12-06 Oceanus phase 1: pullable knots more noticeable (glint every ~1.1 s instead of ~1.7 s, up to 1.8x size instead of 1.1x, second glint, 10% swell; `OceanusPhase1`).

- 2026-12-06 Water surface flashing lines (Reef + bird stage, user report): `WaterSurface.BuildBody` now measures each column's texture U from the tile edge it just placed instead of a separate `Floor`, so float rounding can't put a column on the wrong tile (that squeezed a whole tile into a sliver for a frame). Backup `~/WaterSurface.cs.bak_seam`. Awaiting the user's confirmation that the flashing is gone.

- 2026-12-06 Floating painted corals (web build only, user screenshots): the map tiles (rock/decor/back) were not drawn in places while `PaintedCoralLife`'s over-the-fish copies were, so corals hung in open water. Stopgap: the copies (Coral Front, bleach overlay) now hide whenever their decor tile or the rock tile beside it is not visible (`Renderer.isVisible`). Root cause of the missing map in WebGL NOT found yet (suspects: browser texture memory for the 12 big ReefMaze tiles, a custom shader failing in WebGL, 2D-light limits); waiting for the browser console output from the user. Backup `~/PaintedCoralLife.cs.bak_hide`.

- 2026-12-06 Catalog/achievement toast grows with its words (`CatalogUI.StartToast`: width = max(660, 140 + text + 36), picture/starfish and text re-placed from the left edge); "Did you really learn your lesson?" ran past the box (user screenshot).

## Whale scene (after the bird)
- Scene `Whale` (camera + light only); `Assets/Story/WhaleStage.cs` builds it. Flow: bird story ending -> Whale -> Oceanus -> ending A/B by karma -> main menu.
- Dialogue text, choices, karma (`++`) and branches live in `Assets/Resources/Dialogue/whale.txt` (format at the top of the file). Lines marked `[placeholder: ...]` still need writing.
- Box art: `Resources/Dialogue/` (drawn at 1/5 size). Whale art: `Resources/Whale/whale.png`.
- Ending (`Assets/Story/StoryEndings.cs`): total `Karma.Value` >= `goodEndingKarma` (6; fish freed from nets count too) = ending A. Saved in PlayerPrefs `Oceanus.Ending`. CONTINUE keeps karma; stage select / START GAME reset it.
- Test: `Oceanus > Play > Whale (dialogue)`.

## Oceanus phase (after the whale)
- Scene `Oceanus` (camera + light only); `Assets/Story/OceanusStage.cs` builds it: she emerges from the dark, two frames alternate, SPACE goes to the ending.
- Art: `Resources/Oceanus/oceanus_0/1.png` (+ `_n` normal maps), exported from the user's `Untitled_Artwork.psd` (the two top groups; hidden background left out). The normal maps were generated per PSD layer from the drawn lines.
- The teammate's `bossfightph1` scene and `Assets/boss` were left alone here (moved to the Trash on 2026-12-05, see the eighth round).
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
- 2026-12-02 Reef ending fix: the fish is held the moment the net finale triggers (`NetFinale.InTheSea`, local `Catch()` before the drop). Before, it kept swimming for the first 40% of the drop, so the bag chased it and then yanked it up.
- 2026-12-02 Reef ending: the net starts gathering the moment the sheet lands and eases out into the bag (`NetFinale.InTheSea`, was a double ease-in that sat still for about a second: read as a lag).
- 2026-12-02 Reef ending, real cause of the net bug: the drop curve (`fall`) was not clamped, so after landing the sheet rose back off screen, leaving the fish, and the bag popped in afterwards. Clamped (`NetFinale.InTheSea`).
- 2026-12-02 Canister menu: the god rays are drawn behind the can (`DepthFX.raysSortingLayer` / `raysOrder`, set by `CanisterMenu` to the can layer, order -2); on the front layer they striped the can with vertical light lines. Other scenes unchanged.
- 2026-12-02 Canister menu can: the crisp sheen line and the narrow highlight band down the can are gone (they read as vertical lines); a soft wide sheen instead (`CanisterMenu.sheenStrength` 0.08).
- 2026-12-02 Reef ending: companion fish dropped from the burst net go sideways and down, and a freed fish swimming off never leaves the water (heads down near the surface) (`TrappedFish.DropFollowers`, `Swim`). Before, ones thrown upward swam into the sky as the seabird dived.
- 2026-12-02 Freed companion fish draw on the player's sorting layer, one order behind the player (`TrappedFish.Free`); they kept the net's order and showed in front of the shelter corals.
- 2026-12-02 Shark touch back to 100%: a "snout counts as a bite" rule (`ChaseShark.snoutLength`) had made most collisions cost 50; removed, only the open jaws bite (section 0).

## Round: credits, options controls, reef ease, markers (2026-12-02)
- Pulled the team's changes in Unity Version Control (cs:140 -> cs:144); local work kept.
- New `Assets/Credits.cs`: documentary-style credits from the team's "Oceanus: Credits" PDF (7 cards, black background, white text, photos on one side swapping sides each card, Ken-Burns drift, ESC/ENTER skips). Photos are JPEG `.bytes` in `Resources/Credits` (read with LoadImage, so no texture-import squashing). Plays in `StoryEndings.Play` between the ending text and TO BE CONTINUED. Dev: Oceanus > Play > The Credits (ending roll).
- Options panel: a read-only CONTROLS card on the right of the panel (`OptionsMenu.BuildControls`); keys cannot be changed. `UIKit.ShapeSprite` is now public.
- Reef easier (Reef.unity values): predators bite 0.6 -> 0.4 of health, cooldown 3.5 -> 4.5, notice radius 3.2 -> 2.6, chase speed 1.65 -> 1.4; hunger decay 5 per 6.5 s -> 4 per 7.5 s, first-bite grace 6 -> 10 s; trash caps 50 -> 34 (interval 0.5 -> 0.8) and 30 -> 22 (interval 5 -> 7).
- Coral F markers restyled: navy speech bubble with a tail pointing at the coral, rim in the marker colour, glint (`ReefCoralGuide.MakeMarkerSprites`).
- Microplastic dot recoloured pink with a darker rim and a glint so it is not mistaken for marine snow (original in `Tools/originals/microplastic_dot_original.png`).

## Round: karma only for survived runs, gentler chase restart
- `Karma.cs` rewritten: karma is kept per stage ("Reef", "Whale", "Oceanus"). What a stage earns while played is provisional; `Karma.Commit(stage)` (reef: both NetFinale endings; whale: `WhaleStage.Ending`; Oceanus: `StoryEndings.Play`) replaces that stage's saved karma. Dying or leaving drops the provisional karma (`BeginAttempt` on each new play, `DiscardPending` on menu/other scenes), so saved karma stays until a new survived play overwrites it. Endless never counts. `SceneFlow.StartStoryAt` no longer wipes karma; only `StartGame` does. Oceanus begins its attempt only on the first arrival (the words are not replayed on a retry in the fight).
- Shark chase retry (`ChaseDirector.gentleRestart`): after a death the chase starts over a little gentler: 3 s more calm before the first lunge, difficulty climbs at 0.8x, ease-in lasts 1.3x as long.

## Round: game over art, credits finale
- Game over screen (`GameOverMenu.ApplyDeathLayout`, runs for scene-built and code-built menus): the team's `death_screen.psd` (saved as `Resources/UI/death_mc.png`) is a centred stack: GAME OVER at the top, the dead MC under it (his rising ghost is drawn behind the title so it can overlap it), the options in a column under him. If the picture is missing the old layout is kept. No dev toggle.
- Credits play after the Oceanus ending (the whole game's end; `StoryEndings.Play`), not after the bird. Dev: Oceanus > Play > The Credits (ending roll) is a one-shot launch (it uses the bird scene only as a host, plays the credits, returns to the main menu; `SceneFlow.TakeDevCredits`). The old "Bird Stage: Die Straight Away" shortcut and the credits toggle were removed from Test Shortcuts. The last card is now the main-menu OCEANUS logo (Jersey 10, ink outline, shadow), THANK YOU FOR PLAYING and a closing line.
- Credits restyle (compiled only): plain end-card look like a film based on a true story: one plain opening line, then per card a single plain title line ("BIRD  /  Oil spillage"), the body, a small source line; no rule line, no big Jersey titles, no photo backing box. Animation unchanged. The dev launch (Oceanus > Play > The Credits) froze nothing before, so the live bird scene behind the black screen got hurt and died (death sounds under the credits); `BirdStage.DevCreditsRoll` now freezes time, disables the stage and mutes its loops. Credits music is `Music/credits` if present, else `whale_theme`.
- Endings catalog (compiled only): the main-menu CATALOG screen has two tabs, CATALOG | ENDINGS (A/D, Left/Right, Tab or click the names). ENDINGS lists `StoryEndings.Endings` (A = enough karma, B = not enough): reached ones show name, how it is reached, its text and the karma it was reached with; others show ???. `StoryEndings.Play` saves `Oceanus.EndingReached.<i>` / `Oceanus.EndingKarma.<i>`; Unlock Everything shows them all; Reset Story Progress clears them. To add an ending: add an `EndingInfo` to `StoryEndings.Endings` and set its flag where it is played.
- Catalog restructure (2026-12): pages may carry a gallery; a page with `CatalogEntry.parent` set is not listed but is one picture in its parent's gallery (`Catalog.GalleryOf`; Microplastics in Ocean Trash, Fishing Nets in Industrial Fishing; no folders in the list) and may carry its own gallery (`CatalogEntry.gallery`, `CatalogItem`: Predators = tuna/shark/lionfish/reef shark, Coral Reef = 9 types, Endings = A/B locked until reached via `unlock: ending:N`), flipped with < > / A D (`CatalogPage.Step`). New pages: Hunger, Oil Spills, Industrial Fishing (+ Fishing Nets), Diving Birds, Whales, Deep-Sea Pollution, Endings; oil and fishing have no picture yet (the page then uses the full width; set `icon` in `Resources/CatalogDatabase.asset`). The asset was regenerated by a script; edit it in the Inspector from now on. Discovery hooks: tutorial cards (net, hunger via the toast; bird/oil/trash/whale/deep sea/endings quietly with `Catalog.Discover(id, null, true)`). The ENDINGS tab idea was dropped; `StoryEndings` only saves which endings were reached. BACK buttons removed from the Catalog, Stage Select/Endless and Options (the X and Esc close).
- Options (2026-12): `OptionsMenu` builds its own panel (Box style like the Catalog) for the main menu and pause alike; the scene-built one is switched off. Rows: MUSIC, SOUND FX, MUSIC VOL, SFX VOL, CONTROLS; CONTROLS opens a read-only keys page, Genshin style (action left, each key in its own box on the right); Esc / X goes back to the options first.
- Game over (2026-12): GAME OVER on the left; on the right the dead MC, the options, and the tip box (`GameTips.Show(..., at)` wraps in a 780-wide box) so the letterbox bars no longer cover anything.
- Catalog list scrolls (mouse wheel, or W/S follows the selection; a thin scrollbar shows when there are more pages than fit). Coral Reef gallery is now the six corals the player really meets in the Reef (the `ReefCoralGuide` kinds: staghorn, red, pillar, brain, tube sponge, sea fan): pictures cropped from the Reef decor art into `Resources/Catalog/coral_*.bytes` (`CatalogItem.pictureFile`), each ??? until read with F in the Reef (`unlock: coral:<key>`, `ReefCoralGuide.IsKindRead`). The nine unused art files in `Assets/Corals/` are no longer in the catalog.

## Round: 2026-12-02 small fixes (compile-checked only)
- Chase shelter marker reads "CORAL IN n m" (metres: `ChaseDirector.ShelterMetres` = seconds left x current scroll speed), not seconds.
- Farewell on the whale (bird stage end): one time skip (night), not two (`BirdStageFarewell.looks`).
- Dialogue choices now keep the script's order (`DialogueUI.Choose` no longer sorts by length); `whale.txt` was reordered to the old look, and "I'm sorry." is the second choice of the "You wronged her" question.
- Lionfish art (`Resources/Oceanus/lionfish_0..2.png`) replaced from `Untitled16_20261128211058.psd` (translucent fins; old frames in `Tools/originals/lionfish_N_original.png`). The Oceanus fight now spawns a random predator from the sides: lionfish or tuna (`Resources/Oceanus/tuna_0.png`, from `npcfish2.png`); a tuna hit uses the `boss.lionfish` tip.
- Coral "F" marker is the original round bubble again (no navy fill / tail / glint).
- Dash bar under the fish is a plain outlined rectangle with a flat fill (no capsule corners, no glassy rows).
- Hiding: predators also lose sight of a fish with a hiding coral between them (`ShelterZones.Blocks`, needed for painted corals, which have no colliders), and a painted coral is drawn over the fish (`PaintedCoralLife.front`, "shelter" layer) until it dies.
- Game over in the Oceanus fight keeps the original centred screen (no MC sprite, default tip place): `GameOverMenu.ApplyDeathLayout` returns early in the Oceanus scene.
- Stage select / Endless (`EndlessMenu`): panel 1400x500 (was 1760x620), boxes 270x120 with 310 spacing, no sub-text (CLEAR/PLAY/LOCKED/BEST) under the names; one menu serves both.
- Turtle stroke plays back and forth (0 1 2 3 2 1) so the arms rise and fall instead of snapping back (`TurtleController`).
- Stage select / Endless: a status line floats under the panel (`EndlessMenu.BuildTagline/AnimateTagline`): big white pixel text with an ink shadow saying CLEARED / NOT CLEARED (LOCKED, COMING SOON otherwise), diamonds and growing rules each side, pops in on every selection change and bobs gently. (The invented taglines were rejected.)

- Catalog page text always fits: `CatalogPage.LayoutText` steps the font 18 to 12 (and the line spacing down) until the words fit the page, so long gallery texts (corals) no longer run past the panel.
- Dash/stamina bar (`DashCooldownBar`): every bar is 0.7x as wide and 0.6x as thick (`sizeScale`, applied over the scene's Size), half see-through (`barOpacity` 0.5), and drawn on the fish's own sorting layer one order above it.
- Bird stage items get the item outlines too (`ItemOutlines` now also loads in Overfishing; `ItemOutlines.Track(go, colour, fade)`): green on fish, red (UIKit.Danger) on trash, at 0.55 of the Reef's opacity (`BirdStage.BirdOutlineFade`).
- Reef quest text: "Read a coral (F)" is now just "Coral" (`Resources/Quests.txt`); the Controls page keeps "READ A CORAL".
- Light glow on the rock (`DepthFX.occluderSprites`): the god-ray shadows and the floor glow used the invisible "Rock Collider" shapes, which never matched the painted rock, so the glow floated off it. They now use the painted rock sprites (`ReefMaze_Rock_*`, cut out by their alpha, like the menu's can); the collider shapes are only a fallback when none of those sprites exists. Compile-checked only.

## Round: 2026-12-02 Oceanus finale (compile-checked only, not run in Unity, nothing committed)
- Oceanus "phase 2" is scrapped (`PhaseTwoPlaceholder` removed). After the last ATONE trash (`OceanusPhase1.Run` ends on the "HER HAIR IS FREE" banner) `OceanusStage.Finale(turtle, retry)` runs `Boss/OceanusFinale.Play`: a cutscene plus a SPACE quick-time event at the canister, then the turtle turns back into the spirit and the eyes close in; it ends on black and hands over to `StoryEndings.Play` (the real final cutscene is still to come from the user).
- Flow (`OceanusFinale.Run`): transition from the fight (turtle sinks, light drains, black) -> `OceanusStage.ClearFight` -> deep-sea scene built from the `phase_2.psd` art -> art fades up -> group C (the top hair bundle) flows in right to left (`flowIn`) -> turtle swims to the wait spot (2.0, -2.3) -> the single top hair layer (`hair.png`) retreats to the bottom right (`HairWarp`) revealing the canister -> `Qte`: sigil glow on the canister, SPACE key box, "DASH INTO IT" label, timer bar and closing ring over `qteSeconds` (6) -> hit = `Strike` (`TurtleController.ForceDash`, flash, shake, particles, canister gone) -> `Culmination` (turtle drifts out, turtle -> spirit reverse of the dive over 3.6 s, camera zooms to the eye `EyePx`, eyes frames played backwards `Resources/Oceanus/eyes/eyes_14..00`, fade to black).
- Miss = game over (`turtle.Health.Damage(Max*4, "Canister")`) with the eyes-closed still (`GameOverMenu.CreateRuntime(..., stillBackdrop: true)`, no frame player); `OceanusStage.finaleRetry` makes TRY AGAIN reload straight into the QTE (`Finale(null, true)`: hair already gone, turtle at the wait spot, 1.3 s fade in). `finaleRetry` is reset in the stage hook and on the main menu load. Tip `boss.canister` (`GameTips`, `Resources/Tips.txt`).
- Rendering: mesh "Live2D-like" sheets (`Sheet.Warp` gives per-vertex offset/alpha; sway per group, face group D sways least; `Sprites/Default` vertex colours; MeshRenderer sorting orders). Sheet size is 640x360 px, `CanisterPx` (598.5, 287), `HairTopLeft` (204, 161). All positions/timings are first guesses to tune by eye.
- Art: `Resources/Oceanus/finale/{a,b}_{B,C,D,E}.png` (the two PSD frames, folders A/B; layer groups B-E), `hair.png`, `canister.png`. Exported with `Tools/finale_psd/export.py` + `psdread.py` (hand-written PSD reader; psd_tools is not installed). Source PSD is `~/Downloads/phase_2.psd`.
- Dev menu: Oceanus > Play > The Finale (canister QTE) (`SceneFlow.DevFinaleKey/TakeDevFinale`, `OceanusDevToggles`, priority 118).
- Note: the editor-assembly check reads Unity's `Library/ScriptAssemblies/Assembly-CSharp.dll`, so until Unity recompiles it reports `SceneFlow does not contain DevFinaleKey` (false positive; the runtime build is 0 errors).
- Fix (after the first run showed a halftone "cloud"): the finale export dropped each PSD folder's bottom layer and ignored clipping masks. `Tools/finale_psd/export.py` now takes the folders from the PSD's section markers and composites clipping groups (checked against the PSD's own flattened image: all layers composited match it). The art is pinned to the screen's right edge (`OceanusFinale.shiftX`), so narrower windows crop the far end of her hair, not her face or the canister.
- Cinematic pass (compiled only): `OceanusFinale` owns the camera (`viewFocus`/`viewZoom`/`punch`, `MoveView`, clamped inside the picture) with black bars and a vignette (`BuildCinema`/`ShowCinema`, canvas 150, under the game over menu). QTE pushes in on turtle + canister; the canister beats like a heart (faster with `urgency`) with a cyan edge, light wash and ripples; sigil, rings, halo and shock rings all draw BEHIND it. Dash: coil, leap with after-images and speed lines, slow-down, snap, white hit, recoil, crack, burst. `TurtleController.ForceDash` is replaced by `Puppet`/`Release` and `unbounded` (no clamping to the zoomed view). The ending no longer uses the drawn eyes frames (too dark): it zooms to her eye in the on-screen art and a warm light spreads, then fades (the game over still uses the eyes-closed still).
- Dev menu: Oceanus > Play > The Last ATONE (into the finale) (`SceneFlow.DevLastKnotKey`, `OceanusPhase1.lastPieceOnly`): one piece left beside the turtle, no intro, no hazards.
- Finale opening: PSD group B (a rough back-fill) belongs to the top bundle and now flows in with group C (it showed as stray blobs on its own). Trash remnants (pieces and torn scraps of `Resources/Oceanus/trash_0..3`, plus bubbles) shake out of her hair as the bundle sweeps in (`ShedTrash`). No sound for it yet: candidates from `/Volumes/KESU/Oceanus Assets/ESM - Ocean Game` are waiting for the user to listen and choose.

## Round: 2026-12-02 finale sound and the last word (compile-checked only)
- The last ATONE no longer plays a fanfare or the "HER HAIR IS FREE" banner: music cuts, one impact frame (ATONE black on white, `impactSeconds` 0.22), hard black, `darkSeconds` 2.5 (+ `blackSeconds`) of darkness, then the finale. The old sinking transition is gone.
- Finale sounds (user-chosen): `SFX/trash_loose.wav` (ESM Movement_Water_Flowing_Crates) as the trash shakes out; `SFX/canister_break.wav` (ESM Creature_Big_Vocalization_05) and `SFX/underwater_explosion.mp3` (Pixabay, daviddumaisaudio-large-underwater-explosion-190270) when the canister bursts (replacing coral_break/level_clear there).
- Oceanus now has a dialogue voice: `Voice/oceanus_0.wav` (0.19 s cut at 2.40 s of ESM Creature_Big_Vocalization_08) and a slow style in `DialogueVoice` (17 chars/s, longer rests).
- The whale-farewell music (`Music/whale_journey`) was boosted about +11 dB in the file (now a .wav; original in `Tools/originals/whale_journey_original.mp3`).
- Revision (user: voice jarring; impact frames where ATONE was typed; calls in the dark): `Voice/oceanus_0..2.wav` are now 0.13 s soft low-passed murmurs cut around 2.46-2.70 s of the same call, style 23 chars/s, volume 0.6. The finale's impact is three frames (black/white inverted, growing, burst lines) at `OceanusPhase1.LastWordSpot`; in the dark `SFX/oceanus_dark_call.wav` (Creature_Big_Vocalization_08, whole) and `SFX/dark_whale_high.wav` (user's `Downloads/whale_high.mp3`, +8 dB) play together; `darkSeconds` 3.4.
- Oceanus fight HUD: the controls hint moved to the top right (it ran over her bar), and the bar's tab reads just OCEANUS (no phase count). Oceanus's voice is now cut set B (1.70-1.94 s of the same call), the user's pick.

## Round: 2026-12-02 finale polish and F to untangle (compile-checked only)
- The turtle is on screen as the finale scene appears (starts at (-3.4,-1.7), paddles in).
- Loose trash now starts inside the top bundle, between its layers: the sheets' sorting orders are spaced (g*10), pieces sit at 5 / 15; canister group moved to 38-41, covering hair 47, effects 44-65 (the turtle is 55).
- Impact on ATONE: the typed keys jump out on a pale flash (`impactSeconds` 0.22), the screen goes the game's deep blue (`OceanusFinale.Dark`, also the darkness and the scene fade-in, no longer black), keys turn teal and glow and hang for `impactHold` 0.9 s, then sink away. Replaces the three black/white cuts.
- Untangling starts with F (was E; Enter still works): hint, key prompt, how-to card. `CatalogUI.ClaimF` keeps a catalogue note's "F to read" from opening while the prompt or typing is up.

## Round: 2026-12-02 tuna swim and the finale spirit (compile-checked only)
- The boss-fight tuna has five swim frames (`Resources/Oceanus/tuna_0..4.png`, rebuilt from `Assets/npcfish2.png` on its pixel grid by `Tools/tuna_frames.py`; the tail half beats up and down). The art now faces right like the lionfish (it was swimming backwards), the fish tilts along its path (`OceanusHazards.Point`), and its hit line follows the tilt. The old single frame is in `Tools/originals/tuna_0_original.png`.
- The spirit in the finale's last scene is drawn bigger with a solid ball and a one-pixel ink-blue line (`Spirit.Define` / `DefinedSprite`), so the face reads over her bright picture; glow and sparks unchanged. Other scenes' spirit unchanged.

## Round: 2026-12-02 canister miss, red canister, falling trash (compile-checked only)
- A missed quick time event deals no damage: `GameOverMenu.OpenNow` opens the game over at once. With karma at the good ending's level, the first miss of a story says "You worked so hard for this." (`[boss.canister.worked]` in Tips.txt; reset by `Karma.ResetRun`), then the usual canister tip.
- Canister: red outline and glow (`UIKit.Danger`); three plain rings light widest first, then it thumps, repeating; faint ticks, dashes and diamond sit inside the haze. The closing countdown ring is gone (the timer bar remains). Cause of the old "sometimes" glow was not confirmed: rings and haze shared sorting order 38; they now have fixed orders (textures 35, rings 36, haze 37).
- Falling trash is whole pieces only: meshes that ripple and swing as they sink, with a grime puff, flecks and bubbles. The finale also switches on the screen water distortion (the Oceanus scene did not have it; strength 0.0014, obeys the water effects toggle).
- The turtle now enters high up by her hair.

## Round: 2026-12-02 impact frames, light shafts, spirit face (compile-checked only)
- ATONE impact is three two-colour frames (deep blue, white, deep blue), `impactSeconds` 0.13 each, the word the same size and place in all three, a new burst of speed lines on each, clear of the word; the last holds `impactHold` 0.55 s. No glow in the impact (replaces the teal glowing keys).
- The finale's light shafts are a shader (`Resources/Shaders/OceanusFinaleRays.shader`): soft, streaked, dithered on the picture's pixel grid, much fainter. Replaces five flat tilted rectangles. Not yet seen in Unity.
- Finale spirit: user still saw a blob. `Spirit.Define("overlay")` now puts the face on the top layer so its own glow cannot cover it (suspected, not confirmed, cause); bigger (2 to 1.5).
- QTE label reads DASH.

## Round: 2026-12-02 round particles (compile-checked only)
- The rising specks in the cutscenes are round (`Spirit.DotSprite`) instead of squares: the Oceanus stage's motes, the dive's snow, the whale scene's drift, and the finale's bursts, flecks and spirit sparks. The user loves the new light streaks.

## Round: 2026-12-02 one consistent spirit (compile-checked only)
- The spirit is the same everywhere: the soft ball (face after he wakes), no outline or daylight rim, and a faint four-pointed star glow (`Spirit.StarSprite`, also in the reef's net finale). The turtle's own round glow is unchanged.
- The blob's cause: glow and face on one sorting layer, where the glow came out on top. `Spirit.Build` now always puts them on neighbouring layers. (Replaces `Define` and the outlined ball.)
- The whale scene has the finale's streaked light shafts (`OceanusFinale.LightShafts`) in place of DepthFX god rays. Square specks in the bird's farewell dive are round too.

## Spirit twinkles, start spot, bubble dots (2026-12-02)
- Spirit: round smooth glow again, plus faint animated pixel "+" twinkles (Spirit.PlusSprites, also on the NetFinale UI spirit).
- Spirit.cs uses a separate material for glow / ball / twinkles. One shared material let them be drawn with each
  other's texture: the earlier "blob" and the twinkles showing as tiny faces (inferred from screenshots).
- Whale start spot is WhaleHandoff.SpiritRest (more right, lower, bubble stays in frame); used by ending and talk.
- SpiritSpeech draws the three dots as squares centred in the bubble.
- Follow-up: the spirit has BOTH the round halo and the big faint four-pointed star (Spirit.StarSprite), with only a few
  small "+" twinkles. The dive music now holds until 94% of the dive (was 74%) before Oceanus's talk track takes over.

## Whale talk travel, exit and dive look (2026-12-02)
- The spirit stays at WhaleHandoff.SpiritRest for the whole talk (no more floating to face the whale).
- Whale scene reads as travelling: whale heaves/pitches, specks stream back (near ones fast, drawn out), light
  shafts slide past (_Shift on OceanusFinaleRays), all surging while the "ground" shakes.
- Exit: spirit curves round the nose to the right and down, then the whale lifts away. SpiritHandoff.At carries its
  screen spot into the dive, where the turtle starts there (not at the top).
- Dive: light shafts + caustics like the whale scene (fade out by 85% down); rock walls fade in over ~3 s.
- The big star breathes, rocks and glints (Spirit.StarPose). Karma popup: small, right, above the choices.

## Water texture, credits music, one skip button (2026-12-02)
- Caustics shader (all scenes, Reef included): bent by noise and patchy so its 2.9-unit repeat no longer shows;
  _Drift slides it (back past the whale, up past the dive). Shafts: _Vary=1 in whale and dive (finale unchanged).
- Credits music: Resources/Music/credits.wav = first 180 s of the user's "12 Hours of Stunning Aquarium Relax
  Music" download (third-party video audio: licence not checked; the user said "for now").
- Assets/SkipButton.cs is the only skip control (intro, title card, bird farewell, credits). Click only.

## Spirit scale and the YOU ball (2026-12-02)
- Spirit.OnWhale = 0.6: the spirit beside the whale (bird ending, journey, talk). The dive starts at the same screen
  size and swells to 2 (ball as tall as the turtle, same as the finale's turtle-to-spirit) before it turns.
- DialogueUI: the spirit's face ball hangs under the "YOU" plate (whale and Oceanus talks); MC's text wraps short of it.
- The YOU-plate ball is Spirit.PortraitSprite: solid, blue ink ring, no glow (the only place drawn that way).
- Latest: the exit path goes round the nose, down, and ENDS AT THE MIDDLE; the dive starts there. The spirit no longer swells in the dive: it turns into the turtle at its small size (the finale's turtle-to-spirit is still size 2 -> 1.5).
- Finale turtle-to-spirit is now small too (Spirit.OnWhale * WorldScale, same as the dive; no size change as the camera closes).
- Gotcha (seen twice: spirit blob, finale canister rings missing): never share one runtime Sprites/Default material across SpriteRenderers with different textures; they get drawn with one another's. Give each texture its own material (OceanusFinale.Own, Spirit.Unlit(part)). Cause inferred from screenshots.

## Black screen where Oceanus should appear (2026-12-02)
- Cause (worked out from the code and the screenshot colour, not reproduced in Unity): OceanusFinaleRays divides by
  _Intensity; the dive fades it to exactly 0 from 85% down, so 0/0 (NaN) was added over the whole screen. The world
  went black and ShadowTint showed that black as navy (19,14,54). The shader now returns early at zero intensity.
- Remember: a flat (19,14,54) screen means the picture underneath is pure black.

## Credits controls and thank-you page (2026-12-02)
- Click anywhere = next part (opening line, then each fact). No on-screen hint, by the user's request.
- SKIP >> jumps to the thank-you page; pressed again there, ends the credits. Plain clicks do not close that page.
- Thank-you page, top to bottom: THANK YOU FOR PLAYING, OCEANUS logo, "What will YOU do?", the user's MC picture
  (Resources/Credits/mc.bytes) framed in ink. Holds 7 s.
- bird_oil_1 (low res, bloody) is out of the Oil spillage card; its file is still in Resources/Credits, unused.

## Credits click fix and finale eye close-up (2026-12-02)
- Click did nothing from the dev menu's credits: they run at timeScale 0 and the click check required it above 0.
  The check is gone (the pause menu is blocked during credits anyway).
- Finale close-up: spirit now at eye + (-1.2, -0.35) (was -0.75); camera at eye + (-0.35, 0) for both pushes in.

## Finale: trash, rings, spirit flash, dash close-up (2026-12-02)
- Trash shaken from her hair is see-through (OceanusFinale.LooseSolid = 0.55).
- Canister rings closer: RingAcross 3.95/3.5/3.05 (was 4.8/3.8/2.9), tick ring x3.1, dashes x2.4.
- Spirit poses itself in LateUpdate: from Update, one made by a coroutine drew for a frame at full size and brightness.
- Dash close-up: the camera was already against the art's right edge, so BodyBeyondTheEdge carries her side 40
  picture px further (last 10 columns turned back and forth, lower half only) and the view may lean 28 px past it
  until the canister bursts. A stopgap: wider art from the user would replace it.

## Options in main menu, Oceanus CLEARED, ending flow (2026-12-02)
- Options didn't show in the main menu: the scene's panelRoot is the whole (inactive) Options Canvas, so the rebuilt
  panel was made inside a canvas that stayed off. OptionsMenu now switches that canvas (shell) with the panel.
- StoryEndings marks Oceanus completed (stage select: CLEARED). A clear from before this does not count. Oceanus is
  kept out of Endless (it has none).
- Credits: the thank-you page takes a click too (after 0.4 s), holds 4 s at most, then a bubble wipe to the main
  menu. The TO BE CONTINUED card after the story ending is gone (BirdStage keeps its unreachable fallback one).

## Finale: her eyes stay unseen until the spirit goes up (2026-12-02)
- After the strike's close-up, the pull-back and the turtle-to-spirit shots keep the QTE's framing (low and right,
  zoom 0.66 to 0.61), so her eyes are above the top edge. They come into view as the camera follows the spirit up.
- TurtleController.holdFacing keeps the turtle facing her while it drifts back; the drift target is lower (4.4, -0.4).
- Compile-checked only.

## Talk/finale music swapped for the trimmed Epic.mov (2026-12-02)
- Resources/Music/oceanus_talk.mp3 -> oceanus_talk.wav (same GUID), made from ~/Downloads/Epic.mov. Epic.mov is the
  first 53 s of the old track at about half level, so it was doubled back (peak 0.975).
- AudioLoops.txt: first play from 7 s; the last 3 s fade out as the next round comes in from 4 s (even curve).
- No code changed. Not listened to in Unity.

## Good ending film (2026-12-02)
- Story/GoodEnding.cs plays StreamingAssets/Video/good_ending.mp4 (from the user's "1114(3).mp4", HEVC re-encoded to
  H.264 1280x720, about 14 MB, 34 s). StoryEndings uses it for the good ending; the other ending is still the card,
  which is also the fallback if the film fails. Then Credits.
- OCEANUS (Credits.Logo) is dragged in from the left from 16 s in step with the barrel (keys in GoodEnding.Drag) and
  rests centred at 18:24 = 18.8 s (read as editor timecode, 30 fps). Then a click fades picture and sound to black
  (1.8 s); with no click the film plays out and then fades. No SKIP button, no hint text.
- If the film is replaced, re-read the barrel's moves (Drag) from it.
- Test: Oceanus > Play > The Good Ending (film + credits); saves nothing.
- Compile-checked only; not played in Unity.

## END. on the good ending; ATONE impact made continuous (2026-12-02)
- GoodEnding: "END." (logo style, size 110) fades in under OCEANUS once it is centred (18.8 s, over 1.2 s).
- ATONE impact (OceanusFinale.Transition) was three hard-cut still frames; the user found it choppy and sudden. Now one
  move: 0.3 s gather (keys start as typed, deep blue closes over, lines draw in), a flash that swells and decays while
  the word springs to size, three line drawings streaming outward and slowing, then 0.9 s sink. Timings: impactGather /
  impactSeconds / impactHold / impactSink. Lines are made at fight start (WarmImpact), so no stutter at the blow.
- Compile-checked only. Replaces the "three two-colour frames" notes above.
- The good ending also fades in the gallery's ">" (PressStart2P, light blue, ink line) bottom right once END. is in
  (20 to 21.2 s). A click anywhere works from 18.8 s, as before.

## Finale: the camera follows him (2026-12-02)
- With the fixed targets above the turtle / spirit drifted off centre, and left the top of the frame as it rose to her
  eye (the camera started from a focus past the picture's edge, so it lagged). `OceanusFinale.FollowView` now keeps the
  camera on it from the pull-back to her eye; the turtle rests at `RestSpot` (4.4, -2.5) instead of (4.4, -0.4), so the
  framing and the hidden eyes are the same as before with it in the middle. Compile-checked only.

## Last round of fixes (2026-12-02)

- Catalog cards no longer repeat: a lesson card calls `CatalogUI.Covered(id)` (no "added" banner for the same thing), a banner already seen does not come back after a card closes, and the chase food/trash cards are remembered (`chase.food`, `chase.trash`) so dying mid-tutorial does not replay them.
- Quieter: `chase_theme` gain 0.38 in AudioLoops.txt; `AudioManager.MenuBlip` / `UiBlip` turn down the retro hover and click sounds (sliders untouched).
- Tutorial cards: the turtle "THE DIVE" card is gone (the "HOLD S TO DIVE" hint stays); the whale and Oceanus cards use the lesson-card format (`StoryCard.Build`), shorter words.
- The talk before the fight now plays `Resources/Music/oceanus_meet.wav` (the user's ESM Deep Pulsating loop with Ancient Temple under it); the finale keeps `oceanus_talk`. The dive's pitch/muffle effect is no longer applied to her talk music.
- Bird ending to whale scene: fades to black and up again (no longer a held screenshot; the two whales did not match).
- ATONE impact: `OceanusPhase1.LastWordSpot` is a part of the screen and the impact is anchored there; near a side edge it grows less instead of sliding inward.
- Either ending unlocks every story stage (`Progress.IsCompleted`, also for older saves) and the story's Catalog pages (bird, oil, whale, deepsea). Oceanus has no Endless: its box there says STORY ONLY.

## Oceanus fight look and good-ending polish (2026-12-02)

- The finale's two drawn frames of Oceanus cut from one to the other every second (the cross-fade showed her doubled).
- Typing game colours are `OceanusPhase1.KeyIdle/KeyDone/KeyNext/KeyRed` (her blues, soul orange for the next key, HP red for mistakes and the thinner timer); the ATONE impact starts from the same keys.
- Boss bar: no starfish, rests 104 canvas units above the bottom.
- A wider fight view with a code-drawn torso was tried and dropped at the user's request.
- ATONE speed lines are finer (90 bins) and faster.
- `good_ending.mp4` sound is about 4 dB louder (picture untouched); the original is `Exports/good_ending_original_volume.mp4`. Its ">" rocks, and grows and turns gold under the pointer.

## Opening cutscene (2026-12-02)

- Bars no longer close and reopen between clips; years-later card after clip 1; clip 2 to 3 is a straight cut; clip 3 plays through with the water spirit's line over it, then a bubble wipe (the user wants its animation and sound, not a held first frame). Her line needs no click: it types, stays `spiritHoldSeconds` (2.5) and goes on by itself. The intro's bars are on their own canvas (order 310) so they cover the foot of her box (`DialogueUI.SetBottom(70)`).
- The user is still deciding how 2 to 3 should go. Compile-checked only.

## In-game dev tools (2026-12-03)

- `Assets/DevMenu.cs`: type `csc194` (the course code, the user's choice) anywhere in the game, keys within 3 s of each other; easiest on the main menu (C opens the catalog in the Reef, 1 answers a dialogue choice); Esc or CLOSE shuts it. Works in the web build, for testing and the showcase.
- Play jumps (menu, intro, stages, finale, last ATONE, good ending, credits), the six Test Shortcuts, and Save Data (resets, karma, show). While open the game is frozen and gets no keys or clicks.
- Switches go through `DevFlags`: EditorPrefs in the editor (shared with the Oceanus menu), memory only in builds, so reloading the page clears them. A new dev switch should use it.
- Compile-checked only (editor and web defines).
- 2026-12-02 Performance (Reef stutter): `SeaweedKeeper` (Seaweed.cs) no longer re-checks every sprite in the scene every 3 s; renderers and food already looked at are skipped and "is it seaweed" is cached per sprite.
- 2026-12-03 Reef: DepthFX `layeredTerrain` off in `Reef.unity`. Its generated parallax rock layers (blue-ink outline, bright top edge, pillars) showed as pale ghost rocks around and through the painted reef; the Reef already has its own painted backdrop (`ReefMaze_Back_*`). Also saves three full-width layers per frame.
- 2026-12-03 DepthFX ray-shadow mask read upside down on Metal/Direct3D (`GodRays.shader` `MaskAt`, `_MaskFlip`; `DepthFX.maskFlip` Auto = flip when `SystemInfo.graphicsUVStartsAtTop`). It caused a mirrored pale copy of the rocks (shadows + floor glow) in the Reef, and likely the old "glow floats off the rock". If it ever looks mirrored again, set Mask Flip to the other value.
- 2026-12-03 Shark chase: touching the shark within 1 s of its bite (lunge jaw snap) costs `biteDamage` 50 instead of 100% (`ChaseDirector.touchAfterBiteWindow`, `ChaseShark.LastBiteTime`).
- 2026-12-03 Reef ending ship: the user's trawler drawing (background removed, rebuilt at its pixel size 143x110) is `Resources/Nets/ship.png` (Sprite, Point, no compression), so `FishingShip` now appears; the net's hauling ropes run to its crane hook (`FishingShip.ArtCraneHook` (49,65) px, `ArtWaterline` 0.2).
- 2026-12-03 Reef ending: the net's ropes stay fast to the ship's crane when the seabird takes the fish (they used to let go and run up into the sky).
- 2026-12-03 Dead corals (user request): every coral that dies in the Reef leaves a heap of bleached coral skeleton (`Resources/Corals/coral_dead.png`, from the user's reference, 74x50 art px at 6x, PPU 100, bottom-centre pivot; `DeadCoral.cs`). Scenery only: no collider, not a shelter, untagged, behind the fish (decor layer +2), fades in, randomly mirrored. `ShelterDecay.LeaveSkeleton` (hiding corals that burst: as wide as the coral's drawn part, on its base). (Painted corals: removed 2026-12-03.)
- 2026-12-03 Catalog: the Industrial Fishing page shows the trawler (`Resources/Nets/ship.png`) as its picture (icon in `CatalogDatabase.asset`); its gallery is now the trawler, then Fishing Nets.
- 2026-12-03 Catalog: Fishing Nets and Industrial Fishing are discovered as soon as any net is on screen (`CatalogWatcher`, `NetTrap.All`); before, only the net tutorial card added them, and the Reef skips that card once seen in the chase.

- 2026-12-03 Untangle word list: kept 3/4/5 (user); removed near-duplicates eels, fins, birds, wings, tides, rusty (now 114 words: 30 / 47 / 37).
- 2026-12-03 Reef performance (no visible change intended): god-ray shadow march 20 -> 15 steps (`GodRays.shader`); predators/prey use reused physics query lists (no per-search arrays) and prey share a shelter list refreshed twice a second (`pred.cs`, `prey.cs`); `Pred.All` registry used by `PredatorWarning` and `CatalogWatcher` instead of scene searches; floating seaweed starts its sway itself (`FloatingFood.Make`) so `SeaweedKeeper` only backstops every 2 s; `ItemOutlines` asks `FlashHighlight.IsFlashing` (a set) instead of TryGetComponent per item per frame.
- 2026-12-03 Dead-coral heap only for corals that crumble (`ShelterDecay`); painted corals keep their own bleached look when they die (user).
- 2026-12-04 Untangle words: added the user's list of his thoughts and marine-life words (not SONG, user's choice); now 144 words: 37 / 59 / 48. ATONE stays last.
- 2026-12-04 Untangle words: removed knew, home, acid, sorry, heart, alive (user); now 138: 37 / 56 / 45.
- 2026-12-04 Canister menu has three versions by story (`CanisterMenu/MenuLook.cs`, follows `SceneFlow.ContinueStage`): shark chase / new player = light saturated blue; reef and bird = the old look (untouched); whale and Oceanus = deep blue. Preview: `CanisterMenu.previewLook`, or dev tools > MAIN MENU COLOURS. `SurfaceLayers.shader` has `_Grade` (0 in stages) to tint the surface art. The can is rustier and redder (coverage 0.78, redder rust colours, rust takes little water tint); the HUD canister icon was not changed.
- 2026-12-04 Stage select / Endless boxes (270x150): each shows its animal as drawn in the health gauge, **no heart behind it** (user), except locked stages, which keep the dim heart (user likes it). `StageBadge.cs`, art `TideGauge.PaintHeart` / `StageAnimal`. The chosen one thumps with a glow and a few drops. See "layered sky, underwater can, stage select" below for the latest.
- 2026-12-04 Oceanus fight music (`oceanus_fight`) starts as soon as UNTANGLE HER HAIR pops up (tutorial card or banner), not after it closes (user).

## 2026-12-04 (later): layered sky, underwater can, stage select
- **Sky** is `CloudSky.cs`: five looping layers (`Resources/Sky`: base, far, back, main, front) with parallax, wind and a billow shader (`Sky/CloudDrift.shader`, unlit, so the chase's spot light no longer paints one cone on it). Layers are generated from the old picture by `Tools/cloud_layers.py`. The art LOOPS left to right: layers repeat, never mirror. The bird stage creates it; chase, reef and classic menu get it swapped in at scene load (no scene edits).
- **Menu can**: second sprite over it with `Resources/Shaders/CanisterUnderwater.shader` (light from above, caustics fixed to the water, shaded underside, weak wet shine, water-coloured rim); sway and surge with the swell; bigger bubbles rise faster and zigzag; air beads under the ledges. Strengths: CanisterMenu > Underwater light.
- **Stage select**: no CLEARED plate in the boxes; the original CLEARED / NOT CLEARED line sits under the description inside the panel. Particles are blue and fewer, the pulsing ring is gone, no splash when the screen opens.
- **Dev tools** (csc194): "SEE THE 3 MAIN MENUS" row; the buttons stay in the menu's top corner while previewing.
- **Eating seaweed** (reef and chase): `SeaweedBite.cs` tears the plant from the tip down into the mouth, then crumbs and bubbles (about 0.8 s, picture only).

## Player name (PlayerName.cs, NameEntry.cs)
- Asked once, on the first plain START GAME (no story progress); changed any time in OPTIONS > NAME (menu or pause).
- Optional: empty stays "YOU". Up to 10 of A-Z 0-9 space - ' (capitals; the pixel font and the name plate set the limit).
- Shows on the player's dialogue name plate; dialogue files may write {name} ("friend" if none).
- While the panel is up the Input System's keyboard and mouse events are swallowed (so no hotkey, menu or dev code
  fires); the panel reads the old Input class, so Player Settings must keep Active Input Handling = Both.
- Saved in PlayerPrefs "Oceanus.Player.Name" / "...NameAsked" (the dev menu's reset to first run clears both).

## Canister ends
- Each end has a seam rim (CanisterMenu RimPx, RimOut): a band with a lit upper edge, a dark seam to the wall and a
  sunken lid panel. RimPx = how tall, RimOut = how far it sticks out (wall 0.93).
- Name panel (user): no small text but the n/10 count; a refused key shakes the field and reddens the count. Typing
  uses the Oceanus word fight's sounds (ui_hover, eat_trash for a refused key).
- Canister (user: part of the environment, less saturated): CanisterMenu canSaturation (0.72) and canVeil (0.13),
  and a fainter halo.

## 2026-12-04: Endless records, Oceanus Endless, small fixes
- **After any Endless run** the Game Over menu shows RECORDS on the left in place of GAME OVER (`RecordsPanel.cs`):
  this run beside the best, rows slide in and count up, a beaten one turns gold with NEW! and a chime. Counting and
  saving is `EndlessRun.cs` (PlayerPrefs "Oceanus.Progress.Record.<stage>.<what>"; distance stays "Best.<stage>").
  The bird stage's own end panel is gone; it uses GameOverMenu like the rest.
- **Oceanus Endless** (unlocked by seeing an ending): `OceanusPhase1.endless`. Freed hair catches trash again
  (14 s down to 7 s), words grow one letter every ten freed (3 to 10, long ones in `Resources/Oceanus/endless_words.txt`),
  less time per letter, creatures thicken and keep thickening (OceanusHazards.Overtime). Jellyfish are rarer and give
  +10. No boss bar, ATONE, dive, talk or finale.
- **Story fight**: jellyfish give +15 shield.
- **Fish dash**: DashTrail draws a short swimmer's streaks at turtle length (wakeMinLength).
- **Microplastics** (user: invisible and mistaken for particles): `Microplastic.cs` repaints them as bright dots with a
  dark rim, same hitbox; ask `Microplastic.Is()`, never the colour. Their tutorial card boxes each one.
- **Menu fish**: `Resources/Shaders/MenuFish.shader` with rounded-body normals made at load (MenuAquarium). The
  imported `npcfish*_n.png` only bevel the outline and are not what the menu uses.
- **Name box**: clicking it (or typing) shows a blinking caret.

## 2026-12-04: Opening shadow, the fish's first words, one eating animation

- **Opening, the shot of her eyes**: `CanisterShadow.cs` draws the canister's shadow over the first clip: it splashes in
  at `IntroCutscene.canisterSplashAt` (22 s of the video; her eyes open about 2.2 s later), sinks with bubbles, and her
  eyes light its edges. Size = the canister at her heart in the finale (`canisterHeight`). Re-time it if the clip changes.
- **Chase opening** (`ChaseDirector.Reveal`, first time only): the fish's lines (click for the first two), cut off by
  `SFX/shark_growl_opening.mp3` with shake and red GRRRR, "grey reef shark?", a scream, then (user: not before this)
  the shark first appears, very fast, with SWIM!. A retry in the same session goes straight to the charge. The lines are in the code, not Resources/Dialogue.
- **Eating**: `EatBite.cs` (was SeaweedBite) is used for everything swallowed: fish (seaweed, trash), bird (fish, trash),
  turtle (jellyfish, bags). Only the crumb colours differ.
- **Outlines**: faint green (`ItemOutlines.foodOpacity` 0.4) on things to eat, now in the Oceanus stage too; trash and
  predators stay red. The turtle's bags are red (user, replaces green).

## 2026-12-04 (later): follow-up to the user's first look

- **Canister shadow**: three times bigger (`IntroCutscene.canisterHeight` 0.5, starts at `canisterFallAt` 21.7 s). No
  ripples, splash, splash sound or eye beams (user: deep under water; beams looked unnatural). Keep the lit edges.
- **Water specks** (`DepthFX` marine snow) are now see-through rising bubbles (`SoftParticle` `_Bubble`), none above the surface.
- **Microplastics**: back to the original pink speck and size, opacity 0.14 -> 0.8. This replaces the bright dots above.
  The tutorial's highlight boxes stay.
- **Catalog**: the generic "Shark" page in Predators and `Assets/shark.png` are removed (user: an error).
- **Cutscenes do not replay on retry** (user): dying part way through the chase tutorial goes to `ChaseDirector.SetOff`
  (no cutscene). Other cutscenes already skipped themselves on retry.
- The "pre-rendered coral" complaint turned out to be the Reef's big net (see below). The title intro is unchanged.

## 2026-12-04 (third round)

- **SKIP >>** shows 3 s into the opening cutscene (`IntroCutscene.skipAfter`) and the credits. Other skips unchanged.
- **Whale**: skipping the bird's farewell sets `WhaleHandoff.Skipped`: short fades, no "..." bubble, straight to the talk
  (the one-time how-to card still shows if never seen). `@music whale` now plays `whale_journey`, so the bird ending's
  quiet track carries on.
- **Bird**: swoop slower (`BirdController.diveTime` 1.35 -> 1.55).
- **Nets**: fish trapped in nets draw behind the mesh (the "!" stays in front). (The big trawl net was tried in blue; the user reverted it to tan.)
- **Pointers**: the trapped-fish pointer says "Save" with a warning triangle; the coral pointer's find goals have a
  magnifying glass (`ReefQuests.PointerIcon` / `Beside`).
- **Stage icons** (`TideGauge`): new turtle (side view, shell pattern, head out); the story fish's eye is a flat line (closed).

## 2026-12-04 (fourth round)

- **Shark chase floor** (user: shade it like the Reef): `ChaseLevel.ShadedGround` makes a lit sand lip fading into deep
  blue from the ground art at load; tiles and mounds are `DepthFX` occluders, so sun rays pool on the floor.
- **Fish shadow**: `Chase/FishFloorShadow.cs`, the fish's own shape flat on the sand, darkest when it swims low.
- **Trapped-fish pointer**: a plain white fish in the badge; the warning triangle goes once `Karma.Value` reaches
  `StoryEndings.goodEndingKarma` ("Save" stays, and so does the "!" bubble over each netted fish).

## 2026-12-04 (fifth round)

- **Chase floor**: the lit band is about twice as deep (user: the majority was dark).
- **No drifting bubbles** (user): `DepthFX.AmbientBubbles` is off, every scene. The fish's own breath/dash bubbles stay.
- **Quest markers** (coral quest, trapped fish, chase shelter) all use `ReefQuests.Point`: the badge stays above its
  object and the pulsing triangle points at the object's middle. No pointer lines.
- Pointer icons (! triangle, magnifier) are one colour, white.
- **Endless menu** status reads UNLOCKED / LOCKED (stage select keeps CLEARED). **Records**: no stage subtitle, no glow
  round the animal, title centred.


## 2026-12-04 (sixth round): the ships

- **Reef ending ship** (`Nets/FishingShip.cs`) is now a factory-trawler stern so big only its foot shows
  (`Resources/Boats/hull.png`, 30 px a unit, waterline 104 px up, modelled on the supertrawler Margiris). The user
  wants it realistic: little rust, no name, no green growth, nothing cartoonish. No crane: the net's ropes run
  straight up (`TrawlNet` no longer has `hoistAt`). Two outfalls pour (frames drawn in code; splashes through
  `WaterSurface.RaiseCrossed`) and litter comes out and drifts off. It creeps away at 0.5 u/s.
  The Catalog's Industrial Fishing picture is now the close-up hull (`Boats/hull.png`, user's pick); the user's old
  trawler drawing `Nets/ship.png` is kept but unused.
- **Boats on the surface**, four sizes (`BoatArt.cs`, `Resources/Boats/skiff|trawler|factory|super.png`):
  `ReefBoats.cs` places them bigger and bigger along the Reef; `Bird/SeaSurfaceLife.cs` picks bigger ones as the
  flight goes on.
- **Ship sounds** from the user's three files: `ShipHorn.cs` and `ShipAmbience.cs` blend an in-air take with a
  muffled `_under` take by how deep the fish/bird is. The takes are made beforehand (web builds can't filter sound):
  `SFX/ship_horn`, `_horn_under`, `_horn_far`, `ship_engine(_under)`, `ship_sea(_under)` (22 s loops).
  Horn: at the haul in the finale, now and then in the Reef, distantly in the bird stage.
- Compile-checked only; not yet played.

## 2026-12-04 (seventh round, after the user played it)

- **Surface boats must read as far away** (user): no hulls showing through the water, small, hazed. Art is now
  `Resources/Boats/far_*`. Reef boats move in perspective and draw behind the sea (`bg` -42). The bird stage has
  at most two, with long gaps and none in the opening view.
- **Hand-over fix**: the finale ship pulls away into the distance during the climb (`FishingShip.away`), so the view
  passed to the bird stage is clear sea. Anything big left in that last frame ghosts over the next scene.
- **Dead-coral heaps removed** (user: no oddly realistic corals): `DeadCoral.cs` and its picture are gone (copy in
  `Tools/originals/coral_dead_heap.png`), as are the unused realistic pictures in `Assets/Corals` (in git history).

## 2026-12-04 (eighth round): ship always there, opening dialogue, lighting (compile-checked only)
- The trawler lies on the Reef's surface from the start (NetFinale.PlaceShip), at the right-hand end of the map where the
  net hauls to. If the net comes while it is out of view elsewhere, it is moved to just past the view's right edge first.
  It no longer recedes or fades: FishingShip.CarriedOver takes it into the bird stage (BirdStage.BringShip), which holds
  its flight until StageHandover.Melting ends, then flies past it. `Resources/Boats/bow.png` is the front end added to
  hull.png (the Catalog icon is still hull.png only).
- Spirit talk in the intro: dialogue box at 145, the same as the fish's first words.
- The fish's opening dialogue (ChaseDirector.Opening) plays whenever the story starts at the chase, tutorial learned or
  not (not on TRY AGAIN, not Endless). It has its own SKIP: first SKIP (intro) goes to it, second skips into the chase.
- DepthFX/CharacterLight.cs: key and rim lights plus a slightly dimmed lit material for the fish and shark in the chase.
  Added Resources/Fish/fish_dash_n.png as the dash picture's normal map.

## 2026-12-04 (ninth round) (compile-checked only)
- Finale haul goes straight up (top.x = the fish's x). A ship out of view steams in beside it (or is simply there if
  the fish is too deep to see the surface); WaterSurface.followCamera is switched on so the sea reaches past the map.
- The net's flash at the bird's grab was `closed` dropping below 1 toward the old full-screen sheet (deep, where the fish
  was caught). The grab and fall now call net.Cover round the bag itself, with `closed` continuous.
- StageBadge's select drops: a third as many, small and faint; the "+" glints unchanged.
- Bow redraw (matching the stern's recipe) is a draft only, waiting for the user's OK: session scratchpad bow/bow2.py.

## 2026-12-04 (tenth round) (compile-checked only)
- Approved bow redraw installed (Resources/Boats/bow.png).
- YearsLaterCard.cs: the intro's "A few years later..." card. SFX/clock_ticking (user's file, 7 ticks from 0.7 s, one a
  second) drives the clock's jumps (bigger each tick), ring pulses, faint rising bubbles with a last surge, and dim
  litter sinking and piling up. The card is 7.7 s while the sound exists.
- Water spirit's voice blips: Resources/Voice/spirit_0..2, cut from the end of spirit_curse.mp4's sound.
- Chase/SoulDrop.cs: after the intro's wipe (and whenever the opening plays) the fish drops into the sea as a golden
  soul (turtle's halo and orange outline plus a gold skin that fades). SFX/soul_drop (user's spell impact): water hit at
  1.25 s, glow gone by 3.6 s. Skipping calls SoulDrop.End(). PlayerMovement_chase.Place() is new.

## 2026-12-04 (eleventh round) (compile-checked only)
- Chase opening: as he says "Is that a... grey reef shark?" the fish starts with a "!" (TrappedFish.HelpSprite), then
  turns to look left (PlayerMovement_chase.lookBack); he whips back right as the shark snaps.
- Shading: the 2D point lights of CharacterLight reached the sprites far too weakly to see. It now gives the fish and
  shark their own material, Resources/Shaders/CharacterShade (shades from the normal map; follows the global light by half).
- Spirit clip: user's new animation and sound (plain copy in Tools/video_sources). Tools/spirit_spell.swift adds the
  spell (rune circle behind her, light gathering into the staff, shockwave at 2.4 s, a golden fish soul that dives away)
  and writes StreamingAssets/Video/spirit_curse.mp4: H.264, 6.2 s. The spirit voice blips are still cut from the old sound.

## 2026-12-04 (twelfth round) (compile-checked only)
- Bird stage opens with three mc lines ("Oh wait, I'm a bird now?" ...), after the handover and its caption, before the
  first-time cards. While they are on: no dive, hunger or trash, and the flight does not count toward the sea filling
  (talkedX / Flown). Not repeated by TRY AGAIN; said again after any other scene has been loaded.
- Bird finish: successCoverage 0.8 -> 0.72. The bar has a finish flag at two thirds (FinishAt), the track running on
  past it; reaching it turns the flag gold with sparks, "THE SEA IS LOST" and card_show.
- Reef nets (drifting, road and hand-placed) are kept out of the whole water column under the trawler, from 3 units
  short of its stern (NetFinale.ShipFromX, ReefNets.shipMargin).

## 2026-12-04 (thirteenth round)
- Tried the spirit clip's effects as outlined pixel art; the user preferred the smooth version, which is restored
  (Tools/spirit_spell.swift and StreamingAssets/Video/spirit_curse.mp4 are as in the eleventh round).

## 2026-12-04 (fourteenth round) (compile-checked only)
- Bird finish: the flag, sparks, "THE SEA IS LOST" and its sound are gone (no explicit indicator). The threshold
  (0.72) and the bar's mapping stay: it is two thirds along, with track running on past it.
- Reef ship horns (ReefBoats): louder and more frequent the nearer the fish is to the trawler (0.15x where it set
  out to full alongside, swelling live; the near take from about two thirds of the way). ShipHorn.Blow takes a gain.
- Bird death -> whale: the perspective sea is no longer switched off at once (it left a bare gap under the sky).
  Oil melts off it, boats and litter fade as the camera nears the surface, the layered sea fades only once the
  camera is under (MeltSea; SurfaceLayers _Alpha, OilSurface.opacity, SeaSurfaceLife.fade).
- Depth blur, Reef and bird stage: SurfaceLayers softens toward the horizon (DepthFX.StageBlur = 0.05); the far
  boats get out-of-focus sprites by distance (BoatArt.Get(boat, blur); far_*.png made readable).

## 2026-12-04 (fifteenth round) (compile-checked only)
- The dead bird comes to rest in the sea, just under the waves (BirdController.deadFloatOffset 0.12 -> -0.6), and
  takes a little of the water's blue there.

## 2026-12-04 (sixteenth round) (compile-checked only)
- Shark chase: when the shelter coral appeared, every net within 5 units of it was destroyed, including one already
  showing at the right edge. Now only unseen nets are removed, and the coral is set 5 past any net in view
  (ChaseLevel.PastSeenNets / ClearNetsNear).
## 2026-12-04: prey.cs skips corals that crumbled since the shelter list was cached (MissingReferenceException in the Editor log).

## 2026-12-04 (seventeenth round) (compile-checked only)
- Depth blur was too much (user: only the far layers). Sea: sharp until 72% of the way to the horizon, max radius
  0.032 (was 0.05 from 12%). Boats: only the far ones (Reef far > 3.5, bird far > 5.5), about half as soft.

## 2026-12-04 (eighteenth round) (compile-checked only)
- Bird opening lines: the flight is held (flapping in place by the ship) until the last line, then it speeds up and
  flies off past the ship. (runTime does not advance while `talking`.)

## 2026-12-04 (nineteenth round) (compile-checked only)
- Story chase: mc could come out tiny for the whole level when the opening played with no bubble wipe to wait for:
  SoulDrop scaled him before PlayerMovement_chase.Start had read his size. Size is now read in Awake, and
  SoulDrop.Play waits a frame first.

## 2026-12-04 (twentieth round) (compile-checked only; shader not yet compiled by Unity)
- God rays reshuffled on every eaten fish: the parallel rays' pattern was measured against the quad width, which
  follows the eating zoom punch, and xs is a large world x. Now measured at the scene's own zoom (_PatternWidth).
- Bird-stage boats were hard to see: about 1.5x longer on screen, shorter gaps, slower steaming.

## 2026-12-04 (twenty-first round) (compile-checked only)
- whale_journey now plays straight from the bird ending into the whale talk: WhaleStage.Awake started the underwater
  ambience, cutting it off until `@music whale` restarted it from the top. Awake now keeps/starts the journey track.

## 2026-12-05 (compile-checked only)
- The Hunger catalog page is gone (CatalogDatabase.asset), and with it its "added to catalog" popup: hunger is only a
  tutorial mechanic (user). The one-time HUNGER how-to card in HungerIndicator is kept.

## 2026-12-05 (second round) (compile-checked only; new art not seen in Unity yet)
- Hair sweeps showed a line mismatch: where each lock left the layer, its off-screen continuation (the last stretch
  repeated) stepped, broke the inner lines and changed the dither. `Tools/oceanus_cut_strands.py` now runs the
  cross-section at the edge straight out; all 19 pieces and strands.json recut (needs /usr/local/bin/python3).
- Stage 3 is shown as OIL SPILL in menus (scene name and save id stay "Overfishing"). Credits and catalog text about
  overfishing as a threat are unchanged.

## 2026-12-05 (third round) (compile-checked only)
- The first-story name box says ENTER YOUR CHARACTER'S NAME (OPTIONS keeps CHANGE YOUR NAME). The credits' BIRD
  "Overfishing" card stays (user).

## 2026-12-05 (fourth round): title card wipe, coral overlap, floor light
Not played, nothing committed.
- Second bubble wipe (chase -> Reef): the title card switched off every canvas, the carried-over wipe included. TitleCardSequence now skips the wipe's canvas; BubbleWipe steps are capped at 0.05 s so a long load frame can't skip it.
- Coral overlap: hiding corals are now kept off the painted corals (ReefCoralGuide.PaintedAreas) and off each other (EcosystemKeeper.CoralFootprint), never relaxed.
- God-ray floor light: in the Reef and chase it is its own quad on sorting layer "terrain" order 1, behind corals, plants and fish (DepthFX + GodRays.shader). Caustics unchanged.
- Dead white coral: mockups only (A bone skeleton, B snapped tips, C rubble heap, D silted ruin); waiting for the user's pick. Today painted corals stay dark grey and hiding corals shatter and vanish.

## 2026-12-05 (fifth round): coral rubble, following fish, dash tip
Not played, nothing committed.
- Dead coral is a white rubble heap (user picked option C). Art baked by Tools/make_coral_rubble.py into Resources/CoralRubble/*.bytes (rerun it if ReefCorals.json changes). CoralRubble.cs places it; ShelterDecay leaves it when it shatters; PaintedCoralLife cuts the standing coral out of the decor tile with a SpriteMask (tile gets VisibleOutsideMask).
- The Reef's real corals: shelter.png plus painted staghorn, red, tube, pillar, brain. shelter_brain/branch/tubes.png are unused (they were wrongly used in the first mockup).
- Freed fish following the player now obey the water: held under the surface, jump only with a fast rush, fall with gravity (TrappedFish.Follow).
- ReefTutorial dash tip: "TIP: Dash through the net to free the fish." with a SPACE key by the first fish net, no pause, until the player has dashed through a net ("reef.dashfree").
- Proposed, not built: same style of in-the-moment tips for hiding from predators, eating when low, reading corals, dying coral.

## 2026-12-05 (sixth round): first-time credits
- Ending credits can't be skipped the first time: no SKIP button, a click advances only after the part has stayed 2.5 s. Once watched to the end ("Oceanus.CreditsSeen"), SKIP and instant clicks work. A full save reset locks them again. Compile-checked, not played.

## 2026-12-05 (seventh round): new whale script, first visual tutorial
Compile-checked only (editor and web); not played, ScreenBlur shader not seen in Unity. Nothing committed.
- Whale talk rewritten from the user's PDF "Video game dialogue (1)" (whale.txt; no placeholders left). Whale noises are played, not written.
- Marked words in dialogue lines: <red> <green> <b> <i> <big> (StyledText.cs). Choices are all plain (user: colour would give the answer away; in the doc it only shows which answer goes to which reply). The doc's red/green highlights are NOT shown in game; they are the markers ++ (green, karma), + (green only, used for "..."), -- (red).
- Goodbye depends on this talk's answers (@ifgreen: more green than red; a tie gets the plain "Good luck"). Karma's good/bad ending threshold is unchanged; the whale can now give up to 4.
- @drop lets the spirit down into the water, then the good goodbye's "I know what I have to do." is said there. @wait, @blur (Resources/Shaders/ScreenBlur) on the dive memory.
- "Actually nevermind..." has no reply in the doc: it goes straight to "Do you hate us?".
- Visual tutorial (user chose: looping clip + gold line + SPACE key under it): ClipCard.cs, clip baked by Tools/make_tutorial_clips.py into Resources/Tutorials/dash_net.bytes. In the Reef it pauses when the first fish net comes on screen ("reef.dashcard"; it was within 4.5 units, and the user never saw it); the small TIP stays until the player has dashed through one.
- Marked-word colours (user found plain red/green ugly): user picked option C: <red> = #9C2D28 (rust coral), <green> = #2022BD (UI ink blue).

## 2026-12-05 (eighth round): tutorial cards, old assets, hair sweep
Compile-checked only (editor and web); not played. Nothing committed.
- Tutorial cards: words and which clips each card shows are in Resources/Tutorials/cards.json; clips are baked by Tools/make_tutorial_clips.py (from the project root; `--preview DIR` writes GIFs). Look shared by all cards: CardStyle.cs (the hunger card's blue, opacity 0.8).
- Where: chase = food_trash (food and trash on one card), double_dash, shark_x, nets (two clips); Reef = dash_net, hide_coral, coral_wear, karma, nets (only if not seen in the chase); boss = untangle, snacks, dangers as a gallery before the fight (A/D, ENTER). Near-miss combo is Endless only. No whale card. Bird stage cards: the user will come back to them.
- Boss clips draw her with Tools/oceanus_rig_draw.py (a port of HairRopes' drawing); knots at OceanusPhase1.BuildStrands' spots. Rebake dangers/untangle/snacks if her art or strands change.
- Hair sweep line mismatch, second cause (the edge join of the third round was not it): a lock's branch (wave_low) stayed behind when the lock swung, leaving a stub and a bare edge. HairRopes.Lock now takes the branch along; Grab on a branch takes its parent. The cutter no longer adds hidden overlaps within SCALP of the roots (they showed as slivers on a swept lock); wave/upper pieces and strands.json recut.
- Removed 44 replaced assets, then (user agreed) the old boss prototype Assets/boss (with its PSDs) and Scenes/bossfightph1.unity; all in ~/.Trash/Oceanus-old-assets-2026-12-05.
- Opening cutscene SKIP shows after 5 s the first time (IntroCutscene.skipAfterFirstTime), 3 s after that.

## 2026-12-05 (ninth round): water spirit talks between stages
Compile-checked only; not played. Nothing committed.
- Character note from the user: the main character's defining trait is nonchalant.
- Reef start (after the OCEANUS title card, story only; not on a retry): Resources/Dialogue/reef_spirit.txt. Bird stage opening: bird_spirit.txt (replaces the three "I'm a bird now?" lines). Opening cutscene: spirit.txt now also says "ATONE for your mistake."
- Story/WaterSpirit.cs: WaterSpirit (gathers, floats, disintegrates; "@disintegrate" in the script) and StoryTalk.Run (SKIP ends the talk). Art: Resources/WaterSpirit/spirit.bytes, flattened from the user's Procreate file (~/Downloads/Untitled_Artwork 2.procreate, 89x89).
- Opening spirit clip (replaces "plays at once"): it holds its first picture while the spirit talks, and plays (wand wave, spell, sound) from "@wave" in spirit.txt, as "ATONE for your mistake." is said. The wand comes down 2.4 s in. The clip file is unchanged.

## 2026-12-05 (tenth round): tutorials are one-time and can be reread
Compile-checked only; not played. Nothing committed.
- Resources/Tutorials/cards.json now holds every card, word cards too (stage, seen flags, title, text/keys/picture/art or clips). In-game cards read their words from it (TutorialBook.cs); the inspector fields are only fallbacks.
- OPTIONS > TUTORIALS (main menu and pause): a row per stage, opening the cards met so far (ClipCard.Review). Unlock Everything shows them all.
- Chase swim, dash and shelter lessons now have their own flags (chase.swim/dash/shelter), and the practice net is skipped once the nets card was seen, so dying mid-tutorial replays nothing.
- Hunger card: darker dim and a beating gold frame round the real bar (CardStyle.Highlight, CardHighlight.cs).

## 2026-12-05 (eleventh round): spirit visit moved to the end of the chase
Compile-checked only; not played. Nothing committed.
- The Shark -> Coral talk is no longer in the Reef (there, predators and coral timers ran on behind it). It plays in the chase after ESCAPED!: ChaseDirector.SpiritVisit turns the shelter coral see-through, pans right (coral at 28% of the screen), runs Resources/Dialogue/escape_spirit.txt (was reef_spirit.txt), restores both, then the usual swim out and bubble wipe.
- StoryTalk.Run(..., sceneSides: true): spirit on the right, YOU plate left (DialogueUI.mainOnLeft). The bird talk is unchanged.
- The user wants the box at the bottom (usual place, over the cinematic bar). To keep the fish above it the camera comes closer during the visit (visitFishAt).

## 2026-12-05 (twelfth round): ENDING B
Compile-checked only; not played. Nothing committed.
- Too little karma: the finale cuts to black right after the canister is hit (no burst, no Culmination), then Story/BadEnding.cs: the water spirit on black says Resources/Dialogue/bad_ending.txt (user's first line, typo fixed; the tip line is mine), raises the wand (WaterSpirit.RaiseWand, the art's columns from 49 on), bubble wipe to an ENDING B card (4 s), bubble wipe to the main menu. SKIP goes to the card. No credits on this ending any more.
- The Catalog's Endings page still shows the "[ending placeholder B...]" words.
- 2026-12-06 Bird tutorial hold lesson: the slow motion also ends when SPACE is let go after being held during it (`BirdStage.Tutorial`); holding through the card and releasing left the game slow until SPACE was pressed again.

## 2026-12-06: OCEANUS name card before her talk
Compile-checked only (all 185 .cs files, 0 errors); not played. Nothing committed. Pulled Unity VCS to cs:179 first.
- The "UNTANGLE HER HAIR" banner (OceanusPhase1.Banner) is gone; the fight just starts (first-time tutorial cards unchanged).
- NEW `OceanusDescent.Title("OCEANUS")`, called from `OceanusStage.Arrive` after the darkness has lifted and right before `Talk`: big white Jersey 10 name (240 px) centred with a soft shadow, fades in 0.12 s landing 7% big, holds 2.4 s, fades out 0.9 s. Plays `Resources/SFX/oceanus_title.wav` (the user's kalsstockmedia "sudden shock reveal bass" mp3, first 2.4 s of silence cropped so the hit is 0.02 s in, tail cut to 5 s with a fade).
- Harness note: glob `Assets/**/*.cs` (recursive), the section-11 snippet only globs three folders.

## 2026-12-06 (second round): shark snout, spirit bubbles, cutscene SKIP once seen
Compile-checked only (0 errors, all .cs files); not played. Nothing committed or checked in.
- Shark: `Assets/Chase/shark_idle_1.png` and `_n.png` had a snout 9 px longer than `shark_idle_2` (and the bite frame), so it jumped back and forth with the tail beat. The head from x=170 on (and from x=168 above the lower fin) is now taken from frame 2 in both the colour and normal maps; the tail and every fin are untouched. Same size, mode and import settings. The tutorial clips (Resources/Tutorials/*.bytes) were recorded with the old frame and still show the long snout until they are re-recorded.
- OCEANUS name card (`OceanusDescent.Title`): ink-blue outline like the old banner (UIKit.Ink, 6 px at 240).
- Finale: the canister's glow (halo, edge, wash) is lit from the start of the reveal (`lit` floor 0.75..0.85), and its rings and ticks sit at 45% before the QTE.
- WaterSpirit.Disintegrate is new: rows sway like water (0.5 s), then she turns into bubbles from the bottom up (1.5 s). The bubbles are UIKit.BubbleRing, they rise with a sway and pop into four tiny ones (`SpiritBubble`, end of WaterSpirit.cs), with the game's own `fish_bump_bubble` at low volume.
- NEW `Assets/Cutscenes.cs`: `Cutscenes.Seen/Mark/Begin(id, owner, delay, order)` and `CutsceneRun`. A cutscene is skippable once it has been seen to its end (`Oceanus.Cutscene.<id>` in PlayerPrefs; "Reset To First Run" wipes it; dev Unlock Everything always allows it). SKIP fast-forwards at 8x with the sound off (LateUpdate sets the time scale, so cutscenes that set it themselves do not win); dialogue boxes do not wait (`CutsceneRun.Fast` in DialogueUI.Say/SayOne) and a choice menu stops it at normal speed (`Hold` in Choose). Ids: chase.escape (ChaseDirector.Cutscene, its spirit talk included), reef.net (NetFinale.InTheSea, begun after Quiet()), whale.talk (WhaleStage.Run to Ending), oceanus.arrive (OceanusDescent.Dive's cutscene part to MoveOff, ended in OceanusStage.Arrive), oceanus.reveal and oceanus.culmination (OceanusFinale, button at order 700 over its fade), ending.good (GoodEnding: a video cannot be sped up, so SKIP goes straight to the fade).
- Cutscenes that already had a SKIP keep it as it was (intro: 5 s the first time; chase opening, reef title card, spirit talks, bird farewell, bad ending, credits). StoryTalk has no button of its own while a CutsceneRun is playing.

## 2026-12-06 (third round)
- Shark `shark_idle_1` head seam smoothed (column morph) after the snout-fix left a step in the top outline; idle_2's blunt tip is its own art.
- Reef title card -> gameplay handover (`TitleCardSequence.Finish`): camera target is now the fish's live position (`LandingSpot()`) instead of the stale start-of-card `endPos`; Cinemachine gets the shot back the moment the card lands (`ReleaseCamera`, `ApplyCamera` no-ops after); hidden HUD canvases fade in with temporary CanvasGroups while the bars open; fish control/colliders/health decay come back ~55% into the bar opening (`GiveControl`), tutorial at the end. `Restore()` (skip path / OnDestroy) is idempotent and gives everything back.

## 2026-12-06 (fourth round)
- `ReefQuests`: the "Swim to the open sea" (reach) goal has no DONE! and no sound: it just disappears when reached (it is a lure into the death trap).
- Bird pick-up (`NetFinale.InTheSea` -> `Transmute`): the grab is slowed to ~1.7 s: hit-stop + white flash + view punch + shake, `SFX/soul_transmute` (cropped from humordome-magic-burst, 2.1 s) at the very moment, the fish goes white-gold, the soul (`Spirit.Create`) slips out, hangs, streaks into the bird with a mote trail, ring + flash; then the bird wears the fish's start-of-game look (`SoulGlow`: gold skin, orange outline, halo, as in `SoulDrop`) which the climb lets go of (gold by ~1.9 s, glow by ~3.5 s). The old UI `Swoop` fallback is unchanged.
- `WaterSpirit.SinkInto`: when her listener is below the water line she is moved into the world's sorting just under `WaterSurface`'s tint (Screen Space - Camera canvas), so the blue tint/depth tint/distortion lie on her. In the air (bird talk) she stays on top.
- `ReefNets.webs`: hand-placed web (a road net, dash to rip) across the passage between the hanging rock (x 16-20, y -9..-16) and the sea floor, at (18.4, -14.3), on the way to the pillar coral at (19.7, -13.7). Measured to the rock above and below at run time; random road nets keep 14 units away from it.
- Compile-checked only (editor and web); not played.

## 2026-12-06 (fifth round)
- Bird stage opens beside the trawler also when begun directly (CONTINUE / stage pick): `BirdStage.BringShip` puts it at `ShipStartsAt` (1.15 from the middle of the view, the same spot the Reef ending leaves it) in the story; the handover still carries its exact place. While the talk runs its engines are louder (`FishingShip.Loud` -> `ShipAmbience.gain`).
- `bird_spirit.txt` rewritten around the loud ship (the spirit mutters in lower case about ship noise pollution, MC: WHAT? I CANNOT HEAR YOU?, the spirit shouts YOU REINCARNATED!, then "Oh Cod, this is awful..."); the Gannet line is split into two boxes.
- New dialogue mark `<tip=words>word</tip>` (`StyledText`, `DialogueUI.BuildTips/TickTips`): the word is underlined and a small box with the words shows while the mouse is on it. Used on "Gannet" ("seabirds in the family Sulidae"). The underline/box places come from the text generator's vertices (assumes one quad per letter): if it ever shows in the wrong place, check there first.
- `<i>` words in dialogue are said with weight (a 0.14 s beat before, typed at half speed through them). whale.txt now matches the doc's italics/bold (added "Alright <i>....</i>" and bold "shut up" in that choice).
- `StoryTalk.Run(..., mirror: true)` (bird talk): the spirit takes the mirrored spot opposite the bird (`WaterSpirit.Opposite`), facing it; plates as for sceneSides.
- Catalog: the "Diving Birds" page is replaced by a **Gannet** page (same id `bird`); new pages `mcfish` (Butterflyfish, "Just keep swimming") and `mcturtle` (Sea Turtle, "Shell yeah") (the two achievement names are placeholders; only "I believe I can fly" was the user's). `CatalogEntry.achievement`: the toast then reads ACHIEVEMENT + those words. Discovered non-silently: gannet in `BirdStage.Tutorial`, fish when the Reef first lets the fish swim (`ReefQuests`), turtle when the Oceanus fight starts; all three are also granted quietly by `StoryEndings`. Already-saved discoveries do not pop again: clear the catalog saves to see the toasts. The new page texts are from general knowledge, not checked against a source.
- Compile-checked only.
- (later) `<tip>` underline fix: the text generator has no quad for spaces/line breaks, so the letter index skips whitespace (`DialogueUI.TickTips`). Achievements' toast: HP-bar starfish instead of the picture box, no "[F] READ MORE", F does nothing for them; `CatalogUI.OnDiscovered` ignores an entry already showing or waiting (they only ever fire once: `Catalog.Discover` saves at once). Direct start of the bird stage puts the trawler's stern 5.45 left of the view's middle (`ShipStartsAt = -5.45`), as the Reef handover leaves it.
- Ship ambience layers (`ShipAmbience`): engine (`ship_engine`), a second engine (`ship_engine2`, freesound ship-engine-32705, vol 0.55), the sea (`ship_sea`) and the big stationary ship (`ship_big`, freesound big-ship-stationary-1-26891, vol 0.8, the loudest). Each is a 24 s seamless mono loop with a `_under` (low-passed at ~420 Hz) take for under the water. The talk's boost is 1.5x (all four together clipped at 2.2x).
- `ShipStartsAt` corrected to -8.7 (the user's screenshot of the STORY talk: stern ladder at the left screen edge, bird over the hull near that end); CONTINUE now matches it.

- Gannet achievement now pops during the bird_spirit talk: new script command `@achievement <catalogId>` (handled in StoryTalk.Play next to `@sound`) placed just before the spirit's "Gannet" line. BirdStage.Tutorial's own discover is now silent (fallback only). Catalog discoveries save once, so it won't re-pop until catalog saves are cleared. Achievements: bird "I believe I can fly", mcfish "Just keep swimming", mcturtle "Shell yeah".

- Fish achievement renamed "{name}: Become Fish" ({name} = PlayerName.Plate, substituted in CatalogUI.StartToast). It now fires at the end of escape_spirit.txt (after "HEY COME BACK! What do I do now...?", via `@achievement mcfish` then `@wait 2.5`), before the swim-out transition. StoryTalk now handles `@wait <seconds>`. ReefQuests' discover is a silent fallback.

- Turtle achievement renamed "Shell of Yourself". The MC-joke cue in bird_spirit.txt is now `@sound ba_dum_tss` (Resources/SFX/ba_dum_tss.wav, from the user's ba-dum-tss mp3); the old ship_engine_joke.wav was removed.

- Turtle achievement ("Shell of Yourself") now fires at `= done` in whale.txt (right after "MC: I know what I have to do." on the kind path, and after "Good luck." otherwise), then `@wait 2.5`, then `@ending`. WhaleStage handles `@achievement`; OceanusStage's discover is a silent fallback.

- New script command `@soundend <sfx>` (StoryTalk): placed right after a line, plays the sound the moment that line has finished typing (DialogueUI.Typed), not when the player presses on. Used for the ba-dum-tss rimshot in bird_spirit.txt.

- Ending achievements: `Catalog.Achieve(id, words)` (toast with no catalog page, once ever, reset by Catalog.ResetAll). Ending A "Atone." fires in StoryEndings.Play just before the film; Ending B "Did you really learn your lesson?" fires in BadEnding.Talk right after the spirit's lines (before the wand). The toast now has its own canvas (order 620) so it shows over the endings' black. ba_dum_tss.wav was boosted (soft-clipped, ~+5 dB RMS) and plays at volume 1.

- Oceanus finale: the canister's rings/ticks (floor alpha 0.45 via `sigilFloor`) stayed on screen after the QTE; sigilFloor now fades to 0 with the light column after the canister breaks.

- Catalog Endings page is now words only (CatalogPage `textOnly`: no card/picture, see-through sheet carries the < > and count); locked ending text is "???"; subtitles blanked; ending texts rewritten (no [placeholder]); karma of the last run shows under a reached ending (overwritten each time it is reached). Options: removed "ESC / X BACK" hints and the tutorials note; panel height 820 -> 790.

- Finale rings/ticks: no minimum brightness any more (alpha = clamp01(sigil)): they appear only when the QTE starts (the sigil wakes) and fade out after the canister breaks. Placeholder sweep: only dead/unused leftovers remain (BirdStage.endTitle, NetFinale "World off" card, SharkChase scene `placeholderHint`, Trash_Placeholder1 prefab name, AudioLoops comment).

- Tutorial cards reworded (Resources/Tutorials/cards.json; untracked in git); karma card's second line is bold, gold and bigger. Removed dead BirdStage.endTitle/endText and the SharkChase scene's placeholderHint. escape_spirit: "atone for your mistake." is bold + italic (stress).

- spirit_curse.mp4 (the water spirit's wand curse, intro) now carries the user's extended wand sound (from 1204.mp4; the old audio stopped at 3.6 s of a 6.2 s clip). The new audio is the old sound continued, aligned to the old one to 0 ms (encoder delay trimmed, 0.15 s fade at the end); video untouched (6.2 s, 1280x720). Original kept at ~/Oceanus-backup-2026-12-06/spirit_curse_original.mp4.

- Opening cutscene audio: `Resources/Music/intro_theme.wav` = first 15 s of the Kamex "Aquatic Ambiance" remix (quiet intro; the full track's beat drops at 17 s, so the cut ends in its near-silent gap, 1.2 s fade). IntroCutscene plays it once, 0.6 s after the "years later" clock appears so its first chord lands on tick 1; it spans the clock and the sleeping boy. A water-ambience LoopingSource (AudioManager.underwaterAmbience, `waterVolume` 0.5) runs under the whole opening and both fade out (OpeningFade, 1.2 s) in Finish. Ending B: `Resources/Music/ending_b_talk.mp3` (Nawa, Omori) fades in as the spirit appears and out under the bubble wipe (BadEnding). New .meta files need checking in with the music.

- Whale stage music now runs the whole stage: WhaleStage.Run starts `Music("whale")` (whale_journey) at the very beginning (no-op if the bird's ending already brought it); Drop no longer fades it out, Ending() fades it (1.5 s) just before the Oceanus load. whale.txt's `@music ending` still swaps in the karma track at "Do you hate us?".

- Opening music is now played in bar-aligned pieces (IntroCutscene.PlayBars): `intro_theme.wav` is now the first 30 s of the Kamex remix (2 s end fade). Bar grid measured: first note 0.115 s, 4/4 at ~70 BPM, bar = 3.436 s, the beat drops on bar 5 (17.29 s). Piece 1: starts when the first clip reaches `themeStartAt` (13 s, canister floating) and plays `barsInStory` (2) bars, pausing on the bar line as the shot of her eyes begins (~20 s); silent through the eyes. Piece 2: `barsInClock` (2) bars with the clock (first bar line on tick 1), pauses on the bar line, silent through the sleeping boy. Piece 3: resumes in the spirit scene (after PutUp) from that bar line (bar 5 is the quiet bar before the drop, so the beat lands a few seconds into the spirit's lines) and plays on; `spiritPlaysBeat` = false plays only that one quiet bar. Pauses fade out over the last 60 ms. The water ambience stays under everything; Finish fades both. Compile-checked only.

- Opening music `playThrough` (default on): the remix starts at the drift (13 s of the first clip) and plays straight through, no pauses; the beat (bar 5, 17.3 s into the track) lands about 1.5 s into the clock scene. `intro_theme.wav` extended to 45 s. Set `playThrough` off for the bar-aligned pause/resume pieces. Compile-checked only.

- Level pass (measured file loudness x code volume; not heard): SoulDrop (fish dropping in at the chase opening) soul_drop 0.65 -> 0.32 and its splash_in 0.8 -> 0.4. Dialogue voices evened: whale left at 1.0 (user: it was fine), mc left at 0.7, Oceanus 0.6 -> 0.95, spirit unchanged. ALL CAPS lines no longer layer a second, lower blip (just one blip, x1.15). `intro_theme.wav`: quiet intro +1.7 dB, beat -6 dB, so both sit at about -18 dB. splash_out and shark_snap are very quiet by average but already peak at full scale, so left as they are.

- Double voice blip is back for the trawler shouting only (bird_spirit.txt `@yell` before "WHAT? I CANNOT HEAR YOU!", "HUUHH?", "YOU REINCARNATED!"; DialogueUI.Doubled, handled by StoryTalk only). Every other ALL CAPS line stays single.

- Catalog real photographs (12): `CatalogEntry.photos` (name, text, pictureFile, credit) in CatalogDatabase.asset for seaweed, trash, microplastics, net, fishing, oil, coral, deepsea. Files are `Resources/Catalog/photo_*.bytes` (800 px JPEG, ~1.3 MB in all); sources and licences in `Resources/Catalog/PHOTO_CREDITS.txt`, and each photo shows its credit on the page (CC BY / BY-SA need it: don't remove). Order: the game's drawing, the page's photos, then child pages with theirs (only once the child is discovered). A page with photos gets a wider card (CatalogPage `album`). Compile-checked only, layout not seen in game.

- Bird stage music sours at the end (story only): `BirdStage.SourMusic` asks `AudioManager.OilMusic(amount)` every frame, 0 at `musicSoursAt` (0.6 sea oiled) to 1 at `musicSouredAt` (0.85). AudioManager blends `Resources/Music/bird_theme_oiled.wav` (overdriven, bit-crushed copy, same length and loop line) over the clean track, with a pitch sag and waver. Clears itself on track change / scene change; works on web (no filters). If bird_theme is ever swapped, re-render the oiled copy and keep both AudioLoops lines equal. Compile-checked only.

- Picture tutorial cards (ClipCard): the "A / D  BROWSE" hint is gone (A / D, SPACE and click still turn pages); "ENTER: NEXT / START / CLOSE" is now a gold pulsing button (`ContinueIndicator.MakeButton`), cards 12 px taller to fit it. The small ENTER mark on other cards is unchanged. Compile-checked only.

- Credits topic cards: headings are now the topic only ("Deep water pollution"), no "CORAL / BIRD / WHALE / OCEANUS  /" prefix.

- Text fit pass: CatalogPage shrinks the page title and picture name to their boxes (`Fit`; PressStart2P is one font size wide per letter), the item subtitle and photo licence sit on their own lines. Reef coral popup: "MAIN THREAT" label above the words, long "TYPE" shrinks. Shorter gannet photo caption. Checked by computing widths, not seen in Unity.
