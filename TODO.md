# TODO.md
Development task list for Apoapsis 2. Check off items as they are completed so Claude Code can track progress.

---

## Gameplay

- [x] **Orbital transfer tuning** — transfers are too difficult even on early levels. Tune gravity coefficients, SOI sizes, and velocity cap to make first-moon transfers more forgiving. Iterate on sandbox level.
- [ ] **Play test all levels, consider advanced levels wrap around the planet** — play through every level; consider whether later levels should distribute moons, coins, and hazards around the full circumference of the planet rather than grouping them in clusters, so the player has to work their way around it

---

## UI & UX

- [x] **Win state screen** — display on level complete with score, stars, coins collected, next level and replay buttons
- [x] **Crash state screen** — display "Crashed" message with retry and quit options
- [x] **Lost in Space state screen** — display "Lost in Space" message with retry and quit options
- [x] **Pause menu** — resume, restart level, quit to level selection
- [x] **Restart** — restart current level from pause menu and failure screens
- [x] **Game intro / title screen** — neon arcade aesthetic, transitions to level selection
- [x] **Level selection screen** — chapters with ~15 levels each, planet-colored spheres, high score, star rating, locked/greyed out states
- [x] **Swipe on menu** — swipe left/right to navigate between title and chapter screens in the menu carousel
- [x] **Improve pause menu** — pause is now a slim banner at the top matching the win/lose banners (lighter darkener, score shown in the banner, RESUME / RESTART / QUIT in one row); the pause button matches the thrust buttons, sits inside the safe area, and is hidden while a win/lose banner is up
- [x] **Level complete menu shouldn't block play** — level complete is now a slim banner at the top (replacing the score, which moves into the banner) with no screen darkener, so the player can keep flying after the initial win condition to collect the remaining coins and achieve a perfect
- [x] **Interactive tutorial** — level 1-1 walks the player through aiming (swipe), launching, reaching the moon, short orbit burns, completing the orbit and collecting all coins; each step advances when the player does it. Shown until 1-1 is completed or skipped once (Apoapsis → Reset Tutorial in the editor to replay)
- [x] **Dedicated thrust button** — visible up-arrow thrust buttons bottom left and bottom right replace the old invisible touch regions
- [x] **Polish tutorial** — drag hint sits just above the ship, new "line up your launch" step that keeps thrust locked until the launch line passes through the sphere of influence but clear of the moon, an 8 second read pause one second after lift-off, and steps no longer move backwards after launch
- [x] **Two-level tutorial** — level 1-2 now has two moons and its own tutorial: orbit a first moon (same aim line, ring and thrust-button indicators as 1-1), then a transfer burn step that shows when to thrust toward the second moon, then orbit it
- [x] **More in-level menu polish** — the glow frame around the pause, level complete and crash / lost in space banners is now the same thickness on every visible side, with the top margin matched to it

---

## Graphics & FX

- [x] **Crash explosion FX** — particle effect on rocket destruction
- [x] **Rocket asset** — rocket sprite with neon arcade aesthetic
- [x] **Rocket engine FX** — neon exhaust effect while thrusting
- [x] **Rocket trail** — fading neon trail following ship path, doubles as trajectory visual aid
- [x] **Planet textures** — procedural shader with 10 body styles
- [x] **Procedural coin visuals** — glowing emissive geometry with pop FX on collect
- [x] **Procedural hazard visuals** — asteroids and satellites procedurally styled
- [x] **Rocket neon bloom/glow** — integrated with procedural aesthetic
- [x] **Lose condition animations** — on a crash the camera zooms in a little on the crash site; on lost in space the rocket keeps drifting away, slowing down, while the camera zooms out and follows it
- [x] **Orbit animations** — completing an orbit throws a shower of twinkling star sparkles off the moon in the moon's color

---

## Hazards

- [x] **Satellites** — smaller bodies orbiting moons, no SOI, crash on contact, dynamic timing obstacle
- [x] **Meteors / Asteroids** — random entry from sides and top, can achieve orbit around moons, destroyed on collision with each other or moons
- [ ] **Additional hazards for later chapters (later)** — black holes, moving planets, debris fields, laser barriers, gravity reversal zones, timed levels, orbital decay, moon instability
- [ ] **Enemy / predator ideas (later)** — heat seeking missiles, turrets, interceptor drones, patrol satellites, space jellyfish
- [ ] **Antagonist rocket (later)** — AI opponent or ghost replay

---

## Level Framework

- [x] **Configurable level system** — data-driven level definitions, easy to author new levels
- [x] **V1 target: 45 levels** — 3 chapters of 15 levels each
- [x] **Sandbox / demo level** — designated staging level for testing all new components

---

## Audio

- [ ] **Music** — synth-heavy arcade tracks, ideally one song per chapter
- [x] **Finish all SFX** — coin, crash, near miss, thrust loop, orbit achieved, level complete, perfect, lost in space, and menu carousel transition are all wired up
- [x] **Thrust SFX** — looping engine audio with a short fade in/out to avoid clicks, silenced while paused
- [x] **Lost in Space SFX** — plays when the rocket leaves the play area
- [x] **Crash SFX** — plays on rocket destruction
- [x] **Coin collect SFX** — plays on coin collect
- [x] **Adjust audio levels** — a master volume halves the overall level, and per-clip scales balance the SFX against each other (coin and crash quieter, near miss boosted); the menu transition sound follows the master volume

---

## Mobile & Platform

- [x] **Haptics** — haptic feedback for thrust, coin collect, crash, orbit achieved, level complete
- [x] **Headless terminal builds** — build and deploy without opening Xcode or Unity GUI
- [x] **iOS build & deploy via Fastlane** — CLI/CI approach
- [x] **GitHub streamlined workflow** — claude-notes branch, protected main, scoped PAT
