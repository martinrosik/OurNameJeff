# Later sprints (not in OUR Sprint 2)

Features the Build doc and UI doc define for the prototype that aren't in this sprint. The key rules are listed
so whoever picks them up starts from the right numbers. All numbers are TUNING and go in the config asset.

## Wave Satisfaction and stars (Build doc §4.4)

- Satisfaction is collected during the wave. The Wave Needs Panel shows it live from the guests that walked out (design-conflicts row 4); the rating is given on Wave Complete.
- Per need unit: delay ≤ `patience_grace` 10 s → 100 %. It then falls linearly to `unit_floor` 25 % at 30 s, and
  stays at 25 % after that. Delay = arrival → served minus a staffed service time, so slow service without a Worker
  counts too (design-conflicts row 13).
- Wave Satisfaction = max(`wave_floor` 40 %, weighted average). Ocean View weighs 1.5 (others 1.0).
- Stars: 1★ 40 % · 2★ 55 % · 3★ 70 % · 4★ 80 % · 5★ 90 % · Perfect 100 %. The worst result is 1★, never zero.
- Hard rule WR1: `unit_floor < wave_floor < 3★ threshold`.

## Coins, Energy, Resort Value (Build doc §4.6, §4.8)

- Coins = units served × `coins_per_unit` 16 × multiplier (1★ 0.4 · 2★ 0.6 · 3★ 0.8 · 4★ 1.0 · 5★ 1.2 · Perfect 1.3).
  Paid on "Claim Rewards".
- Energy is **built** (top bar, Speed Up over an overloaded building, drop by rating, VIP drop; see
  docs/development.md). Still missing: earning Energy from a voluntary rewarded video, and offering it when the player
  has too little for Speed Up (the button simply doesn't show today).
- Resort Value only ever grows (status/prestige). Its amounts aren't defined in the doc yet.
- Coins go in the top bar of S1, left of Energy.

## Sudden rush (Build doc §4.6)

Wave 2 only, at 45 s: +6 units over 10 s at the building that has **no Worker** at that moment, so moving a Worker
always solves it. A prompt inside S2 offers "Move Worker here / Use Energy / Ignore". The wave doesn't pause, and
the forecast doesn't show it.

## Upgrades (S5) and unlocks (S9) (Build doc §4.8)

- **Upgrades**: seats 3 → 5 → 7 (the level data already exists in the config), costing 500 / 1,200 Coins.
  **Only between waves** (WR6). S5 suggests the building that was overloaded longest (AC6): the card is built
  (OUR-51, `UpgradeSuggestionView`), with the seats before/after (OUR-52), and UPGRADE NOW raises the seats
  (OUR-53). Still missing: paying the cost in Coins (OUR-19), see docs/development.md "OUR-53".
- **Unlocks**: built (see docs/development.md "Area unlock"), but **free**. Still missing: the Coins cost, Pool 1,200
  and Bungalows 2,500 (Build doc §4.8). Whoever adds Coins: put the cost into `BuildingDefinition`, refuse the unlock
  in `ResortGame.CheckUnlock` without enough Coins (a new `UnlockResult`), spend them in `UnlockBuilding`, and show
  the cost instead of "Cost: Free" in `AreaUnlockView` (`GameText.UnlockCostFree`).
- **Managers**: built (see docs/development.md "Managers"), but **free**. Still missing: the Coins cost (UI doc S5
  e.g. "Hire Bartender — 800 Coins"). Add it to `ManagerSettings`, refuse in `ResortGame.CheckHireManager` without
  enough Coins (a new `ManagerHireResult`), spend it in `HireManager`, and show it instead of "Free" in
  `GameText.HireManagerOption`.

## Pause and save (Build doc §4.3, AC5)

`WAVE_PAUSED` when the app goes to the background: every timer frozen, nothing progresses or decays while away.
Save the full wave state, so the player resumes exactly where they left off, even after the app is killed.

## Balance check (Build doc §4.8, WR7/WR8)

The economist's `wave_sim.py` simulates a passive player: one Worker placement, no moves, no upgrades, no Energy.
- **WR7:** from wave 3 (except debut waves 4 and 7), the passive player must **not** reach 5★.
- **WR8:** a fully upgraded resort must reach 5★ in every wave without Energy.
- Expected passive results with the doc numbers: Perfect, 4★, 4★, Perfect, 4★, 4★, 5★, 3★. Passive Coins come to
  about 1,900 for waves 1–3 and about 3,900 for waves 4–6.
- Worth a C# port with an Editor menu once satisfaction exists.

## Full result screen (S4)

OUR-40 shows the basic "wave complete" moment. The full S4 adds stars, Wave Satisfaction %, rewards, "What went
well / Needs improvement", and a few unhappy guests leaving (the number depends on the rating; it has no effect on
the next wave).
