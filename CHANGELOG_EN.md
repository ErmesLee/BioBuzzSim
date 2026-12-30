# BioBuzzSim Release Changelog

Author: **LGXXXXXX**  
Season: FIRST Tech Challenge (FTC) 2026–2027 **BIOBUZZ™**  
Featured Robots: Team 19705 WXYZ · **VESPA Gen-1** / **VESPA Gen-2 "TORNADO"** / **Ri3D**

*(Chinese version: [CHANGELOG.md](CHANGELOG.md))*

---

## v1.2.2 (2026-12-30 · Current)

### Blender Championship Venue & 1:1 Field Fixture Overhaul · URP Lighting Upgrade
- **Championship Gymnasium & Event Hardware**: Rebuilt the entire venue in Blender with structural steel I-beam pilasters, clerestory windows, 4-chord 3D aluminum box trusses and 15 industrial high-bay LED fixtures, a twin-cable overhead jumbotron, a pleated scoring table (dual live FTC Live Scoring monitors, FMS router, referee tablet, and status stack light), Red/Blue driver stations with REV Driver Hub docks and LED strips, galvanized steel bleachers with handrails, and catenary crowd stanchions.
- **1:1 High-Detail Official Field Structures (Zero Physics Regression)**: Upgraded the center A-Frame, AndyMark-style perimeter walls, ribbed Red/Blue scoring trays, all four Flowers, and both Hive mechanical hubs with slotted 80/20 aluminum extrusions, 45° chamfered anodized gussets, stainless bolts, brass bearing collars, and chrome-rod linear dampers. All upgrades replace visual meshes only while preserving every calibrated PhysX collider untouched.
- **URP Post-Processing, Indoor Reflection Probe & Native Material Baking**: Repaired `BioBuzzVolumeProfile` with ACES Tonemapping, subtle Bloom, Color Adjustments, and Vignette, and added an indoor `Arena_ReflectionProbe` so aluminum extrusions, chrome hardware, and all three robots reflect the real gymnasium; baked all imported Blender materials into standalone native `URP/Lit` `.mat` assets for rock-solid standalone Windows builds.
- **Documentation**: Updated the bilingual `README` PedroPathing example with the verified 3-Hive-Tip Red 2 partner routine and refreshed the arena preview screenshot.

---

## v1.2.1 (2026-12-30)

### Custom Coordinate Origin in Autonomous Planner & PedroPathing Export
- **Team-Configurable Coordinate Origin & Axis Rotation**: Added a Coordinate Origin panel to the Autonomous Planner supporting **SW Bottom-Left PedroPathing (`0..144"`)**, **Field Center (`-72..+72"`)**, all four field corners, and arbitrary custom `X / Y / θ°` axis rotation to match any team's odometry convention.
- **Quick Zeroing & Live 2D Axis Gizmo**: Added one-click **Origin = Pt**, **Zero At Start** (zeros both position and axis angle at `START_POSE` so it exports as `(0, 0, 0°)`), and **Shift + Left-Click** directly on the 2D field map; the canvas renders the live `(0, 0)` origin ring and `+X / +Y` arrows.
- **End-to-End Transform & Backward Compatibility**: Changing the origin keeps physical robot positions fixed on the arena while automatically transforming waypoint `X / Y` numeric inputs and exported **PedroPathing `PathBuilder` Java** poses/headings (with an `Origin:` metadata header); existing `v1.2` JSON plans import seamlessly.

---

## v1.2 (2026-12-29)

### Dual-Robot Autonomous Planner, PedroPathing Java Export & Deep Stability Overhaul
- **Red Alliance 2D Bezier Autonomous Planner**:
  - Plot paths directly on the 2D field map with draggable Bezier handles and heading arrows, or type exact coordinates, angles, start delays, dwell times, and fire durations. Supports Red 1 and optional Red 2 partner coordination using any of the three robots.
  - Separated scoop control into independent 3-state actions (Keep / Down / Up) for both transit and waypoint arrival, composable with intake, auto-aim, firing, and outtake.
  - Added 2D timeline playback with dual-robot minimum-gap collision detection, plus live 3D PhysX runs in both **30s Auto Sandbox** (with playback speed control) and **2:30 Full Match** (0:30 Autonomous transitioning directly into 2:00 TeleOp).
  - Supports one-click clipboard JSON import/export for sharing routines and one-click export to standard **PedroPathing `PathBuilder` Java code** in FTC 0–144 in coordinates.
