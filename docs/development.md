# Developer guide

Practical notes for working in this repo: the rules that shape the code, the code layout, tools and pitfalls.
Read [README.md](../README.md) and [CONTRIBUTING.md](../CONTRIBUTING.md) too. This is also the file to give an AI
coding assistant as context.

## What this is

**Resort Empire: Paradise Tycoon**, a calm, landscape mobile resort tycoon in Unity 6000.6.5f1 (URP 2D, 2D sprites).
Guests arrive in waves. The player manages the *system*, not individual guests: reads the needs panel, moves
anonymous Workers to bottlenecked buildings, then upgrades between waves. Current phase: **Prototype**
(5 buildings, 5 needs, 8 scripted waves, screens S1–S5 + S9). VIP, Reputation, Materials, Gems and Managers are
**MVP**: don't build them early.

## Current state and sprint tickets

The team splits the work by Jira ticket (OUR Sprint 2). Built so far:
- **OUR-31**: island + Reception, Restaurant, Beach Bar
- **OUR-27**: Welcome Guests starts the wave
- **OUR-33**: forecast
- **OUR-48**: Worker indicator
- **OUR-50**: capacity seats
- **OUR-34, OUR-41, OUR-35**: guests arrive over 90 s, the last ones are served, the wave ends
- **OUR-46, OUR-47**: service with and without a Worker
- **OUR-37, OUR-38, OUR-39**: Wave Needs Panel with "queue growing" and "catching up"
- **OUR-45**: moving Workers
- **OUR-40** and the wave evaluation: Wave Complete with rating stars, Wave Satisfaction % and Guests served
- **OUR-30**: Wave Complete breaks the result down ("What went well / Needs improvement") and ends with the motivation
  for the next upgrade, "Next upgrade: more seats at the Restaurant", for the need that was in BOTTLENECK longest
  (Build doc AC6, `WaveBreakdown.UpgradeNeed`). No line when no need was in BOTTLENECK (then a Worker, not seats, is
  the fix), when that building is at its last level, or after the last wave (`ResortGame.UpgradeCandidate`)
- **OUR-51**: after CLAIM REWARDS on Wave Complete, the S5 card suggests upgrading that worst-performing building and says
  why ("Its Food queue was too long for 34 s of the wave", `ResortGame.UpgradeSuggestion`, `UpgradeSuggestionView`).
  It is the same building as the Wave Complete line, so only one with a higher level is suggested. It waits before the next wave; **LATER** or Welcome Guests close
  it. Off in the tutorial (its own Continue)
- **OUR-52**: the S5 card compares the building before and after the suggested upgrade: "NOW 3 seats -> AFTER
  UPGRADE 5 seats" (after in green) and "+2 guests served at the same time.", from the config's levels
  (`BuildingRuntime.NextLevelSeats`). Seats only: a prototype upgrade changes nothing else (UI doc S5). The arrow is
  drawn at runtime (`ResultIconArt.Arrow`): LiberationSans SDF has no arrow glyph
- **OUR-53**: **UPGRADE NOW** on the S5 card raises the building one level (`ResortGame.UpgradeBuilding`): seats
  3 -> 5 -> 7 from the next wave on, the island's seat squares grow at once, and a toast says "Restaurant: 5 seats
  now!". Between waves only (WR6), never past the config's last level. It costs the level's Coins (500 / 1,200,
  `upgradeCost` in the config's building levels, Build doc §4.8), the same price as in the Shop (see **OUR-20 Shop**):
  the card says "Cost: 500 Coins". A player who is short still gets the card, with "Cost: 500 Coins · Missing: 200
  Coins" and UPGRADE NOW greyed (`UpgradeResult.NotEnoughCoins`); LATER works as before
