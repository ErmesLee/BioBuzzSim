# BioBuzzSim

<p align="center">
  <b>简体中文</b> &nbsp;|&nbsp; <a href="README_EN.md">English</a>
</p>

[![Version](https://img.shields.io/badge/version-v1.0-16a34a?style=flat-square)](CHANGELOG.md)
[![Unity](https://img.shields.io/badge/Unity-6000.7.1f1%20(URP)-1f2937?style=flat-square&logo=unity)](https://unity.com/)
[![Languages](https://img.shields.io/badge/languages-6%20(ZH%20%7C%20EN%20%7C%20TW%20%7C%20ES%20%7C%20JA%20%7C%20KO)-0ea5e9?style=flat-square)](#3-局域网最高-2v2-红蓝对抗6-国语言与赛场音效)
[![License](https://img.shields.io/badge/license-CC%20BY--NC--SA%204.0-ef4444?style=flat-square)](LICENSE)
[![Platform](https://img.shields.io/badge/platform-Windows%2064--bit-2563eb?style=flat-square)](#从源码运行)

**FIRST Tech Challenge (FTC) 2026–2027 BIOBUZZ™** 3D 赛场驾驶模拟器，专为 **PS5 DualSense** 手柄驾驶熟练度训练、真实物理机制仿真与局域网红蓝对抗打造，内置开源参赛机型 **Team 19705 WXYZ · VESPA (Gen-1)**。

> [!NOTE]
> **`v1.0` 正式版现已发布！** Windows 64-bit 独立免安装压缩包请直接前往 [GitHub Releases](https://github.com/ErmesLee/BioBuzzSim/releases/latest) 下载 `BioBuzzSim_v1.0_Win64.zip`，解压后双击 `BioBuzzSim.exe` 即可开练（如 Windows SmartScreen 提示未知发布者，点击「更多信息 → 仍要运行」即可）。

---

## 实机预览

| 赛场转播视角 | 红方驾驶台视角 |
| :---: | :---: |
| ![BioBuzzSim Arena Broadcast View](docs/images/arena-broadcast.jpg) | ![BioBuzzSim Red Driver Station View](docs/images/driver-view.jpg) |

---

## 核心特性

### 1. 1:1 官方赛场建模与纯物理力臂翻转
- **官方尺寸精准还原**：依据 FTC 2026–2027 BIOBUZZ 官方场地组装图纸与竞赛手册 9.6 节搭建 `12 × 12 ft` 赛场、32 孔镂空 **Pollen**（`25 g`）与 **Nectar**（`41 g`）实模、正版 `tag36h11` AprilTag、`49.46 × 38.95 in` 外扩四脚中央 A-Frame（转轴高 `43.95 in`）以及 `20.0 × 14.0 × 11.625 in` 宽五边形红蓝 Hive Cell（双仓背对背 `18.8 in`，齐平五边形透明背板）。
- **无魔法开关的纯 PhysX 力臂翻转**：移除按球数/质量硬判的假翻转逻辑，由真实重力接触力矩、过心双稳态曲线与液压线性阻尼共同解算——仓底单排 `7` 颗 Pollen、`3N + 2P` 及「7 颗铺底 + 1 颗贴内背墙鞍位」因力臂较短稳固不翻，`8` 颗前铺底与 `3N + 3P` 物理倾翻并计 **+20 分**。

### 2. Team 19705 WXYZ · VESPA (Gen-1) 真车仿真
- **实车传动标定与 L1 四轮功分**：按实车两级皮带传动（`16T:80T` + `20T:52T` = `13:1`，`461.5 RPM`）标定满载极速（前进 `2.06 m/s`、横移 `1.80 m/s`、旋转 `370°/s`），复刻四轮 L1 功率归一化与无头/有头切换。
- **接触式滚轮吸球与大球自动分拣**：零隔空吸球，球体必须物理接触旋转硅胶星轮后被切向卷入后球道；`91 mm` Nectar 大球接触滚轮后沿上部大球通道自动前吐，不进入 Pollen 发射仓。
- **双传感器满球保护（1:1 复刻真车代码）**：完整模拟 `disF` / `disB` 各自 `40 ms` 防抖与 `0.50 s` 满球确认——满 4 颗后按住 `L2` 自动停转阻断续吸、松开 `L2` 低速反转（`-0.30`）轻推散球并自动吐出窗口期卡在前喉的第 5 颗球，同时底栏弹仓点亮真车同款绿灯锁定。
- **闭环四连杆花铲与防卡滞保护**：舵机摇臂、连杆与花铲通过 YZ 平面两圆交点实时解算（`0.000 mm` 销轴误差），内置下放防抱 Hive 架与花筒内收铲防卡绿管扫掠保护。
- **360° 自动瞄准与风阻解析补偿**：炮台自动瞄准 34° 倾斜五边形开口喉部，并针对镂空 Pollen 线性空气阻力（`linearDamping = 0.25`）接入闭式解析速度补偿，支持近/斜/远各射道精准入仓。

### 3. 局域网最高 2v2 红蓝对抗、6 国语言与赛场音效
- **免服务器局域网最高 2v2 红蓝 PK（类 MC 自动搜房）**：内置 50 Hz 主机权威差量压缩 UDP 联机引擎（IPv4 Multicast + 多网卡子网广播 + 主动搜房自动列出同网房间，保留手动 IP / `127.0.0.1` 直连兜底），支持 1 房主 + 最多 3 客机，进房后可自由点选 **红 1 / 红 2 / 蓝 1 / 蓝 2** 任意空位，红蓝两边都有人才能开赛（`1v1` / `2v1` / `1v2` / `2v2`）；每台车独立出生点与 4 颗预装球，本地玩家车顶悬浮指示标，蓝方车保留原版红铝车身、仅换装两侧蓝底白字 `19705` 队号牌；支持 **2:00 红蓝对抗 PK** 与 **局域网自由联机**。
- **官方规则 G407 双向判罚与红牌判负**：每台车独立计时监控超过 4 颗球超持，超时未吐出将判 **Major Foul（直接给对方 +20 分）**、每 3 秒追罚与黄/红牌；在 2:00 红蓝 PK 中，**两黄变红触发红牌将立即 DQ 判负，对方直接获胜**！
- **单人练习模式**：保留 **自由练习（Free Practice）** 与官方 **2:00 手动计时挑战（Timed Challenge）**（1:00 解锁 Nectar、0:30 Endgame 提示、本地 Top 5 排行榜与终局加分统计）。
- **6 国语言即时切换（i18n）**：内置 **简体中文 / English / 繁體中文 / Español / 日本語 / 한국어** 全界面实时热切换（首次启动自动匹配系统语言，可在「设置 → 画面音效 → 界面语言」下拉栏中直接点选，内置韩文 `Malgun Gothic` 动态回退字体保证零缺字）。
- **Team 19705 红黑主题 MoSim 风格界面与全手柄导航**：全屏实景主菜单、FIRST 转播底栏、MoSim 风格联机大厅、单人暂停真正冻结物理时间轴（`Time.timeScale = 0`）；支持 PS5 手柄全界面导航与 PS5 / 键盘全动作自定义改键（键盘默认全空）。
- **官方赛场原声 + 44.1 kHz 机器音效**：内置官方 FTC 赛场原声（3-2-1 语音倒计时、TeleOp 三声电铃、30 秒 Endgame 长汽笛与 0:00 终场蜂鸣器），叠加 23 组程序合成机器音效（麦轮电机变速、滚轮功率变调、升调吸球、双飞轮发射、花铲舵机、Hive 翻转和弦与 56 颗球碰撞），支持设置页调节主音量。

---

## 默认 PS5 DualSense 键位

默认键位 1:1 对齐 Team 19705 `VespaGoBildaTeleOp` 布局，所有功能键与键盘键位均可在游戏内 **设置 → 按键设置** 中自定义修改（键盘默认全空）：

| 按键 | 功能 | 说明 |
| --- | --- | --- |
| **左摇杆** | 麦轮全向平移 | 默认红方无头模式（Field-Centric） |
| **右摇杆 (X)** | 车身原地旋转 | — |
| **`L2`** (> 0.10) | 吸球滚轮 Intake | 满 4 颗确认锁定后按住自动停转 |
| **`R2`** (> 0.10) | 供球并发射 Pollen | 同步前推球道并由 360° 炮台连续发射 |
| **`L1`** | 反转吐球 Outtake | 最高优先级强制吐球 |
| **`R1`** | 慢速微调 Slow Mode | 精细对位花筒与停车区 |
| **`十字键 ↓` / `↑`** | 花铲下放 / 收起 | 铲出 4 座 Flower 内堆叠的 Pollen |
| **`十字键 ←` / `→`** | 手动旋转炮台 | 仅在关闭自动瞄准时生效 |
| **`×` (Cross)** | 开关自动瞄准 | 默认开启 |
| **`Create`** | 切换无头 / 有头 | Field-Centric ↔ Robot-Centric |
| **`L3`** | 恢复默认红方零点 + 重开自瞄 | 同时按下 `L3 + R3` 防误触 |
| **`Options`** | 暂停菜单 / UI | 仅菜单界面启用手柄导航（`×` 确认、`○` 返回、`L1/R1` 切页） |

---

## 从源码运行

### 环境要求
- **Unity `6000.7.1f1`**（Unity 6.7 LTS，含 Universal Render Pipeline 与 Windows Build Support）
- **PS5 DualSense** 手柄（USB 或蓝牙连接，亦可在设置页绑定自定义键盘键位）

### 运行步骤
1. 克隆仓库：
   ```bash
   git clone https://github.com/ErmesLee/BioBuzzSim.git
   ```
2. 使用 **Unity Hub** 打开克隆下来的 `BioBuzzSim` 工程目录（确保选择 Unity **`6000.7.1f1`**）。
3. 在 Unity Editor 中打开主场景：`Assets/Scenes/BioBuzzArena.unity`。
4. 点击顶部 **Play** 按钮即可开始练习（推荐使用 `16:9` / `1920×1080` Game 视图）。

完整历代更新记录请参阅 [CHANGELOG.md](CHANGELOG.md)（英文版：[CHANGELOG_EN.md](CHANGELOG_EN.md)）。

---

## 项目结构

```text
BioBuzzSim/
├── Assets/
│   ├── Audio/FTC/             # 官方 FTC 赛场原声音效（3-2-1 倒计时、TeleOp 三声铃、Endgame 汽笛、终场蜂鸣）
│   ├── Meshes/                # 程序化 32 孔 Pollen/Nectar、五边形 GoalRib、齐平背板与蓝方 19705 号牌网格
│   ├── Models/                # Team 19705 VESPA Gen-1 拆件模型 (VESPA_19705.glb)
│   ├── Scenes/
│   │   └── BioBuzzArena.unity # 主赛场场景
│   ├── Scripts/
│   │   ├── Audio/             # 44.1 kHz 程序化音效与声道池管理 (BioBuzzAudioManager)
│   │   ├── Editor/            # 网格与贴图生成工具 (BioBuzzMeshFactory / TextureFactory)
│   │   ├── Field/             # Hive 物理翻转、赛场重置、多机位相机 Rig
│   │   ├── Game/              # 赛程计分、双向 G407 判罚、键位存储与 6 国语言词典 (BioBuzzLocalization)
│   │   ├── Network/           # 60 Hz 局域网 UDP 主从同步与房间发现引擎 (BioBuzzLanManager)
│   │   └── Robot/             # VESPA 麦轮底盘、滚轮吸球、四连杆花铲、自瞄弹道炮台与远程输入抽象
│   └── UI/                    # MoSim 风格 UI Toolkit 界面、多语言控制器与中/韩动态字体 (YaHei / Malgun)
├── docs/images/               # README 实机预览截图
├── README_EN.md               # 英文版项目说明
├── CHANGELOG.md               # 中文版本更新日志 (v0.1 ~ v1.0)
├── CHANGELOG_EN.md            # 英文版本更新日志 (v0.1 ~ v1.0)
└── LICENSE                    # CC BY-NC-SA 4.0 非商业开放源码协议
```

---

## 致谢与声明

- **作者**：**LGXXXXXX**（FTC **Team 19705 WXYZ** 队长）
- **AI 协作开发**：**Gemini 4 Neon**
- **机器人模型与控制参考**：**Team 19705 WXYZ**（开源 *VESPA Gen-1* 机械结构与控制逻辑参考）
- **界面风格参考**：**MoSimulator (MoSim)** 与 *FIRST* Live Broadcast 转播界面
- **免责声明**：本项目为社区非官方 FTC 练习模拟器，与 *FIRST®* 或 *FIRST®* Tech Challenge 官方无隶属或背书关系；赛季规则与赛场尺寸参考公开的 FTC 2026–2027 BIOBUZZ 赛季文档。
- **赛场音频版权声明**：`Assets/Audio/FTC/` 目录下的官方赛场提示音（3-2-1 倒计时语音、TeleOp 三声铃、Endgame 汽笛及终场蜂鸣器，取材自官方合作赛区仓库 `FIRSTChesapeake/FTC-Match-Timer`）版权归 *FIRST®* 所有，仅用于 FTC 社区非商业训练练习，**不包含在下方本项目的授权协议范围内**。

---

## 许可协议

Copyright (c) 2026 **LGXXXXXX** (Captain of FTC Team 19705 WXYZ).

本项目源代码与自制资产采用 **[CC BY-NC-SA 4.0（署名-非商业性使用-相同方式共享 4.0 国际许可协议）](LICENSE)** 开放共享（不含 `Assets/Audio/FTC/` 下归 *FIRST®* 所有的官方赛场原声音效）：
- **署名（BY）**：使用、转发或二次开发须保留原作者 **LGXXXXXX** 署名及本仓库链接。
- **非商业性使用（NC）**：**严禁用于任何商业用途**（禁止售卖、收费打包分发、商业培训机构闭源收费捆绑等）。
- **相同方式共享（SA）**：欢迎 FTC 社区队伍免费学习、练习与二改；若公开分发修改后的版本，必须采用相同的 **CC BY-NC-SA 4.0** 协议继续开放共享。
