# BioBuzzSim Robot Submission Guide

<p align="center">
  <a href="ROBOT_SUBMISSION_GUIDE.md">简体中文</a> &nbsp;|&nbsp; <b>English</b>
</p>

Welcome to the **BioBuzzSim** robot roster — a free, non-commercial, open-source 3D driver-practice simulator for the **FIRST Tech Challenge (FTC) 2026–2027 BIOBUZZ™** season!

### Why Feature Your Robot in BioBuzzSim?
Unlike browser-based solo coding sandboxes or generic stat-block simulators, **BioBuzzSim** is built in **native Unity 6 (URP / PhysX)** specifically for **live multiplayer driving & real-CAD robot-vs-robot competition**:
- **Serverless LAN 1v1 – 2v2 Red vs. Blue PK**: Zero external servers or cloud lag—auto-discover rooms on any local Wi-Fi or mobile hotspot (Minecraft-style) with 50 Hz delta sync. Up to 4 drivers pick any Red/Blue slot and **drive real competition robots from different teams head-to-head**, letting your drivers practice alliance coordination, defense, and match tempo without draining batteries or risking hardware.
- **Authentic Articulated CAD & Zero-Magic Physics**: Real carbon-fiber/wood/PLA materials, live spinning Mecanum wheels, flywheels, turrets, adjustable hoods, and 4-bar scoops; contact-only silicone roller intake, realistic Nectar jams/bypasses, pure PhysX Hive torque tipping, per-robot real-code gamepad bindings, and **official Rule G407 officiating (including unconventional control & instant Red Card DQ in PK)**.
- **Interactive Outreach Showcase**: Teams worldwide can test-drive your actual robot in the lobby and scrimmage against it—with your team credit and authentic livery preserved.

To recreate your robot's real-world materials, articulated mechanisms, physics, and driving feel as accurately as possible—while avoiding common CAD import issues (missing/unused parts, all-silver shaders, misaligned trajectories, or mismatched controls)—please follow this checklist when submitting your robot.