- **Wave difficulty**: every wave is harder than the one before it (`WaveProgression`)
- **Tutorial**: a practice wave with speech bubbles in `Tutorial.unity`, then the real game (see [Tutorial](#tutorial))
- **Guest mood bubbles**: a guest walking out of a building shows a smile, flat face or frown for 2 s, from how long
  it waited for a seat there, never the service time (`WaveSatisfaction.GetGuestMood`, sprites drawn at
  runtime by `MoodBubbleArt`). Never a number (approved by the designer, design-conflicts rows 12 and 13)
- **Coins**: every finished wave pays units served × 16 × its rating's multiplier (1★ 0.4 · 2★ 0.6 · 3★ 0.8 · 4★ 1.0 ·
  5★ 1.2 · Perfect 1.3, Build doc §4.8), the Sudden rush's and VIPs' units included. A new game starts at 0. Shown in
  the top bar left of Energy, and on Wave Complete in a rewards strip beside Energy and Resort Value. Added when the
  player taps **CLAIM REWARDS**, together with those two; never during a wave (no passive income). Spent between waves
  in the Shop, on area unlocks and on Managers (see **OUR-20 Shop**). Numbers in `CoinsSettings` (config `coins`), tests in `CoinsTests`. The status pill and the state toast share the top bar's left
  part up to the Coins pill (`HudView.StatusAreaWidth`): the toast shows over the status pill, and on a narrow screen
  (16:9) both shrink so nothing runs under a currency pill.
- **OUR-29 Claim Rewards**: Wave Complete shows what the wave earned (Coins, Energy, Resort Value, the VIPs' on top),
  and the top bar keeps the old balances behind the card until the player taps **CLAIM REWARDS** (UI doc S4, Build doc
  §4.3 `WAVE_COMPLETE —player: Claim→`). `ResortGame.ClaimRewards()` adds all of it exactly once, then goes on as
  before: the VIP offer, the unlock offer, AWAITING_WAVE (the Upgrade phase stays unused). A claim in any other phase
  is refused, and the rewards wait on the card for as long as the player likes. `ContinueAfterWave()` is the same call
  under its older name. In the Tutorial scene the tutorial's own button still replaces it. Tests in `RewardClaimTests`.
- **Energy**: earned after every wave by its rating (Build doc drop [0, 1, 2, 3, 5], Perfect like 5★) and from a VIP
  group in the wave (a bigger table), shown in the top bar left of Resort Value. No cap, no regeneration over time. **SPEED UP**
  shows over a building whose queue is over the bottleneck threshold while the player has the Energy (3): its service
  time halves for 15 s of wave time, also for guests already seated, then it shows nothing more over that building
  until the next wave. The Sudden rush card also offers **Use 3 Energy** (Build doc §4.6, the third choice): the same
  one Speed Up of the rush building, right when the rush starts. Without enough Energy there is no button (a boost,
  never a gate). Numbers in `EnergySettings` (config `energy`) and `VipSettings.energyGainPerRating`; UI in
  `SpeedUpView` and `SuddenRushPromptView`. `EnergyTests` checks HR2: an active player without Energy reaches 5★ in
  every wave once the buildings are upgraded, and in waves 1–5 at level 1.
- **Area unlock (S9)**: the Pool (Relax) after wave 3 and the Bungalows (Ocean View) after wave 6 (`unlockAfterWave`
  in the config's buildings; 0 = on the island from the start). Right after that wave a card offers it before the next
  one (`ResortGame.UnlockOffer`, `AreaUnlockView`): "Adds: Relax demand · Includes: 1 Worker · Cost: 1,200 Coins" with
  UNLOCK / LATER. Unlocking adds the building with **one new Worker** on it, so there is still one Worker fewer than buildings,
  and its need joins the next waves. LATER (or Welcome Guests without an answer) leaves a grey construction site on the
  island; a tap on it offers the unlock again. Between waves only (WR6). An area that isn't unlocked never spawns its
  need (WR9). It costs `unlockCost` Coins (the config's buildings: Pool 1,200, Bungalows 2,500, Build doc §4.8). A
  player who is short still gets the card, with "Missing: 400 Coins" on the cost line and UNLOCK greyed
  (`UnlockResult.NotEnoughCoins`: `CanOfferUnlock` opens the card, `CanUnlock` allows the tap); LATER and the
  construction site work as before. The Upgrade phase stays unused, so tests that play many waves are not stopped by the offer.
  Right after the unlock the new building's **W** badge blinks and pulses for 4 s with a green "New Worker!" under its
  name (`BuildingView.ShowNewWorker`), and a toast says "Pool is open! +1 Worker". Moving that Worker away ends the
  blink early.
- **Managers**: one named specialist per building (Receptionist, Chef, Bartender, Lifeguard, Bellhop; `managerTitle`
  in the config's buildings). The building's sheet (tap it) offers **HIRE CHEF** between waves; a hired Manager makes
  the building serve `managers.serviceMultiplier` times faster (Build doc manager_multiplier ×1.2), with or without a
  Worker, in every wave, stacking with Speed Up. Never a requirement, one per building, stays put when Workers move.
  The island shows a gold **M** badge, forecast and needs panel add "+ Chef", and a toast says "Chef hired!". Off in
  the tutorial. Managers are MVP in the Build doc; the team pulled them in as a sprint ticket. Hiring costs
  `managers.hireCost` Coins (UI doc S5 e.g. 800); short of Coins the sheet still shows HIRE CHEF, greyed, with
  "Missing: 500 Coins" (`ManagerHireResult.NotEnoughCoins`). The Shop offers the same hire.
- **OUR-20 Shop**: where the Coins are spent, between waves only (WR6). **SHOP** in the forecast panel opens a card
  (`ShopView`) with one row per building on the island: **UPGRADE TO 5 SEATS** for the next level's price
  (`upgradeCost` in the config's building `levels`: 3 → 5 → 7 seats for 500 / 1,200 Coins, Build doc upgrade_cost) or
  MAX LEVEL, and
  **HIRE CHEF**. Short of Coins a button stays, greyed, with "Missing: 200 Coins". An upgrade
  (`ResortGame.UpgradeBuilding`, `UpgradeResult`, the same one the S5 card buys, see **OUR-53**) adds seats only: no
  speed (that is Energy) and no Resort Value (the docs give no number). The seat squares grow at once, a toast says
  "Restaurant: 5 seats now!", and the next wave
  seats more guests at a time. The card opens under the top bar, so the Coins pill changes in view; the wave closes
  it; the Tutorial scene hides SHOP (`GreyboxUI.ShopAvailable`). Coins only, no real money: the UI doc keeps
  "Shop / IAP" out of the prototype (design-conflicts row 14). Tests in `ShopTests` and `ShopScreenTests`.
- **Settings**: a gear in the top-right corner with Sound ON/OFF and PLAY TUTORIAL AGAIN (see [Greybox](#greybox))

**When working on a ticket, read its guide in [tasks/](tasks/README.md) first.** It holds the Build-doc rules,
numbers, where the code goes and the tests to write. Each continuing ticket has a `// OUR-xx` hook in
`ResortGame.Tick()`. Don't build other people's tickets as a side effect; ask if a task seems to need one.

## Source of truth

Mechanics, numbers and screen behavior come from the Google Docs (version IV). They are written in Slovak.
In-game strings and identifiers in them are English and go into code as-is.

- GDD: https://docs.google.com/document/d/1GA5ZrfYrmtqqby1wVPyE2eNXl7jFHgJTcp2hweQUoc0/edit
- Build doc (Prototype → MVP: state machines, wave/needs model, §4.8 parameter table, WR1–WR9, AC1–AC8):
  https://docs.google.com/document/d/10X2j8p_AwRmr4103MdLnX0faVNob0-8Sy5otXSyd6QA/edit
- UI screens S1–S9: https://docs.google.com/document/d/15Fl0n6qk64ITsSY-o66Ppj-vO_J84USLn_hisbE7i3U/edit
- Kickoff deck: https://docs.google.com/presentation/d/1HTw437iiV31J2T-4Cooc49EmVjhuKMZfXkHWuuNkRYA/edit
- Figma (look only): https://www.figma.com/design/whlebVoyEKoW4emX7kdR2B/Resort-Empire

A public doc can be read as plain text with `.../export?format=txt` (Docs) or `.../export/txt` (Slides).

**Figma vs. docs conflicts are decided by the designer, case by case.** Never resolve one silently.
Check [design-conflicts.md](design-conflicts.md). If your task hits an Open row, ask. If you find a new conflict, add
a row and ask.

## Design rules that shape code

- Pillars: calm decisions (no reflexes), never punish absence, cause → effect → investment, manage the system
  not individuals, a short session is a complete experience, growth is visible on the island.
- Non-goals: not idle (no passive income ticking, no coin collecting), not match-3/merge, not time-pressure
  stress, no 15-stat spreadsheets, never handle 30 guests by hand.
- **The word "idle" is banned** in code, assets and docs (project rules §6). The resting state is `AWAITING_WAVE`.
  `TerminologyTests` enforces this for `Assets/_Project/Scripts`.
- The wave pauses when the app is backgrounded (`WAVE_PAUSED`). Nothing progresses offline, nothing decays.
- Hard rules: Energy is an optional boost, never a gate. 5★/Perfect must be reachable without Energy (HR2).
  Moving a Worker is always free and instant (WR5). No upgrades during `WAVE_ACTIVE` (WR6).
- Every tunable number from the Build doc (`TUNING`, `e.g.`) goes into a ScriptableObject config, never into code.

## Code layout

| Assembly | Folder | Rules |
|---|---|---|
| `ResortEmpire.Core` | `Assets/_Project/Scripts/Core` | Pure C# simulation. No MonoBehaviours, no scene access. Deterministic `Tick(dt)`. |
| `ResortEmpire.Game` | `Assets/_Project/Scripts/Game` | MonoBehaviours, state machine driver, save/load. References Core. |
| `ResortEmpire.UI` | `Assets/_Project/Scripts/UI` | uGUI + TextMeshPro screens. References Core and Game. Reads state, sends intents. |
| `ResortEmpire.Editor` | `Assets/_Project/Scripts/Editor` | Editor-only tools. |
| `ResortEmpire.Tests.EditMode` / `.PlayMode` | `Assets/_Project/Tests/…` | NUnit. Core logic is tested in EditMode. |

Core/Game/UI expose internals to the test assemblies (`AssemblyInfo.cs`).

The core (`ResortGame`, `GameConfig`, `BuildingRuntime`, `WaveForecast`) and the planned wave model are described
in [simulation.md](simulation.md). Tunable numbers live in `Assets/_Project/Data/Config_Prototype.asset`.
`PrototypeConfigDefaults` (Editor) holds the Build doc baseline used to create that asset and in tests. A new
setting goes into the settings class, `PrototypeConfigDefaults` and the asset.

## Greybox

- `Scripts/Game/GameController` owns the `ResortGame` and ticks it.
- `Scripts/Game/Greybox/*` are the island views (`IslandView`, `BuildingView` with seats and Worker badge, `BoatView`).
  Seat and queue squares fill when the walking guests get there. The Core counts a unit as queuing the moment it
  arrives, so its BOTTLENECK can come before the island shows a queue. The island applies the Core's rule to the queue
  it shows (`GuestCrowdView.GetShownState`): BOTTLENECK only once more than `bottleneckThreshold` (4) guests stand in
  line there, RECOVERING only while someone still does; otherwise OK. So no "Queue growing!", red glow, warning toast
  or Speed Up comes early.
  A guest stays in a building at least its service time, also at the end of the wave: the last guests walk out one
  by one as they are served, not all at once when the Core finishes.
- The Wave Needs Panel rows shrink to stay above the Sudden rush card (`NeedsPanelView.ReservedBottom`, down to
  `NeedRowView.CompactHeight`). Relax and Ocean View have their own icons (`Icon_Need_Relax`, `Icon_Need_OceanView`,
  in the same white line style as the Figma ones).
- `Scripts/UI/Greybox/*` is uGUI built from code at runtime: the `GreyboxUI` root plus plain view classes (`HudView`
  today). New screens follow the same pattern; `GreyboxUI.SideArea` is reserved for the needs panel (OUR-37).
  All of it is meant to be replaced by Figma-based prefabs in the art pass.
- Settings: `SettingsView` puts a gear in the top bar's right corner (sprite from **Resort Empire → Greybox → Generate
  Settings Icon**). Its menu has Sound ON/OFF and PLAY TUTORIAL AGAIN, and the wave waits (`Time.timeScale = 0`) while
  it's open. `SoundSettings` (Game) keeps the sound choice in PlayerPrefs and applies it to `AudioListener.volume` at
  startup, so sounds added later follow it with no extra code. The game has no sounds yet.
- `Scripts/Editor/GreyboxSceneBuilder` (menu **Resort Empire → Greybox → Rebuild Greybox Scene**) regenerates the
  Game/Island/UI roots in `Game.unity`, then rebuilds `Tutorial.unity` from it. `GreyboxArtGenerator` makes the white
  placeholder sprites.
- Text uses only characters LiberationSans SDF has. No ★ ⚠ ⚡ or ellipsis glyphs.
- Island art: `Art/Island/Island_Main_Background.png` is the painted island with open sea added around it (640 px
  left, 1300 px right, 60 px on top), so it fills wide screens. The builder draws it at 112 px per unit, so the island
  fits left of the side panel and below the top bar. Everything on it is placed in picture pixels of the original
  756 × 1344 island (`GreyboxSceneBuilder.OnPicture`). Plots: Beach Bar on the upper beach, Hotel (Reception) on the
  hill to the left below it, Restaurant bottom left (both with name and Worker badge beside them, over the sea, since
  another building stands right above), Bungalows on the hilltop, Pool bottom right (mirrored, so it faces into the
  island). Bungalows and the Pool show as construction sites until they unlock. Each building is
  drawn about as wide as its plot (`GreyboxSceneBuilder.Plot`), so it hides little of the trees around it, and the
  seat plate is only as wide as its seats.
- Buildings use `Art/Buildings/Bld_<Name>_Lv1..3.png`. `BuildingView.levelSprites` swaps the picture when the building
  goes up a level, scaled to the same width (`levelSpriteWidth`) and no taller than `levelSpriteMaxHeight`, standing on
  `levelSpriteBottom` so a taller level grows upwards.
- Guests keep to the stone path (`GuestCrowdView.dockPath` and each `DoorSetup.path`): from the dock up to the plaza
  where the paths meet, then along the building's branch to its door. Between buildings and back to the boat they
  walk the same branches in reverse.
- Placeholder art: Kenney CC0 renders in `Art/Kenney/{City,Pirate}`, made with `Scripts/Editor/Art/ModelSpriteRenderer`
  (isometric 30°/45° orthographic bake, `ModelSpriteBake` shader, 3× supersampling, trimmed). To add more, import the
  model temporarily, call `ModelSpriteRenderer.Render(model, colormap, "Assets/_Project/Art/...png")`, set the PNG to
  Sprite (PPU 256), and delete the model again. Only PNGs go into the repo.

## Tutorial

Not in the design docs; the team added it to the sprint. It plays a short practice wave on the same island, explains
each step in a speech bubble with an arrow, and then opens the real game at wave 1.

- **Scenes.** `Game.unity` stays the first scene. `Tutorial.unity` is a copy of it plus a `Tutorial` root with
  `TutorialController`; **Resort Empire → Greybox → Rebuild Tutorial Scene** makes the copy again (Rebuild Greybox
  Scene does it too). Don't edit `Tutorial.unity` by hand; change `Game.unity` or the builder instead.
- **When it runs.** A build opens the tutorial on its first launch (`FirstLaunchTutorial`) until the player finishes
  or skips it; `TutorialProgress` remembers that in PlayerPrefs. **PLAY TUTORIAL AGAIN** in the settings replays it
  at any time, also during a wave. The Tutorial scene hides the settings gear (`GreyboxUI.SettingsAvailable`): SKIP
  TUTORIAL sits in that corner.
- **Coming back.** Before the Tutorial scene opens, the player's game is parked in memory (`ParkedGame`), frozen like
  the Build doc's WAVE_PAUSED: nothing progresses, nothing gets worse. The Game scene's `GameController` picks it up
  again instead of starting a new game (`IsResumed`), and `GuestCrowdView.CatchUp` walks the guests who had arrived
  straight back into their buildings. The tutorial's last button then says **BACK TO MY RESORT**. Nothing is saved to
  disk yet (save/load is on the roadmap), so quitting the app still starts over. In the Editor, Play starts whichever scene is open, so open
  `Tutorial.unity` (**Resort Empire → Open Tutorial Scene**) to play it. **Resort Empire → Reset Tutorial Progress**
  forgets that it was played.
- **Steps.** `TutorialScript` (Core) lists the steps and what each waits for: NEXT, a Worker move, Welcome Guests, a
  building falling behind, the wave end. It follows the game, so starting the wave early skips ahead. The wave pauses
  (`Time.timeScale = 0`) while a bubble explains something during it, and while it waits for the overload fix.
- **One thing at a time.** While a step asks for a Worker move, only the building the bubble points at opens its
  Worker sheet (`TutorialScript.AllowsWorkerSheet`, applied through `GreyboxUI.CanOpenWorkerSheet`); a tap on another
  building shakes the bubble. Welcome Guests stays greyed until the first Worker move is done (`GreyboxUI.CanStartWave`).
- **Practice wave.** `Assets/_Project/Data/Config_Tutorial.asset` (`TutorialConfig`, defaults in
  `TutorialConfigDefaults`): 9 Rooms, 9 Drinks, 9 Food over 40 s, played with the prototype config's rules. Whichever
  building has no Worker falls behind at about 36 s, and a Worker turns it to "catching up" at once.
  `TutorialConfigTests` checks that for both config assets, so retuning either one can't quietly break the tutorial.
- **Look.** `TutorialView` draws the bubble, the curved arrow, the pulsing frame and SKIP TUTORIAL on its own canvas
  above the greybox UI. `TutorialLayout` places the bubble beside its target, clear of the other buildings and panels.
  Bubble texts live in `GameText`. The arrow and frame sprites come from **Resort Empire → Greybox → Generate Tutorial
  Sprites** (shapes in `TutorialArt`); the host is a baked guest character.

## Driving Unity from the command line

The project includes `com.unity.pipeline`, so Unity's `unity` command-line tool can control a running Editor:

```bash
unity status --until-ready --project-path <project>       # is the Editor ready?
unity command script eval --file <file.cs>                # run C# in the Editor
unity command console status                              # compile errors / console counts
unity command test run --mode all --filter ResortEmpire --filter-type assembly
unity command test status                                 # PlayMode results arrive async
```

- Edit scenes, prefabs and ScriptableObjects through the live Editor (`script eval`), not by hand-editing YAML.
- On Windows PowerShell, pass C# with `--file` rather than `--code`: PowerShell 5.1 mangles embedded quotes.
- After adding or changing scripts, the Editor recompiles and reloads. A command sent during the reload can drop
  ("closed the connection"). Wait with `unity status --until-ready`, then check whether it ran before repeating it.
- Pass `--project-path` (or `UNITY_PROJECT_PATH`) when more than one Editor might be open.
- **Play mode from the command line freezes at frame 1 while the Editor window is unfocused.** Before
  `editor.playmode start`, run `unity command editor set_auto_tick` and
  `unity command editor.playmode set_run_in_background`. Prove frames advance with
  `unity command job wait -- --condition '{"member":"UnityEngine.Time.frameCount","op":"changed"}'`.
  Afterwards turn both off again (`--enabled false`).
- For screenshots, set the Game view to the Figma frame first:
  `UnityEditor.PlayModeWindow.SetCustomRenderingResolution(1704, 786, "Figma 852x393 @2x")` via `script eval`,
  then `unity command capture game_view --output-path <png>` (source=screen; camera captures mis-scale overlay UI).
- In editor scripts, load assets *after* `EditorSceneManager.OpenScene`: opening a scene unloads unused assets,
  and references loaded before it get saved as missing.

## Before you finish a task

- The Console has no errors (`console status` → `compilationFailed: false`, `consoleErrors: 0`).
- EditMode and PlayMode tests pass.
- `git diff` only contains what the task needs. Revert incidental `ProjectSettings/` churn you didn't intend.