- **3-Robot Flower Scooping & PhysX Overhaul**:
  - Recalibrated scoop blade angles, guide widths, and clearance beneath the 12.5 cm Flower middle cage across all three robots (verified 4/4 clearing across all 4 Flowers on every robot) and re-applied Flower rim collision ignores across variant swaps and LAN toggles.
  - Fixed Ri3D muzzle self-collision on launch, flywheel spin-down during 3-2-1 countdown and Auto-to-TeleOp transition, wall-clipping on front eject/shake-off, angled Flower scoop guard snaps, and G407 false positives on stacked Flower Pollen.
  - Aligned 30s Auto Sandbox scoring strictly with official FTC 2026–2027 BIOBUZZ Table 10-2: Autonomous scores Leave (+3), Auto Park (+5), and Hive Tips (+20) only, keeping Raised Cell and Garden strictly as End-of-Match bonuses.
- **UI, Match State, LAN 2v2 & Gen-1 Alliance Plates Hardening**:
  - Fixed wall-stall timeout and tight U-turn/in-place rotation deadlocks in the path follower, numeric text-field `Enter / Esc` focus glitches, countdown Pause-to-Resume skip, frozen ghost balls when deactivating slots, mid-match 2v2 disconnect slot cleanup, and Japanese localization typos.
  - Added switchable Red/Blue `19705` alliance plates to the `VESPA_19705_Robot` prefab so dynamically spawned Blue Gen-1 robots display FTC Blue plates automatically.

---

## v1.1.1 (2026-12-26)

