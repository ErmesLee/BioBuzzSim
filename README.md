# BioBuzzSim

<p align="center">
  <b>简体中文</b> &nbsp;|&nbsp; <a href="README_EN.md">English</a>
</p>

[![Release](https://img.shields.io/badge/release-v1.2.2-16a34a?style=flat-square)](https://github.com/ErmesLee/BioBuzzSim/releases/latest)
[![Unity](https://img.shields.io/badge/Unity-6000.7.1f1%20(URP)-1f2937?style=flat-square&logo=unity)](https://unity.com/)
[![Languages](https://img.shields.io/badge/languages-6%20(ZH%20%7C%20EN%20%7C%20TW%20%7C%20ES%20%7C%20JA%20%7C%20KO)-0ea5e9?style=flat-square)](#4-局域网联机与交互界面)
[![License](https://img.shields.io/badge/license-CC%20BY--NC--SA%204.0-ef4444?style=flat-square)](LICENSE)
[![Platform](https://img.shields.io/badge/platform-Windows%2064--bit-2563eb?style=flat-square)](#从源码运行)

面向 **FIRST Tech Challenge (FTC) 2026–2027 BIOBUZZ™** 赛季的 3D 赛场驾驶模拟器，基于 Unity 6.7 LTS 构建，涵盖真实物理仿真、红方双车自动阶段规划与 PedroPathing 代码导出、PS5 DualSense 手柄操控训练以及免服务器局域网 2v2 红蓝对抗。当前内置 **Team 19705 WXYZ** 的三款实车：**VESPA 1 代**、**VESPA 2 代（TORNADO）** 与 **Ri3D**。

> [!TIP]
> **Windows 免安装版本**：前往 [GitHub Releases](https://github.com/ErmesLee/BioBuzzSim/releases/latest) 下载最新 `v1.2.2` 压缩包 `BioBuzzSim_v1.2.2_Win64.zip`，解压后运行 `BioBuzzSim.exe` 即可使用。若系统弹出 Windows SmartScreen 提示，选择「更多信息 → 仍要运行」。

---

## 实机预览

| 赛场转播视角（红方 VESPA 2 vs 蓝方 Ri3D） | 红方驾驶台视角 |
| :---: | :---: |
| ![BioBuzzSim Arena Broadcast View](docs/images/arena-broadcast.jpg) | ![BioBuzzSim Red Driver Station View](docs/images/driver-view.jpg) |

| Team 19705 三款实车阵容（VESPA 1 · VESPA 2 · Ri3D） | 碳纤维 / 桦木板 / 3D 打印件细节特写 |
| :---: | :---: |
| ![Team 19705 Three-Robot Lineup](docs/images/robots-lineup.jpg) | ![VESPA 2 TORNADO and Ri3D Detail](docs/images/robots-detail.jpg) |

---

## 核心特性

### 1. 1:1 赛场建模与物理翻转
- **官方尺寸还原**：依据 FTC 2026–2027 BIOBUZZ 官方场地组装手册与竞赛规则 9.6 节建模，完整还原 `12 × 12 ft` 赛场、32 孔镂空 Pollen 与 Nectar、官方 `tag36h11` AprilTag、中央四脚 A-Frame 支架以及五边形红蓝 Hive Cell。
- **纯 PhysX 力臂翻转**：Hive 倾翻由真实重力接触力矩、过心双稳态曲线与阻尼共同解算，不使用球数或质量阈值硬判。7 颗 Pollen 铺底、`3N + 2P` 及「7 颗铺底 + 1 颗贴背墙」均保持稳定，8 颗前铺底或 `3N + 3P` 触发物理倾翻并计 +20 分。

### 2. Team 19705 WXYZ 三款实车仿真

赛前设置与局域网大厅支持自由切换三款实车。整车按实车区分碳纤维、桦木板、3D 打印件与 REV Hub 材质，麦轮、飞轮、炮台、挡板、滚轮与阻挡门均随实际工况实时运动：

| 车型 | 底盘速度（前进 / 横移 / 转向） | 发射机构与自瞄 | 进料与大球 Nectar | 花铲机构 |
| :--- | :--- | :--- | :--- | :--- |
| **VESPA 1 代** | `2.28 m/s` / `1.98 m/s` / `415°/s` | 固定 `73°` 挡板、双飞轮 `4200 RPM`、`300°` 炮台（前 `60°` 死区禁射） | 接触式滚轮进料，上部通道自动排出 Nectar，双传感器满 4 球停转 | 闭环四连杆花铲 |
| **VESPA 2 代（TORNADO）** | `2.16 m/s` / `1.75 m/s` / `332°/s`，支持按住 `□` 自动朝向 | 三飞轮、距离联动 RPM 与 `48°–78°` 可调挡板、`±260°` 炮台、含 `0.15 s` 开门延时 | 窄球路高速进料，满 4 球自动停转；Nectar 会卡在进料口，可通过 `L1` 吐出或倒车甩脱 | 闭环四连杆花铲 |
| **Ri3D** | `2.34 m/s` / `2.02 m/s` / `430°/s` | 固定 `60°` 前射双飞轮，通过底盘转向对准 Hive 发射 | 宽幅 38A 硅胶滚轮与木板球路；Nectar 会卡在进料口，可通过 `L1` 吐出或倒车甩脱 | 舵机拉绳可回收斜坡 |

- **底盘与弹道物理**：修正无头模式下的斜向与边走边转掉速问题；发射初速度实时叠加底盘平移与炮台偏心线速度，并保留镂空 Pollen 的线性空气阻力。
- **接触式进料与防卡保护**：无隔空吸球，球体必须接触旋转滚轮后卷入；花铲下放与收起内置防挂支架及防卡花筒保护。
- **社区车型收录**：欢迎各支 FTC 队伍通过 GitHub Issue 提交自家实车外观 CAD 与基础参数，在局域网 2v2 中使用本队车型实战演练。详见 **[参赛车型收录指南](docs/ROBOT_SUBMISSION_GUIDE.md)**（[English Guide](docs/ROBOT_SUBMISSION_GUIDE_EN.md)）。

### 3. 红方双车自动阶段规划与 PedroPathing 导出
- **2D 贝塞尔可视化规划**：支持在 2D 赛场平面图上为红 1 与红 2 自由添点、拖动曲线手柄与朝向箭头，或直接输入精确坐标、朝向角、起步延时、等待时间与发射时长。途中与到位动作支持独立的 3 态花铲控制（保持 / 放铲 / 收铲）、吸球、自瞄与吐球组合。
- **双车冲突预览与 3D 实机验证**：规划界面内置 2D 时间轴回放与双车碰撞预警；启动后在真实 3D PhysX 赛场中运行，可选 **30s 自动演练**（支持倍速播放，按官方 Table 10-2 仅计出线 +3、停靠 +5 与翻巢 +20）或 **2:30 完整正赛**（自动阶段结束后直接无缝切入 2:00 手动操控）。
- **自定义坐标系零点**：不同队伍可在右侧面板自由设定零点与坐标轴旋转角，支持左下角 PedroPathing（`0..144 in`）、场地中心（`-72..+72 in`）、赛场四角、任意 `X / Y / θ°` 偏移、一键「当前点设零」「起点归零（含朝向）」以及 `Shift + 点击地图` 直接落零点，2D 赛场图同步显示 `+X / +Y` 坐标轴。
- **JSON 共享与 PedroPathing 代码导出**：支持通过剪贴板一键复制或导入双车路线 JSON，并按当前零点坐标系直接导出标准 PedroPathing `PathBuilder` Java 代码（以下为实测三翻自动中的红 2 协同路径示例）：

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

### 4. 局域网联机与交互界面
- **免服务器局域网最高 2v2 红蓝对抗**：内置 50 Hz 主机权威差量同步 UDP 引擎，支持同一局域网或手机热点下自动发现房间，同时保留手动 IP 直连。支持 1 名房主与最多 3 名客机自由选择红 1、红 2、蓝 1、蓝 2 槽位及各自车型，红蓝双方均至少有 1 人即可开赛。蓝方车型保留原版车身涂装，仅替换两侧队号牌为联盟蓝色。
- **官方 G407 持球判罚与红牌判负**：按单车独立监测超持状态，包含正常弹仓、车顶或车内卡球、卡口大球以及车角贴紧双围栏围成的角落圈球。遵循官方约 3 秒瞬时宽限期，超时判罚大犯规并给对方加 20 分；在 2:00 红蓝对抗中，累计两张黄牌触发红牌立即判负。
- **单人训练模式**：提供自由练习与 2:00 官方计时挑战，包含 1:00 Nectar 解锁、0:30 Endgame 提示、终场 Cell / Garden / Park 自动结算及本地成绩记录。
- **多语言、多分辨率与全手柄操控**：支持简体中文、English、繁體中文、Español、日本語、한국어 6 种语言，首次启动提供语言选择页并可在设置中随时切换；支持全屏、全屏窗口与窗口模式及多分辨率适配；全部菜单与下拉框均支持 PS5 手柄导航，并可按车型自定义手柄与键盘键位。
- **官方赛场音频与机器音效**：内置官方 3-2-1 倒计时、TeleOp 开赛电铃、Endgame 汽笛与终场蜂鸣器，叠加 44.1 kHz 程序合成机器与碰撞音效。

---

## 默认 PS5 DualSense 键位

默认键位按车型独立保存，分别对齐 VESPA 1 代与 VESPA 2 代实车比赛程序；全部手柄与键盘键位均可在「设置 → 按键设置」中按车型修改（键盘默认未绑定）：

| 功能 | **VESPA 1 代** | **VESPA 2 代（TORNADO）** | **Ri3D** | 说明 |
| :--- | :---: | :---: | :---: | :--- |
| 麦轮全向平移 | 左摇杆 | 左摇杆 | 左摇杆 | 默认无头场地坐标系 |
| 车身原地旋转 | 右摇杆 (X) | 右摇杆 (X) | 右摇杆 (X) | — |
| 吸球滚轮 | **`L2`** | **`L2`** | **`L2`** | 满 4 颗后自动停转防超持 |
| 供球并发射 | **`R2`** | **`R2`** | **`R2`** | VESPA 1 前 60° 死区禁射；VESPA 2 含 0.15 s 开门延时 |
| 反转吐球 | **`L1`** | **`L1`** | **`L1`** | VESPA 2 在按住 `R2` 发射期间不触发吐球 |
| 花铲下放 / 收起 | **`十字键 ↓ / ↑`** | **`十字键 ↓ / ↑`** | **`十字键 ↓ / ↑`** | 用于铲出 Flower 内堆叠的 Pollen |
| 自动朝向 | 未绑定 | **`□` (Square)** | 未绑定 | 按住自动将车头或车尾对齐移动方向 |
| 恢复默认零点 + 自瞄 | **`L3`** | **`R1`** | **`L3`** | 分别带防误触保护，对齐实车定位重置键位 |
| 飞轮转速 `±50 RPM` | **`十字键 ← / →`** | 未绑定 | **`十字键 ← / →`** | VESPA 2 默认按距离自动查表，可自行重绑 |
| 开关自动瞄准 | **`×` (Cross)** | 未绑定 | 未绑定 | VESPA 2 全程开启自瞄；Ri3D 为固定前射 |
| 切换无头 / 有头 | **`Create`** | 未绑定 | **`Create`** | VESPA 2 默认保持无头模式 |
| 慢速模式 | 未绑定 | 未绑定 | 未绑定 | 可在按键设置中按需自行绑定 |
| 暂停菜单 | **`Options`** | **`Options`** | **`Options`** | 菜单内 `×` 确认、`○` 返回、`L1 / R1` 切页 |

---

## 从源码运行

### 环境要求
- **Unity `6000.7.1f1`**（含 Universal Render Pipeline 与 Windows Build Support）
- **PS5 DualSense** 手柄（USB 或蓝牙连接，也可在设置中配置键盘键位）

### 运行步骤
1. 克隆仓库：
   ```bash
   git clone https://github.com/ErmesLee/BioBuzzSim.git
   ```
2. 使用 Unity Hub 以 **`6000.7.1f1`** 版本打开 `BioBuzzSim` 目录。
3. 打开主场景 `Assets/Scenes/BioBuzzArena.unity`。
4. 点击顶部 **Play** 即可运行（推荐 `16:9` / `1920×1080` 视图）。

完整版本记录请参阅 [CHANGELOG.md](CHANGELOG.md)（英文版：[CHANGELOG_EN.md](CHANGELOG_EN.md)）。

---

## 项目结构

```text
BioBuzzSim/
├── Assets/
│   ├── Audio/FTC/             # 官方 FTC 赛场原声音效
│   ├── Meshes/                # 程序化 Pollen/Nectar、五边形 Hive 与红蓝队号牌网格
│   ├── Models/                # Team 19705 三款实车模型 (VESPA_19705 / VESPA2_TORNADO / VESPA_RI3D)
│   ├── Physics/               # 底盘、围栏与赛场元素物理材质
│   ├── Prefabs/               # 三款参赛车预制体
│   ├── Scenes/
│   │   └── BioBuzzArena.unity # 主赛场场景
│   ├── Scripts/
│   │   ├── Audio/             # 程序化音效与声道池管理 (BioBuzzAudioManager)
│   │   ├── Editor/            # 网格与贴图生成工具
│   │   ├── Field/             # Hive 物理翻转、赛场重置与多机位相机
│   │   ├── Game/              # 计分、G407 判罚、自动路线模型与导出、键位与多语言词典
│   │   ├── Network/           # 50 Hz 局域网 2v2 UDP 同步与房间发现 (BioBuzzLanManager)
│   │   └── Robot/             # 麦轮底盘、自动纯追踪跟随、接触式吸球、花铲与自瞄发射机构
│   └── UI/                    # UI Toolkit 界面、2D 自动规划编辑器、手柄导航与动态字体
├── docs/
│   ├── images/                # 实机预览截图
│   ├── ROBOT_SUBMISSION_GUIDE.md     # 参赛车型收录指南（中文）
│   └── ROBOT_SUBMISSION_GUIDE_EN.md  # Robot Submission Guide (English)
├── README_EN.md               # 英文版项目说明
├── CHANGELOG.md               # 中文更新日志
├── CHANGELOG_EN.md            # 英文更新日志
└── LICENSE                    # CC BY-NC-SA 4.0 许可协议
```

---

## 致谢与声明

- **作者**：**LGXXXXXX**（FTC **Team 19705 WXYZ** 队长）
- **AI 协作开发**：**Gemini 4 Neon**
- **机器人模型与控制参考**：**Team 19705 WXYZ**（VESPA 1 代、VESPA 2 代与 Ri3D 机械结构及实车程序）
- **界面风格参考**：**MoSimulator (MoSim)** 与 *FIRST* Live Broadcast 转播界面
- **免责声明**：本项目为社区非官方 FTC 练习模拟器，与 *FIRST®* 或 *FIRST®* Tech Challenge 官方无隶属或背书关系；赛场尺寸与规则参考公开的 FTC 2026–2027 BIOBUZZ 赛季文档。
- **赛场音频版权声明**：`Assets/Audio/FTC/` 目录下的官方赛场提示音取材自 `FIRSTChesapeake/FTC-Match-Timer`，版权归 *FIRST®* 所有，仅用于 FTC 社区非商业训练，**不包含在下方本项目的授权协议范围内**。

---

## 许可协议

Copyright (c) 2026 **LGXXXXXX** (Captain of FTC Team 19705 WXYZ).

本项目源代码与自制资产采用 **[CC BY-NC-SA 4.0（署名-非商业性使用-相同方式共享 4.0 国际许可协议）](LICENSE)** 开放共享（不含 `Assets/Audio/FTC/` 下归 *FIRST®* 所有的官方赛场音频）：
- **署名（BY）**：使用、转发或二次开发须保留原作者 **LGXXXXXX** 署名及本仓库链接。
- **非商业性使用（NC）**：禁止用于任何商业用途，包括但不限于售卖、收费打包分发或商业机构闭源捆绑。
- **相同方式共享（SA）**：欢迎 FTC 社区队伍免费学习、练习与修改；若公开分发衍生版本，须采用相同的 **CC BY-NC-SA 4.0** 协议。
