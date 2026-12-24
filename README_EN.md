# BioBuzzSim

<p align="center">
  <a href="README.md">简体中文</a> &nbsp;|&nbsp; <b>English</b>
</p>

[![Version](https://img.shields.io/badge/version-v1.0-16a34a?style=flat-square)](CHANGELOG_EN.md)
[![Unity](https://img.shields.io/badge/Unity-6000.7.1f1%20(URP)-1f2937?style=flat-square&logo=unity)](https://unity.com/)
[![Languages](https://img.shields.io/badge/languages-6%20(ZH%20%7C%20EN%20%7C%20TW%20%7C%20ES%20%7C%20JA%20%7C%20KO)-0ea5e9?style=flat-square)](#3-serverless-lan-up-to-2v2-pk-6-languages--arena-audio)
[![License](https://img.shields.io/badge/license-CC%20BY--NC--SA%204.0-ef4444?style=flat-square)](LICENSE)
[![Platform](https://img.shields.io/badge/platform-Windows%2064--bit-2563eb?style=flat-square)](#getting-started)

A free, non-commercial 3D driver-practice simulator for the **2026–2027 FIRST Tech Challenge (FTC) BIOBUZZ™** season, built in **Unity 6.7 LTS (URP)** for realistic **PS5 DualSense** TeleOp practice, Newtonian arena physics, and serverless **LAN up-to-2v2 Red vs Blue PK**, featuring **Team 19705 WXYZ's VESPA (Gen-1)** robot.

> [!NOTE]
> **`v1.0` Official Release is live!** Download the standalone Windows 64-bit binary (`BioBuzzSim_v1.0_Win64.zip`) from [GitHub Releases](https://github.com/ErmesLee/BioBuzzSim/releases/latest), unzip, and run `BioBuzzSim.exe` (if Windows SmartScreen prompts for an unsigned app, click **More info → Run anyway**).

---

## Screenshots

| Arena Broadcast View | Red Driver Station View |
| :---: | :---: |
| ![BioBuzzSim Arena Broadcast View](docs/images/arena-broadcast.jpg) | ![BioBuzzSim Red Driver Station View](docs/images/driver-view.jpg) |

---

## Key Features

### 1. 1:1 Official Field & Pure Newtonian Hive Physics
- **True-to-Spec Official Geometry**: Modeled directly from the FTC 2026–2027 BIOBUZZ Field Assembly Guide and Competition Manual Section 9.6 — full `12 × 12 ft` arena, 32-hole hollow **Pollen** (`25 g`) and **Nectar** (`41 g`) game pieces, official `tag36h11` AprilTags, splayed `49.46 × 38.95 in` Center A-Frame (`43.95 in` pivot height), and `20.0 × 14.0 × 11.625 in` pentagonal Red/Blue Hive Cells (`18.8 in` back-to-back gap with flush pentagonal acrylic back panels).
- **Pure PhysX Torque Tipping (No Magic Counters)**: Tipping is governed solely by real gravitational contact torque, a bistable over-center torque curve, and linear hydraulic damping. Seven floor-seated Pollen, `3N + 2P`, and the classic "7 floor + 1 back-wall saddle" configuration stay upright due to shorter moment arms, while `8` floor-seated Pollen and `3N + 3P` tip cleanly for **+20 pts**.

### 2. Team 19705 WXYZ · VESPA (Gen-1) Robot Simulation
- **Real-Robot Drivetrain Calibration & L1 Normalization**: Calibrated from Team 19705's actual two-stage belt ratio (`16T:80T` + `20T:52T` = `13:1`, `461.5 RPM` wheel speed) for realistic loaded top speeds (`2.06 m/s` forward, `1.80 m/s` strafe, `370°/s` yaw), implementing four-wheel L1 power normalization and Field-Centric / Robot-Centric toggle.
- **Contact Roller Intake & Automatic Nectar Sorting**: Zero vacuum/magnet magic — balls must physically contact the spinning silicone star rollers to feed into the rear channel. Oversized `91 mm` Nectar balls automatically route out the upper bypass chute rather than entering the Pollen shooter channel.
- **Dual-Sensor 4-Ball Protection (1:1 Port of Real TeleOp Code)**: Mirrors `disF` / `disB` `40 ms` debounce and `0.50 s` full-hopper confirmation — once 4 Pollen are confirmed, holding `L2` halts intake to prevent hoarding, releasing `L2` gently reverses at `-0.30` to clear any jammed 5th ball at the throat, and the broadcast HUD illuminates green full-lock status.
- **Closed-Loop 4-Bar Flower Scoop & Anti-Jam Guards**: Servo horn, linkage rod, and scoop solve exact YZ two-circle kinematics (`0.000 mm` pin error), paired with downward Hive-frame anti-hook and upward Flower green-tube sweep guards.
- **360° Drag-Compensated Auto-Aim Turret**: Automatically aims into the 34°-tilted pentagonal Hive mouth throat with closed-form linear aerodynamic drag compensation (`linearDamping = 0.25`) for accurate scoring from near, angled, and far lanes.

### 3. Serverless LAN up-to-2v2 PK, 6 Languages & Arena Audio
- **Serverless LAN up-to-2v2 Red vs Blue PK (Minecraft-Style Room Discovery)**: Zero-dependency 50 Hz host-authoritative delta-compressed UDP engine (1 host + up to 3 clients, ~335-byte snapshots syncing 4 robots, 2 Hives, and all 56 balls). Players freely pick any open **Red 1 / Red 2 / Blue 1 / Blue 2** slot; the match starts only when both alliances have at least one driver (`1v1` / `2v1` / `1v2` / `2v2`), each robot gets its own spawn and 4 preloaded Pollen, and a floating beacon marks your own robot. Uses IPv4 Multicast + per-NIC subnet broadcast + active query so rooms on the same Wi-Fi/hotspot appear automatically with one-click join (plus manual IP / `127.0.0.1` local loopback fallback). The Blue robot preserves Team 19705's original red-and-aluminum chassis while swapping only the slide-in side plates to FTC Blue `19705`.
- **Bilateral FTC Rule G407 & Instant Red Card DQ**: Per-robot referees monitor >4-ball hoarding, issuing **Major Fouls (+20 pts to the opponent)**, 3-second continuous penalties, and Yellow/Red Cards. In **2:00 Red vs Blue PK**, a second Yellow Card triggers an **immediate Red Card DQ loss**!
- **Solo Practice Modes**: Includes **Free Practice** and official **2:00 TeleOp Timed Challenge** (1:00 Nectar unlock, 0:30 Endgame cue, local Top 5 leaderboard, and end-of-match Cell/Garden/Park breakdown).
- **6-Language Live Localization (i18n)**: Instant hot-swap across **Simplified Chinese, English, Traditional Chinese, Spanish, Japanese, and Korean** (`BioBuzzLocalization`, OS language auto-detection on first launch, MoSim-styled dropdown selector in **Settings → Display → Language**, and bundled `Malgun Gothic` dynamic Hangul fallback font).
- **Team 19705 Red-Black MoSim-Inspired UI & Full PS5 Navigation**: Full-bleed live arena menu, FIRST broadcast scoreboard dock, true `Time.timeScale = 0` solo pause, full PS5 DualSense menu navigation, and interactive rebinding for both PS5 and Keyboard (keyboard unbound by default).
- **Official FTC Arena Sounds + 44.1 kHz Procedural Audio**: Features official FTC match cues (3-2-1 voice countdown, TeleOp 3-bell start, 0:30 Endgame whistle, match-end buzzer) layered with 23 procedural robot and 56-ball collision sounds and a Master Volume slider.

---

## Default PS5 DualSense Controls

Default bindings match Team 19705's `VespaGoBildaTeleOp` layout 1:1. Every PS5 and keyboard action can be customized in **Settings → Keybinds** (keyboard bindings start empty by default):

| Input | Action | Notes |
| --- | --- | --- |
| **Left Stick** | Mecanum Drive / Strafe | Defaults to Field-Centric (Headless) |
| **Right Stick (X)** | Chassis Rotation | — |
| **`L2`** (> 0.10) | Roller Intake | Stops automatically once 4 Pollen are sensor-locked |
| **`R2`** (> 0.10) | Feed & Fire Pollen | Drives channel rollers + 360° auto-aim shooter |
| **`L1`** | Reverse Outtake | Highest-priority forced eject |
| **`R1`** | Precision Slow Mode | Fine alignment for Flowers and Loading Zone Park |
| **`D-Pad ↓` / `↑`** | Scoop Down / Up | Extracts stacked Pollen from all 4 Flowers |
| **`D-Pad ←` / `→`** | Manual Turret Rotate | Active when Auto-Aim is toggled off |
| **`×` (Cross)** | Toggle Auto-Aim | Enabled by default |
| **`Create`** | Toggle Drive Mode | Field-Centric ↔ Robot-Centric |
| **`L3`** | Reset Default Heading + Re-enable Auto-Aim | Guarded against accidental `L3 + R3` |
| **`Options`** | Pause / UI Menu | Gamepad UI nav activates in menus only (`×` Confirm, `○` Back, `L1/R1` Tabs) |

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
│   ├── Meshes/                # Procedural 32-hole Pollen/Nectar, pentagonal GoalRib, flush back skin & Blue 19705 plates
│   ├── Models/                # Team 19705 VESPA Gen-1 segmented CAD model (VESPA_19705.glb)
│   ├── Scenes/
│   │   └── BioBuzzArena.unity # Main competition arena scene
│   ├── Scripts/
│   │   ├── Audio/             # 44.1 kHz procedural audio & voice pool manager (BioBuzzAudioManager)
│   │   ├── Editor/            # Procedural mesh & texture generators (BioBuzzMeshFactory / TextureFactory)
│   │   ├── Field/             # Newtonian Hive balancer, field reset & multi-angle camera rig
│   │   ├── Game/              # Scoring, bilateral G407 referee, keybinds & 6-language i18n (BioBuzzLocalization)
│   │   ├── Network/           # 60 Hz LAN UDP host-authoritative sync & room discovery (BioBuzzLanManager)
│   │   └── Robot/             # Mecanum drivetrain, contact intake, 4-bar scoop, drag-compensated turret & input abstraction
│   └── UI/                    # MoSim-style UI Toolkit views, styles, controller & dynamic CJK/Hangul OS fonts
├── docs/images/               # README screenshots
├── README.md                  # Simplified Chinese documentation
├── CHANGELOG.md               # Release changelog (Simplified Chinese)
├── CHANGELOG_EN.md            # Release changelog (English)
└── LICENSE                    # CC BY-NC-SA 4.0 Non-Commercial Open License
```

---

## Credits & Disclaimer

- **Author**: **LGXXXXXX** (Captain of FTC **Team 19705 WXYZ**)
- **AI Co-Development**: **Gemini 4 Neon**
- **Robot CAD & TeleOp Reference**: **Team 19705 WXYZ** (open-source *VESPA Gen-1* CAD and control logic)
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