### Per-Robot Real-Code Default PS5 Keybinds (VESPA Gen-1 vs VESPA Gen-2)
- **Independent Per-Robot PS5 Keybind Profiles**: Switching robots automatically loads that robot's authentic Team 19705 TeleOp PS5 layout (keyboard remains empty by default; every action remains rebindable):
  - **VESPA Gen-1** (`VespaGoBildaTeleOp.java`): `L2` Intake, `R2` Fire, `L1` Outtake (highest priority), `D-Pad ↓/↑` Scoop, `D-Pad ←/→` Flywheel `±50 RPM`, `×` Toggle Auto-Aim, `Create` Toggle Field/Robot-Centric, `L3` Reset Heading + Auto-Aim (guarded against `L3+R3`); `Slow Mode` defaults to unbound.
  - **VESPA Gen-2 "TORNADO"** (`VespaIIMatchTeleOp.java` V3.00): `L2` Intake, `R2` Fire, `L1` Outtake (`L1 && !R2`, does not interrupt active firing), `D-Pad ↓/↑` Scoop, Hold `□` **Auto-Face** drive alignment, `R1` Reset Heading + Auto-Aim (with V3.00 `!R2` & idle-stick `< 0.08` safety guard); `×`, `D-Pad ←/→`, `Create`, and `Slow Mode` default to unbound since V3.00 runs continuous distance-LUT auto-aim and Field-Centric drive (switching into Gen-2 restores both ON cleanly; the physical robot's match-halting `○` E-Stop is intentionally omitted to avoid accidental sim lockouts).
  - **Ri3D** (72h fixed forward shooter): `L2/R2/L1`, `D-Pad ↓/↑` Scoop, `D-Pad ←/→` `±50 RPM`, `Create` Drive Mode, `L3` Reset Heading; Auto-Aim, Auto-Face, and Slow Mode default to unbound.
- **Keybinds UI Upgrade**: Added a dedicated rebindable **Auto-Face Drive** row (balanced 10×10 grid with full DualSense UI navigation), live active-robot badge in the Keybinds header, and per-robot Reset Defaults.

---

## v1.1 (2026-12-26)

### Three Playable Team 19705 Robots · V3.00 TeleOp & Ballistic Recalibration · Unconventional G407 · Multi-Resolution
- **Three Playable Team 19705 WXYZ Robots & Material Craftsmanship**:
  - Added **VESPA Gen-2 "TORNADO"**: triple `104.6 mm` flywheels, Axon `48°–78°` adjustable hood, `±260°` zero-dead-zone turret, and 1:1 **V3.00** competition code port (Pedro-calibrated `2.16 / 1.75 m/s` & `332°/s`, 8-anchor distance-to-RPM LUT with live D-Pad `±50` trim, `0.15 s` Block/PTO gate delay, single-motor full-hopper stop, and Hold-`□` **Auto-Face**); trimmed the loose protruding CAD battery wire, removed duplicate static red plates, and slotted swappable Red/Blue `19705` plates directly into the real `Part 65` holders.
  - Added **Ri3D** (72-hour laser-cut birch plywood build): removed the 4 unused rear slides to match the real competition build, fixed scoop stow pose & crisp birch/REV Hub geometry, and modeled its zip-tied fixed `60°` dual-flywheel forward shooter and `304 mm` servo-string retractable ramp.
  - Separated CNC carbon fiber, birch plywood, 3D-printed PLA, aluminum, and dual REV Hub finishes across all 3 robots; unified all side plates to Team 19705's authentic VESPA Gen-1 Varsity CAD typography; animated spinning Mecanum wheels, countershafts, Pinpoint omni wheels, flywheels, path rollers, and block gates; retired seasonal Christmas decor as a `v1.0`-exclusive edition.
- **3-Robot PhysX Ballistics, Nectar Shake-Off & Mecanum Kinematics**:
  - Aligned hood & trajectory solvers step-for-step with Unity 6 PhysX linear drag (`linearDamping = 0.25`): slashed Gen-2 peak arc height by ~60 cm (`1.80–1.86 m` apex with `0.000 m` landing error across `0.95–2.22 m`), tuned Ri3D to `5.75 m/s` for a continuous `1.20–1.75 m` Red-side scoring window, and verified all 3 robots live against the 3D Hive colliders.
  - Added realistic inertial release for jammed intake `Nectar` on Gen-2 / Ri3D: holding `L2` keeps it pinched, while releasing `L2` and reversing, braking sharply, strafe-shaking, or whip-turning lets it slip/fling loose naturally (`L1` Outtake remains instant).
  - Recalibrated diagonal/turning Mecanum speed and fixed zero-friction skid materials on the new robot prefabs.
- **Official Unconventional FTC Rule G407 & `3.0 s` Momentary Grace**:
  - Counted balls resting on the robot roof/upper frame, wedged deep inside the chassis cavity, jammed `Nectar` at the intake, and floor balls sealed inside a closed corner triangle (`<= 4.5 cm` gap on both walls) toward the 4-element G407 limit across Solo and LAN 2v2 (zero extra wire bytes).
  - Aligned grace windows to the official FTC BIOBUZZ Glossary **`MOMENTARY ≈ 3.0 s`** threshold (verbal warning alarm only under 3 s; Major Foul `+20`, 3 s repeat fouls, and Yellow/Red Cards beyond 3 s).
  - Removed the upper-center referee popup banner so arena sightlines remain unobstructed while preserving flashing bottom-bar overload counters, card badges, and referee audio.
- **Multi-Resolution Display, First-Launch Splash, Full Gamepad UI & 9 Bug Fixes**:
  - Added first-launch 6-language splash screen and **Exclusive Fullscreen / Borderless Fullscreen / Windowed** modes with multi-resolution selector.
  - Verified full PS5 DualSense navigation across all 11 screens, dropdowns, and inputs; fixed 9 gameplay/LAN bugs including Gen-2/Ri3D full-hopper sensor thresholds, LAN 2v2 non-slot-0 settings, client reset guards, and Ri3D aim HUD sync.

---

## v1.0 (2026-12-25)

### Official Christmas Launch · Team 19705 Red-Black UI · Seasonal Easter Eggs
- **Team 19705 WXYZ Crimson & Obsidian UI Theme**: Restyled the Main Menu, Match Setup, Settings, docked Pause/Summary, and 2v2 LAN Lobby into deep obsidian-black panels with Team 19705 crimson controls while preserving authentic FTC Blue alliance visuals across the broadcast scoreboard and LAN Blue slots.
- **Christmas Seasonal Easter Eggs (Auto-ON Dec 24–26, `F12` toggle anytime)**:
  - Four corner pine Christmas trees with glowing star toppers, spiraling ornaments, and wrapped gifts outside the 12×12 ft perimeter;
  - 36 twinkling four-color fairy lights hugging the outer rim of the perimeter walls;
  - Snug Santa hats perched on the scoring-table monitor corners (zero floating, zero robot interference);
  - Gentle stadium snowfall particles and synthesized 44.1 kHz *Jingle Bells* chime on Hive tips;
  - **2026-12-25 Launch-Day Exclusive**: Launching on Christmas Day 2026 triggers a localized day-one thank-you welcome banner, 3-wave festive star fireworks, and a *We Wish You a Merry Christmas* bell fanfare.
- **Standalone Build Hardening & Public Release**: Fixed stripped URP `Unlit` shader crash when joining or switching slots in standalone Windows builds and fixed Host initial active-slot ordering; first official **v1.0** standalone Windows binary published on GitHub Releases.

---

## v0.3.3 Beta (2026-12-24)

### LAN Up-to-2v2 PK, Stutter-Free Networking & Faster Turning
- **LAN Up-to-2v2 Selectable Slots**: 1 host + up to 3 clients; anyone in the room can click any open **Red 1 / Red 2 / Blue 1 / Blue 2** slot to switch sides. The host can start only when both alliances have at least one driver (`1v1` / `2v1` / `1v2` / `2v2`). Each robot gets its own spawn (clear of Flowers and Park tiles) and 4 preloaded Pollen, and a floating beacon marks your own robot in LAN matches. G407 is tracked per robot and rolled up into alliance Yellow/Red Cards; each parked robot scores `+5` (up to `+10` per alliance in 2v2). LAN protocol bumped to `v3` — all PCs must run the same version.
- **Stutter-Free LAN Overhaul**: Per-frame client interpolation with linear/angular velocity extrapolation; disabled rigidbody interpolation and colliders on client replicas; silenced periodic multicast/broadcast during matches (removing Wi-Fi DTIM latency spikes); 50 Hz physics-locked delta ball snapshots (~335 bytes/frame in 2v2); zero-GC receive buffers and instant input-edge packets.
- **Faster Turning**: Re-calibrated against `Vespa-12.0-Super` Mecanum geometry — max in-place spin rate raised from `285°/s` to `370°/s`, angular accel/decel from `24 / 30` to `42 / 50 rad/s²`.
- **LAN Lobby Layout Fix**: Fixed the Start Match button overflowing past the card edge.

---

## v0.3.2 Beta (2026-12-24)

### Settings Language Dropdown, Field Accuracy & Multi-Robot Prep
- **MoSim-Style Language Dropdown**: Removed the Main Menu top-bar language button and upgraded **Settings → Display → Language** into a clickable 6-language dropdown popup (active `✓` marker, mouse & PS5 DualSense navigation, click-outside / `○` / `Esc` dismiss).
- **Authentic A-Frame Floor Surface**: Per Assembly Guide Section 8.13 (`Under Tile Strips` sit underneath the foam tiles during Event Field Setup), removed both visible on-mat `UnderTileStrip` bars while retaining both authentic `FrameFootBar` channels.
- **Multi-Robot Ready Main Menu Badge**: Simplified the top-left watermark to `FTC BIOBUZZ · TEAM 19705` (removing `VESPA`) in preparation for additional robots.

---

## v0.3.1 Beta (2026-12-24)

### 6-Language Live Localization (i18n) & Korean Fallback Font
- **6-Language Live Hot-Swap**: Added zero-dependency `BioBuzzLocalization` covering **Simplified Chinese, English, Traditional Chinese, Spanish, Japanese, and Korean**, with first-launch OS language auto-detection and persistent `PlayerPrefs` saving.
- **Zero-Tofu Korean Hangul Fallback & Full Coverage**: Added Windows native `MalgunDynamicOS.asset` (`Malgun Gothic`) as a second dynamic fallback in `BioBuzzTextSettings.asset`, ensuring crisp glyph rendering across all 6 scripts; localized all menus, HUD elements, G407 referee alerts, LAN lobby statuses, keybind labels, post-match summaries, and in-game changelog cards.
- **Full Bilingual Docs**: Added complete Simplified Chinese and English `README.md` / `README_EN.md` and `CHANGELOG.md` / `CHANGELOG_EN.md`.

---

## v0.3 Beta (2026-12-24)

### Serverless LAN 1v1 Red vs Blue PK
- **60 Hz Host-Authoritative UDP Engine**: Added `BioBuzzLanManager` where the Red Host runs authoritative PhysX physics for 2 robots, 2 Hives, and all 56 balls (~632-byte world snapshots), while the Blue Client streams 60 Hz PS5/keyboard input with packet-loss-immune monotonic edge counters and receives a 4-entry reliable EventRing for synchronized sounds and referee alerts.
- **Minecraft-Style LAN Auto-Discovery + Manual IP Fallback**: Added a MoSim-style `LAN 1v1 PK Lobby` with full PS5 navigation using IPv4 Multicast (`224.0.2.69:47778`), per-NIC subnet broadcasts, and ephemeral active discovery queries to automatically list rooms on the same Wi-Fi/hotspot (with multi-NIC deduplication preferring `192.168.x.x` LAN IPs and live ping), alongside manual IP (port `47777`) and `127.0.0.1` loopback fallback.
- **Authentic Blue Alliance VESPA Sign Plates**: Preserved Team 19705's original red-and-aluminum chassis on the Blue robot while swapping only the slide-in side plates to FTC Blue `19705` (`VESPA_BlueSignOverlay.asset`), spawning symmetrically on the Blue side with 4 preloaded Pollen, `BlueHive` targeting, and Blue Driver Station / Follow views.

### Official FTC Audio, Bilateral G407 DQ & 6-Language Localization
- **Official FTC Arena Sounds**: Integrated 6 classic FTC match cues — 3-2-1 English voice countdown, TeleOp 3-bell start, 0:30 Endgame whistle, and 0:00 match-end buzzer (synchronized across Solo and LAN Client).
- **Bilateral Scoring & Instant Red Card DQ**: Added symmetric Red/Blue scoring (Hive Tip `+20`, Raised Cell `+2`, Garden A1/F6 `+1`, Loading Zone Park A5/F2 `+5`) and independent G407 referees awarding `+20` to the opponent; in **2:00 Red vs Blue PK**, a second Yellow Card triggers an **instant Red Card DQ loss**.
- **Credits & Open-Source Attribution**: Added Team 19705 WXYZ attribution and Gemini 4 Neon AI co-development credits in Credits & `README.md`.

---

## v0.2.2 Beta (2026-12-24)

- **1:1 Official Center A-Frame & Hives**: Rebuilt the splayed `49.46 × 38.95 in` Center A-Frame (`43.95 in` pivot) and `20.0 × 14.0 × 11.625 in` pentagonal Red/Blue Hive Cells (`18.8 in` gap, 7 Pollen across floor) per Competition Manual Section 9.6 and Assembly Guide V1.0.
- **Flush Pentagonal Back Skin**: Added `PentagonalBackSkin.asset` and convex collider to replace the old rectangular back panel, eliminating protruding corners.
- **Recalibrated 1:1 Torque Balance & Drag-Compensated Auto-Aim**: Retuned `HivePivotBalancer` (`0.474 N·m` hold torque, `0.11` linear damper, `0.004` friction) and upgraded `VespaTurretAndShooter` to target the 34° open mouth throat with closed-form linear aerodynamic drag compensation (`linearDamping = 0.25`) — 9/9 live PhysX verification tests passing.

---

## v0.2.1 Beta (2026-12-23)

- **Dual-Sensor 4-Ball Full Protection**: Ported `disF`/`disB` `40 ms` debounce and `0.50 s` confirmation from `VespaBallSubsystem.java` and `VespaGoBildaTeleOp.java`; halts intake while holding `L2` at 4 balls, reverse-ejects jammed 5th balls on `L2` release, lights green HUD full-lock, and refines 6-slot CAD ball centers to zero clipping.
- **44.1 kHz Procedural Audio Suite & Master Volume**: Added `BioBuzzAudioManager` (23 synthesized robot/arena/56-ball collision clips with dedicated 4+2 voice pools) and a persistent Master Volume slider.
- **PS5 `L3` Real-Robot Alignment & 6 Audit Fixes**: Mapped single `L3` to reset default Red Field-Centric heading + Auto-Aim (with `L3 + R3` guard), added true `Time.timeScale = 0` pause freeze, heading/turret reset on restart, and unified multi-gamepad UI polling.

---

## v0.2 Beta (2026-12-23)

- **Pure Newtonian Hive Tipping**: Replaced hard count triggers with continuous PhysX gravity torque & bistable damping (7P, 3N+2P, and 7+1 back-wall saddle stay upright; 8P floor and 3N+3P tip for `+20`).
- **Closed-Loop 4-Bar Flower Scoop & Anti-Clip**: Exact YZ two-circle linkage (`0.000 mm` pin error), sealed Flower rear walls, `ContinuousDynamic` ball physics, and Hive-frame / green-tube sweep protection.
- **Real-Code Drivetrain & Official G407 Penalties**: Calibrated `13:1` belt ratio (`461.5 RPM`, `2.06 m/s`) and L1 power normalization from `Vespa-12.0-Super`, plus 6-ball physical channel (`408.8 mm`) with G407 Major Fouls (`+20`), 3 s repeat fouls, and Yellow/Red Cards.
- **Full PS5 Menu Navigation & Dual Rebinds**: Added complete controller navigation, interactive PS5 + Keyboard rebinding (keyboard empty by default), Driver Station default camera, fixed-heading follow camera, crisp Standard text rendering, and in-game Changelog tab.

---

## v0.1 Beta (2026-12-22 · Initial Public Beta)

- Built 1:1 `12 × 12 ft` BIOBUZZ arena, gymnasium venue, 32-hole Pollen/Nectar models, and `tag36h11` AprilTags.
- Imported open-source Team 19705 WXYZ `VESPA Gen-1` CAD with PS5 DualSense mecanum drive, contact roller intake, upper-channel Nectar bypass, deployable Flower scoop, and 360° auto-aim turret.
- Created MoSim-inspired full-bleed main menu, robot showcase match setup, FIRST broadcast scoreboard bar, Free Practice & 2:00 Timed Challenge modes, local Top 5 leaderboard, and Credits screen.
