# BioBuzzSim

<p align="center">
  <a href="README.md">简体中文</a> &nbsp;|&nbsp; <b>English</b>
</p>

[![Release](https://img.shields.io/badge/release-v1.1.1-16a34a?style=flat-square)](https://github.com/ErmesLee/BioBuzzSim/releases/latest)
[![Unity](https://img.shields.io/badge/Unity-6000.7.1f1%20(URP)-1f2937?style=flat-square&logo=unity)](https://unity.com/)
[![Languages](https://img.shields.io/badge/languages-6%20(ZH%20%7C%20EN%20%7C%20TW%20%7C%20ES%20%7C%20JA%20%7C%20KO)-0ea5e9?style=flat-square)](#3-serverless-lan-up-to-2v2-pk-6-languages--full-gamepad-ui)
[![License](https://img.shields.io/badge/license-CC%20BY--NC--SA%204.0-ef4444?style=flat-square)](LICENSE)
[![Platform](https://img.shields.io/badge/platform-Windows%2064--bit-2563eb?style=flat-square)](#getting-started)

A free, non-commercial 3D driver-practice simulator for the **2026–2027 FIRST Tech Challenge (FTC) BIOBUZZ™** season, built in **Unity 6.7 LTS (URP)** for realistic **PS5 DualSense** TeleOp practice, Newtonian arena physics, and serverless **LAN up-to-2v2 Red vs Blue PK**, featuring three playable **Team 19705 WXYZ** robots: **VESPA Gen-1**, **VESPA Gen-2 "TORNADO"**, and **Ri3D**.

> [!TIP]
> **Standalone Windows Build**: Download the latest **`v1.1.1`** release (`BioBuzzSim_v1.1.1_Win64.zip`) from [GitHub Releases](https://github.com/ErmesLee/BioBuzzSim/releases/latest) with all 3 playable Team 19705 robots, per-robot real-code VESPA 1/2 keybinds, V3.00 ballistics, unconventional G407 officiating, and multi-resolution support — unzip and double-click `BioBuzzSim.exe` (if Windows SmartScreen prompts for an unsigned app, click **More info → Run anyway**).

---

## Screenshots

| Arena Broadcast View (Red VESPA 2 vs Blue Ri3D) | Red Driver Station View |
| :---: | :---: |
| ![BioBuzzSim Arena Broadcast View](docs/images/arena-broadcast.jpg) | ![BioBuzzSim Red Driver Station View](docs/images/driver-view.jpg) |

| Team 19705 3-Robot Lineup (Gen-1 · Gen-2 TORNADO · Ri3D) | Carbon Fiber / Birch Plywood / PLA Close-Up |
| :---: | :---: |
| ![Team 19705 Three-Robot Lineup](docs/images/robots-lineup.jpg) | ![VESPA 2 TORNADO and Ri3D Detail](docs/images/robots-detail.jpg) |

---

## Key Features

### 1. 1:1 Official Field & Pure Newtonian Hive Physics
- **True-to-Spec Official Geometry**: Modeled directly from the FTC 2026–2027 BIOBUZZ Field Assembly Guide and Competition Manual Section 9.6 — full `12 × 12 ft` arena, 32-hole hollow **Pollen** (`25 g`) and **Nectar** (`41 g`) game pieces, official `tag36h11` AprilTags, splayed `49.46 × 38.95 in` Center A-Frame (`43.95 in` pivot height, with recessed Under Tile Strips cleanly concealed beneath the foam tiles), and `20.0 × 14.0 × 11.625 in` pentagonal Red/Blue Hive Cells (`18.8 in` back-to-back gap with flush pentagonal acrylic back panels).
- **Pure PhysX Torque Tipping (No Magic Counters)**: Tipping is governed solely by real gravitational contact torque, a bistable over-center torque curve, and linear hydraulic damping. Seven floor-seated Pollen, `3N + 2P`, and the classic "7 floor + 1 back-wall saddle" configuration stay upright due to shorter moment arms, while `8` floor-seated Pollen and `3N + 3P` tip cleanly for **+20 pts**.

### 2. Three Playable Team 19705 WXYZ Robots

Switch freely among three authentic Team 19705 WXYZ robots in Match Setup and the LAN Lobby — each with physically distinct CNC carbon fiber / laser-cut birch plywood / 3D-printed PLA / REV Hub materials, unified authentic Varsity `19705` team plates, and live articulated Mecanum wheels, countershafts, Pinpoint omni wheels, flywheels, path rollers, and block gates:

| Robot | Calibrated Speed (Fwd / Strafe / Yaw) | Shooter & Auto-Aim Behavior | Intake & Nectar Physics | Flower Scoop |
| :--- | :--- | :--- | :--- | :--- |
| **VESPA Gen-1** | `2.28 m/s` / `1.98 m/s` / `415°/s` | Fixed `73°` hood + dual `77 mm` flywheels (`4200 RPM`, D-Pad `←/→ ±50`); `300°` goBILDA turret (front `±30°` / `60°` dead zone blocks fire) | Contact roller intake + overhead Nectar auto-bypass; dual-sensor `disF`/`disB` stops at 4 & auto-reverses (`-0.30`) on `L2` release | Closed-loop YZ 4-bar scoop (`0.000 mm` pin error) |
| **VESPA Gen-2 "TORNADO"** | `2.16 m/s` / `1.75 m/s` / `332°/s` (Pedro-measured; hold `□` for **Auto-Face**) | Triple `104.6 mm` Tornado flywheels + real **V3.00** 8-anchor distance-LUT RPM (`4210 → 4540+ RPM`) + Axon `48°–78°` adjustable hood + `0.15 s` Block/PTO gate delay; `±260°` zero-dead-zone turret | Narrow high-speed path (single-motor PTO stops intake after `0.50 s` full); **91 mm Nectar jams in the front roller** — eject with `L1` or release `L2` and reverse/shake it off | Closed-loop YZ 4-bar scoop |
| **Ri3D** | `2.34 m/s` / `2.02 m/s` / `430°/s` (72h laser-cut birch plywood build) | Authentic 72h zip-tied fixed `60°` forward dual-flywheel shooter (aim with Mecanum chassis; `4200 RPM` covers a continuous `1.20–1.75 m` scoring window, D-Pad `←/→ ±50 RPM`) | Custom-cast 38A silicone wide roller + `74 mm` wood path; **91 mm Nectar jams at intake** — clear with `L1` or release `L2` and reverse/shake off | `304 mm` servo-string retractable ramp |

- **Recalibrated Mecanum Kinematics & Newtonian Moving Shots**: Euclidean translation + diagonal roller efficiency with smooth turn-budget sharing eliminates Field-Centric diagonal speed dips; launched Pollen inherit real chassis translation and turret offset velocity with linear aerodynamic drag (`linearDamping = 0.25`).
- **Contact-Only Rollers & Anti-Jam Scoop Guards**: Zero air-gap vacuum suction — balls must physically touch spinning rollers to enter; includes downward Hive A-Frame anti-hook and upward Flower green-pipe sweep protection.
- **Submit Your Team's Robot**: Want to drive your own team's real robot in serverless 2v2 LAN scrimmages? See the **[Robot Submission Guide](docs/ROBOT_SUBMISSION_GUIDE_EN.md)** ([中文投稿指南](docs/ROBOT_SUBMISSION_GUIDE.md)) to submit exterior CAD and basic specs via GitHub Issue (no autonomous or proprietary code needed; full team credit & livery preserved).

### 3. Serverless LAN up-to-2v2 PK, 6 Languages & Full Gamepad UI
- **Serverless LAN up-to-2v2 Red vs Blue PK (Minecraft-Style Room Discovery)**: Zero-dependency **50 Hz** host-authoritative delta-compressed UDP engine (1 host + up to 3 clients, ~335-byte snapshots syncing 4 robots, 2 Hives, and all 56 balls). Players freely pick any open **Red 1 / Red 2 / Blue 1 / Blue 2** slot and choose their own robot variant; matches start once both alliances have at least one driver (`1v1` / `2v1` / `1v2` / `2v2`). Uses IPv4 Multicast + per-NIC subnet broadcast + active query for one-click LAN room discovery (plus manual IP / `127.0.0.1` local loopback fallback). Blue-alliance robots keep Team 19705's authentic chassis finish while swapping only the slide-in side plates to FTC Blue `19705`.
- **Official Unconventional FTC Rule G407 & Instant Red Card DQ**: Per-robot referees track total controlled elements beyond 4 — including **balls riding on the roof/inside the chassis, jammed intake Nectar, and balls trapped inside a closed corner triangle (`<= 4.5 cm` gap on both walls)** — using the official **`MOMENTARY ≈ 3.0 s`** verbal-warning grace window before issuing **Major Fouls (+20 pts to the opponent)**, 3 s repeat fouls, and Yellow/Red Cards. In **2:00 Red vs Blue PK**, a second Yellow Card triggers an **immediate Red Card DQ loss**!
- **Solo Practice Modes**: Includes **Free Practice** and official **2:00 TeleOp Timed Challenge** (1:00 Nectar unlock, 0:30 Endgame cue, local Top 5 leaderboard, and end-of-match Cell/Garden/Park breakdown).
- **First-Launch Splash & 6-Language Live Localization (i18n)**: Instant hot-swap across **Simplified Chinese, English, Traditional Chinese, Spanish, Japanese, and Korean** (`BioBuzzLocalization`, first-launch 6-language splash with OS auto-detection, MoSim-styled dropdown in **Settings → Display → Language**, and bundled `Malgun Gothic` dynamic Hangul fallback font).
- **Multi-Resolution & Display Modes**: Supports **Fullscreen (Exclusive)**, **Windowed Fullscreen (Borderless)**, and **Windowed** modes with an adaptive multi-resolution selector persisted across sessions.
- **Team 19705 Red-Black MoSim-Inspired UI & Full 11-Screen Gamepad Navigation**: Full-bleed live arena menu, FIRST broadcast scoreboard dock, true `Time.timeScale = 0` solo pause, complete PS5 DualSense navigation across every screen and dropdown, and interactive rebinding for both PS5 and Keyboard (keyboard unbound by default).
- **Official FTC Arena Sounds + 44.1 kHz Procedural Audio**: Features official FTC match cues (3-2-1 voice countdown, TeleOp 3-bell start, 0:30 Endgame whistle, match-end buzzer) layered with 23 procedural robot and 56-ball collision sounds and a Master Volume slider.

---

## Default PS5 DualSense Controls (Per-Robot Real-Code Layouts)

PS5 DualSense bindings are stored independently per robot to mirror **VESPA Gen-1** (`VespaGoBildaTeleOp.java`) and **VESPA Gen-2 "TORNADO"** (`VespaIIMatchTeleOp.java` V3.00) 1:1. Every PS5 and keyboard action can be customized in **Settings → Keybinds** (keyboard bindings start empty by default):

| Action | **VESPA Gen-1** | **VESPA Gen-2 "TORNADO"** | **Ri3D** | Notes |
| :--- | :---: | :---: | :---: | :--- |
| Mecanum Drive / Strafe | Left Stick | Left Stick | Left Stick | Defaults to Field-Centric (Headless) |
| Chassis Rotation | Right Stick (X) | Right Stick (X) | Right Stick (X) | — |
| Roller Intake | **`L2`** | **`L2`** | **`L2`** | Auto-stops once 4 Pollen are sensor-locked |
| Feed & Fire Pollen | **`R2`** | **`R2`** | **`R2`** | Gen-1 front `60°` dead zone blocks fire; Gen-2 includes `0.15 s` Block/PTO gate delay |
| Reverse Outtake | **`L1`** | **`L1`** (guarded during `R2`) | **`L1`** | Gen-1/Ri3D highest priority; Gen-2 matches `L1 && !R2` |
| Scoop Down / Up | **`D-Pad ↓ / ↑`** | **`D-Pad ↓ / ↑`** | **`D-Pad ↓ / ↑`** | Extracts stacked Pollen from all 4 Flowers |
| Auto-Face Drive | Unbound | **`□` (Square)** | Unbound | Hold to auto-align chassis nose or rear (whichever is closer) with Left Stick direction |
| Reset Heading + Auto-Aim | **`L3`** (`L3+R3` guard) | **`R1`** (`!R2` & idle-stick guard) | **`L3`** | Matches each robot's real Pinpoint pose-reset button |
| Flywheel `-50 / +50 RPM` | **`D-Pad ← / →`** | Unbound (V3.00 auto LUT) | **`D-Pad ← / →`** | Gen-2 V3.00 auto-computes RPM & hood from distance (optional custom trim bind) |
| Toggle Auto-Aim | **`×` (Cross)** | Unbound (V3.00 always ON) | Unbound (fixed forward) | — |
| Toggle Drive Mode | **`Create`** | Unbound (V3.00 Field-Centric) | **`Create`** | Field-Centric ↔ Robot-Centric |
| Precision Slow Mode | Unbound (optional) | Unbound (optional) | Unbound (optional) | Not in real Team 19705 TeleOps; optionally rebindable in Keybinds |
| Pause / UI Menu | **`Options`** | **`Options`** | **`Options`** | Gamepad UI nav activates in menus only (`×` Confirm, `○` Back, `L1/R1` Tabs) |

---

## Getting Started

### Prerequisites
- **Unity `6000.7.1f1`** (Unity 6.7 LTS with Universal Render Pipeline & Windows Build Support)
- **PS5 DualSense** controller (USB or Bluetooth; custom keyboard bindings are also supported in Settings)

### Quick Start
1. Clone the repository:
   ```bash
   git clone https://github.com/ErmesLee/BioBuzzSim.git
   ```
2. Open the cloned `BioBuzzSim` folder in **Unity Hub** using Unity **`6000.7.1f1`**.
3. Open the main scene: `Assets/Scenes/BioBuzzArena.unity`.
4. Press **Play** in the Unity Editor (`16:9` / `1920×1080` Game view recommended).

For complete version history, see [CHANGELOG_EN.md](CHANGELOG_EN.md) (Chinese: [CHANGELOG.md](CHANGELOG.md)).

---

## Project Structure

```text
BioBuzzSim/
├── Assets/
│   ├── Audio/FTC/             # Official FTC arena cues (3-2-1 countdown, TeleOp 3-bell, Endgame whistle, match buzzer)
│   ├── Meshes/                # Procedural 32-hole Pollen/Nectar, pentagonal GoalRib, flush back skin & Red/Blue 19705 plates
│   ├── Models/                # Team 19705 segmented CAD models (VESPA_19705.glb / VESPA2_TORNADO.glb / VESPA_RI3D.glb)
│   ├── Physics/               # Zero-friction Mecanum skid, polycarbonate wall & Pollen/Nectar physics materials
│   ├── Prefabs/               # Playable robot prefabs (Gen-1 / Gen-2 TORNADO / Ri3D)
│   ├── Scenes/
│   │   └── BioBuzzArena.unity # Main competition arena scene
│   ├── Scripts/
│   │   ├── Audio/             # 44.1 kHz procedural audio & voice pool manager (BioBuzzAudioManager)
│   │   ├── Editor/            # Procedural mesh & texture generators (BioBuzzMeshFactory / TextureFactory)
│   │   ├── Field/             # Newtonian Hive balancer, field reset & multi-angle camera rig
│   │   ├── Game/              # Scoring, bilateral G407 referee, display settings, keybinds & 6-language i18n
│   │   ├── Network/           # 50 Hz LAN 2v2 UDP delta host-authoritative sync & room discovery (BioBuzzLanManager)
│   │   └── Robot/             # Mecanum drivetrain (with Auto-Face), contact intake, 4-bar scoop, V3.00 turret & input sync
│   └── UI/                    # Team 19705 red-black MoSim UI Toolkit views, full gamepad nav & dynamic CJK/Hangul fonts
├── docs/
│   ├── images/                # README screenshots
│   ├── ROBOT_SUBMISSION_GUIDE.md     # Robot Submission Guide (Simplified Chinese)
│   └── ROBOT_SUBMISSION_GUIDE_EN.md  # Robot Submission Guide (English)
├── README.md                  # Simplified Chinese documentation
├── CHANGELOG.md               # Release changelog (Simplified Chinese)
├── CHANGELOG_EN.md            # Release changelog (English)
└── LICENSE                    # CC BY-NC-SA 4.0 Non-Commercial Open License
```

---

## Credits & Disclaimer

- **Author**: **LGXXXXXX** (Captain of FTC **Team 19705 WXYZ**)
- **AI Co-Development**: **Gemini 4 Neon**
- **Robot CAD & TeleOp Reference**: **Team 19705 WXYZ** (*VESPA Gen-1*, *VESPA Gen-2 TORNADO*, and *Ri3D* CAD & competition code)
- **UI Inspiration**: **MoSimulator (MoSim)** & *FIRST* Live Broadcast graphics
- **Disclaimer**: This is an unofficial community-made FTC practice simulator and is not affiliated with or endorsed by *FIRST®* or *FIRST®* Tech Challenge. Field dimensions and rules reference publicly available FTC 2026–2027 BIOBUZZ season materials.
- **Arena Audio Notice**: Official arena sound cues under `Assets/Audio/FTC/` (3-2-1 voice countdown, TeleOp 3-bell, Endgame whistle, and match-end buzzer, sourced from `FIRSTChesapeake/FTC-Match-Timer`) remain copyright *FIRST®*, are included strictly for non-commercial FTC community practice, and are **excluded from the license below**.

---

## License

Copyright (c) 2026 **LGXXXXXX** (Captain of FTC Team 19705 WXYZ).

All source code and original assets in this repository (excluding official *FIRST®* arena audio clips under `Assets/Audio/FTC/`) are licensed under **[Creative Commons Attribution-NonCommercial-ShareAlike 4.0 International (CC BY-NC-SA 4.0)](LICENSE)**:
- **Attribution (BY)**: Credit the original author **LGXXXXXX** and link back to this repository.
- **NonCommercial (NC)**: **No commercial use is permitted** (no selling, paid repackaging, or closed-source commercial training bundles).
- **ShareAlike (SA)**: FTC teams and community members are warmly welcome to study, practice with, and modify this simulator; any publicly distributed derivative must remain open under the same **CC BY-NC-SA 4.0** license.