> **Privacy & Open-Source Notice**:
> - BioBuzzSim is released under **[CC BY-NC-SA 4.0](https://github.com/ErmesLee/BioBuzzSim/blob/main/LICENSE)** (**strictly non-commercial**, free for the entire FTC community to practice and learn).
> - You do **NOT** need to share your Autonomous paths, vision pipelines, or any proprietary/competitive secrets—only exterior CAD and basic TeleOp/physics parameters are needed.
> - Your **team number, team name, robot name, and original livery** are fully credited and preserved in-game (in Red vs. Blue LAN matches, Blue-alliance robots keep your authentic chassis colors and only swap the side team number plates to FTC Blue).

---

## 1. Quick Submission Checklist

| Item | Required? | What to Include |
| :--- | :---: | :--- |
| **1. 3D Robot CAD** | **Required** | Public read-only **Onshape link** *(recommended)*, or `.glb` / `.gltf` / `.step` full assembly |
| **2. Real Robot Photos & Materials** | **Required** | 3–6 clear multi-angle photos + brief material breakdown (carbon, wood, 3D prints, acrylic, etc.) |
| **3. Articulated Sub-Assemblies** | **Required** | List of moving parts (wheels, intake rollers, flywheels, turret, hood, scoop) & motion ranges |
| **4. Physics & Ballistics Specs** | **Required** | Drivetrain speed or motor/wheel specs, Nectar behavior, full-hopper logic, launch angle & range |
| **5. TeleOp Controls / Code Ref** | **Recommended** | Default gamepad layout (or sanitized TeleOp & constants snippet for 1:1 feel) |
| **6. Attribution & License Consent** | **Required** | Team number, team name, robot name, optional plate font/graphic, and CC BY-NC-SA 4.0 confirmation |

---

## 2. CAD Export Guidelines (Avoiding Common Pitfalls)

> Every point below comes directly from lessons learned while onboarding real FTC competition robots into Unity 6.7:

1. **Preferred Formats (Best to Worst)**:
   - **Best**: **Public read-only Onshape link** *(eliminates wrong-configuration exports and broken hierarchies)*
   - **Good**: **`.glb` / `.gltf`** or **`.step` / `.stp`** assembly preserving separate parts/sub-assemblies
   - **Please avoid**: Single-mesh merged `.stl` or single-body `.obj` files (wheels, flywheels, turrets, hoods, and distinct materials cannot be separated or animated)
2. **Match Your Real Competition Build**:
   - **Hide or suppress unused test parts** (prototype brackets, removed slides, alternate mechanisms not mounted on the real robot).
   - **Hide tiny fasteners & loose wiring** (screws, nuts, washers, zip ties, and loose battery/XT30 cables)—this dramatically lowers polygon count and prevents stray wires from poking outside the bumpers.
3. **Keep Moving Sub-Assemblies Separate**:
   - Keep drivetrain wheels, intake roller(s), turret assembly, flywheels, adjustable hood/deflector, block gate, and Flower scoop/ramp as separate sub-assemblies or named parts so we can animate them accurately in-game.
4. **Export Home Pose & Normals**:
   - Keep the chassis resting flat and note which direction is **Forward** (usually the intake side).
   - Place any **Flower scoop / ramp / movable arm** in its **stowed position**.
   - Center the **turret** (if any) and set any **adjustable hood** to its resting or maximum elevation angle.
   - Preserve crisp hard edges/normals when exporting—do **not** apply global smooth-shading across flat plates (which makes carbon fiber or plywood panels look rounded/warped).
5. **Team Number Plates (Alliance Markers)**:
   - If your CAD includes static red/blue team number plates or 3D extruded digits, please note their part names so we can cleanly replace them with swappable Red/Blue alliance plates for LAN PK (preventing double-overlapping plates).

---

## 3. Real Robot Photos & Material Guide

CAD exports frequently flatten carbon fiber, birch plywood, 3D-printed PLA, and electronics into uniform light gray/silver. Please include:

1. **3–6 clear photos of the real robot**: Front, rear, left/right sides, top-down, plus close-ups of the intake and shooter.
2. **Brief material notes** (just a few bullet points):
   - Side plates / main frame: *(e.g., matte black CNC carbon fiber, laser-cut birch plywood, anodized aluminum, clear polycarbonate)*
   - 3D-printed parts (PLA / PETG / TPU): *(e.g., red intake rollers & brackets, black turret housing)*
   - Intake roller material & color: *(e.g., red 38A silicone star rollers, compliant green wheels, surgical tubing)*
   - Locations of REV Control/Expansion Hubs, battery, and Limelight/camera *(so they are shaded accurately instead of blending into plates)*
   - Team number plate graphic / font *(optional—attach an image or vector if you want your exact typography)*

---

## 4. Robot Physics & Ballistics Spec Sheet (Copy & Fill)

```markdown
### Basic Info
- Team Number & Name: FTC Team _____ (Team Name)
- Robot Name:
- Overall Envelope (L × W × H, mm or in): ___ × ___ × ___
- Approximate Competition Weight (with battery): ___ kg / ___ lb

### Drivetrain
- Drive Type: Mecanum / Other (specify)
- Speed Calibration (either option works):
  - Option A (Measured / Pedro / RoadRunner): Forward ___ m/s, Strafe ___ m/s, Max Yaw ___ deg/s
  - Option B (Hardware Estimate): Motor RPM / Gear Ratio (e.g., goBILDA 435 RPM / 13.7:1) + Wheel Diameter (e.g., 96 mm / 104 mm)

### Intake, Nectar (91 mm) & Full-Hopper Protection
- Legal Pollen Capacity: ___ (typically 4)
- Can a 5th/6th ball physically wedge in the intake throat? Yes / No
- Real physical behavior when touching a large Nectar (91 mm) ball (check one):
  - [ ] A. Intakes through the main path and shoots normally
  - [ ] B. Automatically routes out via a dedicated overhead/side bypass chute
  - [ ] C. Jams in the front intake roller; cleared via Outtake button or by releasing Intake and backing up / shaking off
  - [ ] D. Physically blocked from entering by a height bar / bumper
- Full-Hopper Overload Protection (if any):
  - e.g., Dual distance sensors confirmed for 0.50 s -> auto-stop intake / reverse slowly on trigger release / manual only

### Shooter, Turret & Ballistics
- Turret Type: None (fixed forward chassis aim) / Limited-range turret (specify arc & dead zone, e.g., 300° with front ±30° dead zone) / Continuous multi-turn (e.g., ±260° or 360°)
- Flywheel Setup: Single / Dual / Triple, wheel diameter ___ mm, default speed ___ RPM
- Launch Hood / Deflector:
  - [ ] Fixed elevation angle: approx. ___ deg from horizontal
  - [ ] Servo-adjustable hood: approx. ___ deg to ___ deg
- Firing Cadence & Gate Delay:
  - Shot interval: approx. ___ s/ball (e.g., 0.20 s)
  - Block gate / PTO open delay before feeding: None / Yes (approx. ___ s)
- Effective Scoring Range: approx. ___ m to ___ m (or ft) from target Hive center, typical arc apex height approx. ___ m
- Auto-Aim Capability: None / Turret yaw only / Yaw + distance-LUT RPM / Yaw + distance-LUT RPM + adjustable hood

### Flower Scoop / Field Interaction
- Flower Scoop or Ramp: None / Hinged flap / Closed-loop 4-bar linkage / Servo-string retractable ramp
- Deployed vs. stowed angle description:
```

---

## 5. TeleOp Controls & Driver Assists

BioBuzzSim stores **independent default PS5 DualSense / Xbox gamepad profiles per robot** (and players can still rebind any button in Settings).

- **Option A (Most Accurate — Recommended)**: Attach a link or snippet of your sanitized **TeleOp OpMode + Constants** (feel free to strip all Autonomous and vision code) so we can match speed scaling, gate delays, full-hopper behavior, and assists 1:1.
- **Option B (Simple Control Table)**:

```markdown
### Default Gamepad Controls (PS5 / Xbox)
- Left Stick: Drive / Strafe (Default: Field-Centric or Robot-Centric?)
- Right Stick X: Rotate
- Intake: e.g., L2 / LT
- Fire / Feed: e.g., R2 / RT
- Outtake / Eject: e.g., L1 / LB (Note: while holding Fire, does Outtake override Fire or get ignored?)
- Flower Scoop Down / Up: e.g., D-Pad Down / Up (or single-button toggle)
- Auto-Aim Toggle (if any): e.g., Cross / A, or always ON
- Manual Flywheel RPM Trim (if any): e.g., D-Pad Left/Right ±50 RPM, or automatic distance-LUT
- Pose / Heading Reset (if any): e.g., L3 / R1 (any anti-mispress guard such as idle sticks or !RT?)
- Special Driver Assists (if any, e.g., Hold-Square Auto-Face, Slow Mode, auto-align):
```

---

## 6. Open-Source License Confirmation

Please include this confirmation at the end of your Issue:

> "On behalf of **FTC Team XXXXX (Team Name)**, we confirm that BioBuzzSim may include our robot's exterior 3D model and basic parameters under the **CC BY-NC-SA 4.0 (Attribution-NonCommercial-ShareAlike 4.0)** license for free, non-commercial FTC community practice and education, retaining our team attribution and livery."

---

## 7. How to Submit (GitHub Issues Only)

Please submit your robot by opening a new **GitHub Issue**:  
https://github.com/ErmesLee/BioBuzzSim/issues/new

- **Suggested Issue Title**: `[Robot Submission] Team XXXXX <Team Name> - <Robot Name>`
- **What to include in the Issue**:
  1. Your completed **Section 4 (Spec Sheet)**, **Section 5 (Controls)**, and **Section 6 (License Confirmation)**;
  2. Drag and drop **3–6 real robot photos** (plus optional team plate font/graphic) directly into the Issue editor;
  3. Paste a **public read-only Onshape link** *(recommended)*, or a public download link (Google Drive / OneDrive / Dropbox) to your `.glb` / `.gltf` / `.step` package (smaller archives can also be attached directly to the Issue).
