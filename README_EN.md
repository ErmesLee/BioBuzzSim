# BioBuzzSim

<p align="center">
  <a href="README.md">简体中文</a> &nbsp;|&nbsp; <b>English</b>
</p>

[![Release](https://img.shields.io/badge/release-v1.2.2-16a34a?style=flat-square)](https://github.com/ErmesLee/BioBuzzSim/releases/latest)
[![Unity](https://img.shields.io/badge/Unity-6000.7.1f1%20(URP)-1f2937?style=flat-square&logo=unity)](https://unity.com/)
[![Languages](https://img.shields.io/badge/languages-6%20(ZH%20%7C%20EN%20%7C%20TW%20%7C%20ES%20%7C%20JA%20%7C%20KO)-0ea5e9?style=flat-square)](#4-lan-multiplayer--interface)
[![License](https://img.shields.io/badge/license-CC%20BY--NC--SA%204.0-ef4444?style=flat-square)](LICENSE)
[![Platform](https://img.shields.io/badge/platform-Windows%2064--bit-2563eb?style=flat-square)](#getting-started)

A free, non-commercial 3D driver-practice simulator for the **2026–2027 FIRST Tech Challenge (FTC) BIOBUZZ™** season, built in Unity 6.7 LTS. It combines realistic arena physics, a dual-robot Autonomous planner with PedroPathing Java export, PS5 DualSense driver training, and serverless LAN 2v2 Red vs. Blue matches, featuring three playable **Team 19705 WXYZ** robots: **VESPA Gen-1**, **VESPA Gen-2 (TORNADO)**, and **Ri3D**.

> [!TIP]
> **Standalone Windows Build**: Download the latest `v1.2.2` archive (`BioBuzzSim_v1.2.2_Win64.zip`) from [GitHub Releases](https://github.com/ErmesLee/BioBuzzSim/releases/latest), unzip, and run `BioBuzzSim.exe`. If Windows SmartScreen warns about an unsigned app, choose **More info → Run anyway**.

---

## Screenshots

| Arena Broadcast View (Red VESPA 2 vs. Blue Ri3D) | Red Driver Station View |
| :---: | :---: |
| ![BioBuzzSim Arena Broadcast View](docs/images/arena-broadcast.jpg) | ![BioBuzzSim Red Driver Station View](docs/images/driver-view.jpg) |

| Team 19705 3-Robot Lineup (VESPA 1 · VESPA 2 · Ri3D) | Carbon Fiber / Birch Plywood / PLA Close-Up |
| :---: | :---: |
| ![Team 19705 Three-Robot Lineup](docs/images/robots-lineup.jpg) | ![VESPA 2 TORNADO and Ri3D Detail](docs/images/robots-detail.jpg) |

---

## Key Features

### 1. 1:1 Official Field & Newtonian Hive Physics
- **Official Geometry**: Modeled from the FTC 2026–2027 BIOBUZZ Field Assembly Guide and Competition Manual Section 9.6, covering the `12 × 12 ft` arena, 32-hole hollow Pollen and Nectar pieces, `tag36h11` AprilTags, center A-Frame, and pentagonal Red/Blue Hive Cells.
- **Pure PhysX Torque Tipping**: Hive tipping is driven solely by gravitational contact torque, a bistable over-center curve, and damping rather than piece-count switches. Seven floor-seated Pollen, `3N + 2P`, and the 7-floor + 1-back-wall arrangement remain upright, while 8 floor-seated Pollen or `3N + 3P` tip cleanly for +20 pts.

### 2. Three Playable Team 19705 WXYZ Robots

Players can switch freely among all three robots in Match Setup and the LAN Lobby. Each model separates carbon fiber, birch plywood, 3D-printed parts, and REV Hub shading, with live articulated wheels, flywheels, turrets, hoods, rollers, and block gates:

| Robot | Speed (Fwd / Strafe / Yaw) | Shooter & Auto-Aim | Intake & Nectar Physics | Flower Scoop |
| :--- | :--- | :--- | :--- | :--- |
| **VESPA Gen-1** | `2.28 m/s` / `1.98 m/s` / `415°/s` | Fixed `73°` hood, dual flywheels (`4200 RPM`), `300°` turret with front `60°` dead zone | Contact roller intake, overhead Nectar bypass, dual-sensor 4-ball stop | Closed-loop 4-bar scoop |
| **VESPA Gen-2 (TORNADO)** | `2.16 m/s` / `1.75 m/s` / `332°/s`, with Hold-`□` Auto-Face | Triple flywheels, distance-LUT RPM + `48°–78°` adjustable hood, `±260°` turret, `0.15 s` gate delay | Narrow high-speed path with 4-ball stop; Nectar jams at intake (`L1` eject or reverse/shake off) | Closed-loop 4-bar scoop |
| **Ri3D** | `2.34 m/s` / `2.02 m/s` / `430°/s` | Fixed `60°` forward dual flywheels aimed via chassis heading | Wide 38A silicone roller and wood path; Nectar jams at intake (`L1` eject or reverse/shake off) | Servo-string retractable ramp |

- **Drivetrain & Ballistics**: Corrects diagonal and simultaneous turn-and-drive speed loss in Field-Centric mode; fired Pollen inherit real chassis translation and turret offset velocity with linear aerodynamic drag.
- **Contact Intake & Scoop Guards**: Balls must physically touch spinning rollers to enter; scoop motion includes A-Frame anti-hook and Flower tube sweep protection.
- **Community Robot Submissions**: Teams are welcome to submit exterior CAD and basic specs via GitHub Issue to drive their own robot in 2v2 LAN matches. See the **[Robot Submission Guide](docs/ROBOT_SUBMISSION_GUIDE_EN.md)** ([中文投稿指南](docs/ROBOT_SUBMISSION_GUIDE.md)).

### 3. Dual-Robot Autonomous Planner & PedroPathing Export
- **2D Bezier Route Editor**: Design coordinated Red 1 and Red 2 routines directly on a 2D field map using draggable curve handles and heading arrows, or enter exact coordinates, angles, start delays, dwell times, and fire durations numerically. Transit and arrival actions support independent 3-state scoop control (Keep / Down / Up), intake, auto-aim, and outtake.
- **Collision Preview & 3D PhysX Execution**: Preview both robots on an interactive 2D timeline with minimum-gap conflict warnings, then test in live 3D PhysX under **30s Auto Sandbox** (with playback speed control, scored strictly by official Table 10-2 Leave +3, Park +5, and Hive Tip +20) or **2:30 Full Match** (seamless transition from 0:30 Auto into 2:00 TeleOp).
- **Custom Coordinate Origin**: Configure the coordinate zero point and axis rotation per team—choose SW Bottom-Left PedroPathing (`0..144 in`), Field Center (`-72..+72 in`), any corner, custom `X / Y / θ°` offsets, one-click **Origin = Pt** or **Zero At Start** (position + heading), or **Shift + Click** directly on the 2D map, with live `+X / +Y` axis rendering.
- **JSON Sharing & PedroPathing Export**: Copy or paste full dual-robot plans as JSON, and export standard PedroPathing `PathBuilder` Java code transformed into the active coordinate origin (example Red 2 partner path from a verified 3-Hive-Tip Autonomous routine):

```java
// Exported from BioBuzzSim v1.2.2 — PedroPathing Bezier PathBuilder
// Origin: BottomLeftPedro (Field X=0.00 in, Y=0.00 in, AxisRot=0.0 deg)
// Robot: VespaGen2Tornado | Start Delay: 15.00 s
public final class Red2AutoPaths {
    public static final Pose START_POSE = new Pose(8.95, 119.99, Math.toRadians(0.0));

    public static PathChain buildChain(Follower follower) {
        return follower.pathBuilder()
            .addPath(new BezierCurve(new Pose(8.95, 119.99), new Pose(88.19, 137.55), new Pose(54.87, 70.18), new Pose(62.61, 27.00)))
            .setLinearHeadingInterpolation(Math.toRadians(0.0), Math.toRadians(0.0))
            // Waypoint 1 actions: moveScoop=Keep, wait=0.0s, fire=True(1.8s), pointScoop=Keep
            .addPath(new BezierCurve(new Pose(62.61, 27.00), new Pose(69.42, 101.86), new Pose(61.20, 137.55), new Pose(13.80, 119.46)))
            .setLinearHeadingInterpolation(Math.toRadians(0.0), Math.toRadians(0.0))
            .build();
    }
}
```

### 4. LAN Multiplayer & Interface
- **Serverless LAN up to 2v2 Red vs. Blue PK**: Built on a 50 Hz host-authoritative delta UDP engine with automatic room discovery on local Wi-Fi or mobile hotspots plus manual IP fallback. One host and up to three clients freely pick Red 1, Red 2, Blue 1, or Blue 2 and select their own robot variant; matches start once both alliances have at least one driver. Blue robots retain their original chassis finish and swap only the side team number plates to FTC Blue.
- **Official Rule G407 Officiating**: Tracks per-robot control beyond four elements across the hopper, roof/chassis carries, jammed intake Nectar, and sealed corner traps. Follows the ~3 s momentary warning window before issuing Major Fouls (+20 pts to the opponent); in 2:00 PK, a second Yellow Card results in an immediate Red Card DQ loss.
- **Solo Modes**: Includes Free Practice and the official 2:00 TeleOp Timed Challenge with 1:00 Nectar unlock, 0:30 Endgame cues, end-of-match Cell/Garden/Park scoring, and local score history.
- **Localization, Display & Gamepad UI**: Supports Simplified Chinese, English, Traditional Chinese, Spanish, Japanese, and Korean with a first-launch selector; offers Exclusive Fullscreen, Borderless Fullscreen, and Windowed modes with multi-resolution options; provides full PS5 DualSense navigation across all menus and per-robot rebinding for PS5 and Keyboard.
- **Arena Audio**: Combines official FTC match cues (3-2-1 countdown, TeleOp 3-bell, Endgame whistle, match buzzer) with 44.1 kHz procedural mechanism and ball collision sounds.

---

## Default PS5 DualSense Controls

Default bindings are stored independently per robot to mirror VESPA Gen-1 and VESPA Gen-2 competition code. All PS5 and keyboard controls can be remapped in **Settings → Keybinds** (keyboard starts unbound):

| Action | **VESPA Gen-1** | **VESPA Gen-2 (TORNADO)** | **Ri3D** | Notes |
| :--- | :---: | :---: | :---: | :--- |
| Mecanum Drive / Strafe | Left Stick | Left Stick | Left Stick | Field-Centric by default |
| Chassis Rotation | Right Stick (X) | Right Stick (X) | Right Stick (X) | — |
| Roller Intake | **`L2`** | **`L2`** | **`L2`** | Auto-stops once 4 Pollen are locked |
| Feed & Fire | **`R2`** | **`R2`** | **`R2`** | Gen-1 front 60° dead zone; Gen-2 includes 0.15 s gate delay |
| Reverse Outtake | **`L1`** | **`L1`** | **`L1`** | Ignored while firing `R2` on Gen-2 |
| Scoop Down / Up | **`D-Pad ↓ / ↑`** | **`D-Pad ↓ / ↑`** | **`D-Pad ↓ / ↑`** | Extracts Pollen from Flowers |
| Auto-Face | Unbound | **`□` (Square)** | Unbound | Aligns nose or rear with travel direction |
| Reset Heading + Auto-Aim | **`L3`** | **`R1`** | **`L3`** | Includes mispress guards matching real code |
| Flywheel `±50 RPM` | **`D-Pad ← / →`** | Unbound | **`D-Pad ← / →`** | Gen-2 uses automatic distance LUT |
| Toggle Auto-Aim | **`×` (Cross)** | Unbound | Unbound | Always ON on Gen-2; fixed forward on Ri3D |
| Toggle Drive Mode | **`Create`** | Unbound | **`Create`** | Field-Centric by default on Gen-2 |
| Precision Slow Mode | Unbound | Unbound | Unbound | Optional custom binding |
| Pause / UI Menu | **`Options`** | **`Options`** | **`Options`** | `×` Confirm, `○` Back, `L1 / R1` Tabs |

---

## Getting Started

### Prerequisites
- **Unity `6000.7.1f1`** (Universal Render Pipeline & Windows Build Support)
- **PS5 DualSense** controller via USB or Bluetooth (or custom keyboard bindings in Settings)

### Quick Start
1. Clone the repository:
   ```bash
   git clone https://github.com/ErmesLee/BioBuzzSim.git
   ```
2. Open `BioBuzzSim` in Unity Hub with Unity **`6000.7.1f1`**.
3. Open `Assets/Scenes/BioBuzzArena.unity`.
4. Press **Play** (`16:9` / `1920×1080` Game view recommended).

For full release notes, see [CHANGELOG_EN.md](CHANGELOG_EN.md) (Chinese: [CHANGELOG.md](CHANGELOG.md)).

---

## Project Structure

```text
BioBuzzSim/
├── Assets/
│   ├── Audio/FTC/             # Official FTC arena sound cues
│   ├── Meshes/                # Procedural Pollen/Nectar, pentagonal Hive & team plates
│   ├── Models/                # Team 19705 CAD models (VESPA_19705 / VESPA2_TORNADO / VESPA_RI3D)
│   ├── Physics/               # Chassis, wall & game-piece physics materials
│   ├── Prefabs/               # Playable robot prefabs
│   ├── Scenes/
│   │   └── BioBuzzArena.unity # Main competition arena scene
│   ├── Scripts/
│   │   ├── Audio/             # Procedural audio & voice pools (BioBuzzAudioManager)
│   │   ├── Editor/            # Procedural mesh & texture builders
│   │   ├── Field/             # Hive physics balancer, reset & camera rig
│   │   ├── Game/              # Scoring, G407 referee, Auto planner model/export, keybinds & i18n
│   │   ├── Network/           # 50 Hz LAN 2v2 UDP sync & room discovery (BioBuzzLanManager)
│   │   └── Robot/             # Mecanum drive, Auto path follower, intake, scoop & shooter
│   └── UI/                    # UI Toolkit screens, 2D Auto planner UI, gamepad nav & fonts
├── docs/
│   ├── images/                # README screenshots
│   ├── ROBOT_SUBMISSION_GUIDE.md     # Robot Submission Guide (Simplified Chinese)
│   └── ROBOT_SUBMISSION_GUIDE_EN.md  # Robot Submission Guide (English)
├── README.md                  # Simplified Chinese documentation
├── CHANGELOG.md               # Release changelog (Simplified Chinese)
├── CHANGELOG_EN.md            # Release changelog (English)
└── LICENSE                    # CC BY-NC-SA 4.0 License
```

---

## Credits & Disclaimer

- **Author**: **LGXXXXXX** (Captain of FTC **Team 19705 WXYZ**)
- **AI Co-Development**: **Gemini 4 Neon**
- **Robot CAD & TeleOp Reference**: **Team 19705 WXYZ** (VESPA Gen-1, VESPA Gen-2, and Ri3D CAD & code)
- **UI Inspiration**: **MoSimulator (MoSim)** & *FIRST* Live Broadcast graphics
- **Disclaimer**: This is an unofficial community-made FTC practice simulator and is not affiliated with or endorsed by *FIRST®* or *FIRST®* Tech Challenge. Field dimensions and rules reference publicly available FTC 2026–2027 BIOBUZZ season materials.
- **Arena Audio Notice**: Official arena sound cues under `Assets/Audio/FTC/` (sourced from `FIRSTChesapeake/FTC-Match-Timer`) remain copyright *FIRST®*, are included strictly for non-commercial FTC community practice, and are **excluded from the license below**.

---

## License

Copyright (c) 2026 **LGXXXXXX** (Captain of FTC Team 19705 WXYZ).

All source code and original assets in this repository (excluding official *FIRST®* arena audio clips under `Assets/Audio/FTC/`) are licensed under **[Creative Commons Attribution-NonCommercial-ShareAlike 4.0 International (CC BY-NC-SA 4.0)](LICENSE)**:
- **Attribution (BY)**: Credit the original author **LGXXXXXX** and link back to this repository.
- **NonCommercial (NC)**: No commercial use is permitted (including selling, paid repackaging, or closed-source commercial bundles).
- **ShareAlike (SA)**: FTC teams and community members are welcome to study, practice with, and modify this simulator; any publicly distributed derivative must remain open under the same **CC BY-NC-SA 4.0** license.
