# BioBuzzSim

<p align="center">
  <b>简体中文</b> &nbsp;|&nbsp; <a href="README_EN.md">English</a>
</p>

[![Release](https://img.shields.io/badge/release-v1.1.1-16a34a?style=flat-square)](https://github.com/ErmesLee/BioBuzzSim/releases/latest)
[![Unity](https://img.shields.io/badge/Unity-6000.7.1f1%20(URP)-1f2937?style=flat-square&logo=unity)](https://unity.com/)
[![Languages](https://img.shields.io/badge/languages-6%20(ZH%20%7C%20EN%20%7C%20TW%20%7C%20ES%20%7C%20JA%20%7C%20KO)-0ea5e9?style=flat-square)](#3-局域网最高-2v2-红蓝对抗6-国语言与全手柄界面)
[![License](https://img.shields.io/badge/license-CC%20BY--NC--SA%204.0-ef4444?style=flat-square)](LICENSE)
[![Platform](https://img.shields.io/badge/platform-Windows%2064--bit-2563eb?style=flat-square)](#从源码运行)

**FIRST Tech Challenge (FTC) 2026–2027 BIOBUZZ™** 3D 赛场驾驶模拟器，专为 **PS5 DualSense** 手柄驾驶熟练度训练、真实物理机制仿真与局域网最高 **2v2** 红蓝对抗打造，内置 **Team 19705 WXYZ** 三代实战车型：**VESPA Gen-1**、**VESPA Gen-2「TORNADO」** 与 **Ri3D**。

> [!TIP]
> **Windows 免安装直接开练**：最新 **`v1.1.1` 正式版** 已支持三款 19705 实车、VESPA 1/2 分车型实车默认键位、实车 V3.00 弹道、非常规 G407 判罚与多分辨率显示，可前往 [GitHub Releases](https://github.com/ErmesLee/BioBuzzSim/releases/latest) 下载 `BioBuzzSim_v1.1.1_Win64.zip`，解压后双击 `BioBuzzSim.exe` 即可开练（如 Windows SmartScreen 提示未知发布者，点击「更多信息 → 仍要运行」）。

---

## 实机预览

| 赛场转播视角（红方 VESPA 2 vs 蓝方 Ri3D） | 红方驾驶台视角 |
| :---: | :---: |
| ![BioBuzzSim Arena Broadcast View](docs/images/arena-broadcast.jpg) | ![BioBuzzSim Red Driver Station View](docs/images/driver-view.jpg) |

| Team 19705 三款实车阵容（Gen-1 · Gen-2 TORNADO · Ri3D） | 碳纤维 / 桦木板 / 3D 打印件细节特写 |
| :---: | :---: |
| ![Team 19705 Three-Robot Lineup](docs/images/robots-lineup.jpg) | ![VESPA 2 TORNADO and Ri3D Detail](docs/images/robots-detail.jpg) |

---

## 核心特性

### 1. 1:1 官方赛场建模与纯物理力臂翻转
- **官方尺寸精准还原**：依据 FTC 2026–2027 BIOBUZZ 官方场地组装图纸与竞赛手册 9.6 节搭建 `12 × 12 ft` 赛场、32 孔镂空 **Pollen**（`25 g`）与 **Nectar**（`41 g`）实模、正版 `tag36h11` AprilTag、`49.46 × 38.95 in` 外扩四脚中央 A-Frame（转轴高 `43.95 in`，隐藏压在地垫下的 Under Tile Strips）以及 `20.0 × 14.0 × 11.625 in` 宽五边形红蓝 Hive Cell（双仓背对背 `18.8 in`，齐平五边形透明背板）。
- **无魔法开关的纯 PhysX 力臂翻转**：移除按球数/质量硬判的假翻转逻辑，由真实重力接触力矩、过心双稳态曲线与液压线性阻尼共同解算——仓底单排 `7` 颗 Pollen、`3N + 2P` 及「7 颗铺底 + 1 颗贴内背墙鞍位」因力臂较短稳固不翻，`8` 颗前铺底与 `3N + 3P` 物理倾翻并计 **+20 分**。

### 2. Team 19705 WXYZ 三款实车物理仿真

支持在赛前设置与局域网大厅自由切换三款 Team 19705 实车（独立碳板 / 桦木板 / 3D 打印 PLA / 金属与双 Hub 材质区分，三车统一原版 `19705` 运动队号字体，全车麦轮、中间轴、Pinpoint 定位全向轮、飞轮、球道滚轮与阻挡门实时物理联动）：

| 车型 | 标定底盘速度（前进 / 横移 / 转向） | 发射机构与自瞄特性 | 进料与大球 Nectar 物理 | 花铲结构 |
| :--- | :--- | :--- | :--- | :--- |
| **VESPA Gen-1** | `2.28 m/s` / `1.98 m/s` / `415°/s` | 固定 `73°` 挡板 + 双 `77 mm` 飞轮（`4200 RPM`，`←/→ ±50`）；`300°` goBILDA 炮台（前 `±30°` 共 `60°` 死区禁射） | 接触式滚轮吸球 + 上部大球通道自动前吐；`disF`/`disB` 满 4 球停转、松 `L2` 低速反转（`-0.30`）退卡球 | 闭环 YZ 四连杆花铲（`0.000 mm` 误差） |
| **VESPA Gen-2「TORNADO」** | `2.16 m/s` / `1.75 m/s` / `332°/s`（Pedro 实测标定，按住 `□` 开启 **Auto-Face**） | 三飞轮龙卷风（`3×104.6 mm`）+ 实车 **V3.00** 8 锚点距离联动 RPM（`4210 → 4540+ RPM`）+ Axon 可调 `48°–78°` 挡板 + `0.15 s` Block/PTO 开门延时；`±260°` 无死角连续炮台 | 窄球路高速进料（单电机 PTO 满 4 球 `0.50 s` 自动停转）；**大球 Nectar 卡在进料口**，按 `L1` 强力吐出或松开 `L2` 倒车/甩车惯性甩脱 | 闭环 YZ 四连杆花铲 |
| **Ri3D** | `2.34 m/s` / `2.02 m/s` / `430°/s`（72h 激光切割桦木板轻量化机身） | 还原 72 小时 Ri3D 扎带固定 `60°` 独立双飞轮前射（无炮台旋转，用麦轮车头对准 Hive 发射，`4200 RPM` 覆盖 `1.20–1.75 m` 甜区，`←/→ ±50 RPM` 调射程） | 自制浇筑 38A 硅胶宽滚轮 + `74 mm` 木板球路；**大球 Nectar 卡在进料口**，按 `L1` 吐出或松 `L2` 甩车脱困 | `304 mm` 舵机绞盘拉绳可回收斜坡 |

- **真实底盘与牛顿移动发射**：采用欧氏平移归一化 + 对角麦轮效率与顺滑转弯配比，消除无头斜向与边走边转掉速；发射弹道实时叠加底盘平移与炮台偏心线速度，并保留镂空 Pollen 线性空气阻力（`linearDamping = 0.25`）。
- **接触式滚轮与防卡滞保护**：零隔空吸球，球体必须物理接触旋转硅胶滚轮后被切向卷入；内置下放防抱 Hive A-Frame 支架与花筒内收铲防卡绿管扫掠保护。
- **欢迎各 FTC 队伍投稿车型**：想在局域网 2v2 里开自己队的真实战车同场配合或约战？请参阅 **[参赛车型收录指南](docs/ROBOT_SUBMISSION_GUIDE.md)**（[English Guide](docs/ROBOT_SUBMISSION_GUIDE_EN.md)）通过 GitHub Issue 免费提交外观 CAD 与基础参数（无需自动路线或机密代码，完整保留贵队署名与原版涂装）。

### 3. 局域网最高 2v2 红蓝对抗、6 国语言与全手柄界面
- **免服务器局域网最高 2v2 红蓝 PK（类 MC 自动搜房）**：内置 **50 Hz** 主机权威差量压缩 UDP 联机引擎（IPv4 Multicast + 多网卡子网广播 + 主动搜房自动列出同网房间，保留手动 IP / `127.0.0.1` 直连兜底），支持 1 房主 + 最多 3 客机自由点选 **红 1 / 红 2 / 蓝 1 / 蓝 2** 任意空位，每人可独立选择三款车型，红蓝双方均至少有 1 人即可开赛（`1v1` / `2v1` / `1v2` / `2v2`）；蓝方车保留 Team 19705 原版车身涂装，仅将两侧插槽队号牌换装为联盟蓝底白字 `19705`。
- **官方规则 G407 非常规持球判罚与红牌判负**：按车独立监控超过 4 颗球超持——除正常进料口外，**球在车顶 / 车内卡球、卡口 Nectar 及车角贴紧双围栏（`≤ 4.5 cm`）围住的角落三角形圈球**均计入控球数；严格对齐官方 `MOMENTARY ≈ 3.0 s` 瞬时口头警告宽限期，超时未吐出/让开将判 **Major Foul（给对方 +20 分）**、每 `3.0 s` 追罚与黄/红牌；在 **2:00 红蓝 PK** 中，**两黄变红触发红牌将立即 DQ 判负，对方直接获胜**！
- **单人练习模式**：内置 **自由练习（Free Practice）** 与官方 **2:00 手动计时挑战（Timed Challenge）**（1:00 解锁 Nectar、0:30 Endgame 提示、本地 Top 5 排行榜与终局 Cell / Garden / Park 结算）。
- **开屏 6 国语言选择与实时热切换（i18n）**：支持 **简体中文 / English / 繁體中文 / Español / 日本語 / 한국어**，首次启动弹出 6 语欢迎页自动高亮系统语言，并可在「设置 → 画面音效 → 界面语言」下拉栏随时切换（内置韩文 `Malgun Gothic` 动态回退字体保证零缺字）。
- **多分辨率与三种显示模式**：支持 **全屏模式（切窗隐藏）**、**全屏窗口模式（切窗不隐藏）**、**窗口模式** 与全套自适应分辨率下拉选择，自动持久化保存。
- **Team 19705 红黑主题 MoSim 风格 UI 与全界面 PS5 导航**：覆盖主菜单、开屏选语、赛前选车、4 个设置分页与全部下拉菜单、局域网大厅、暂停与结算全部 11 套界面；单人暂停真正冻结物理时间轴（`Time.timeScale = 0`）；支持 PS5 / 键盘全动作自定义改键（键盘默认全空）。
- **官方赛场原声 + 44.1 kHz 机器音效**：内置官方 FTC 赛场原声（3-2-1 语音倒计时、TeleOp 三声电铃、30 秒 Endgame 长汽笛与 0:00 终场蜂鸣器），叠加 23 组程序合成机器与 56 颗球碰撞音效，支持主音量调节。

---

## 默认 PS5 DualSense 键位（分车型 1:1 对齐实车程序）

默认 PS5 键位按车型独立存储，分别 1:1 对齐 **VESPA Gen-1**（`VespaGoBildaTeleOp.java`）与 **VESPA Gen-2「TORNADO」**（`VespaIIMatchTeleOp.java` V3.00）实车比赛程序；所有功能键与键盘键位均可在游戏内 **设置 → 按键设置** 中按车型自由修改（键盘默认全空）：

| 功能 | **VESPA Gen-1** | **VESPA Gen-2「TORNADO」** | **Ri3D** | 说明 |
| :--- | :---: | :---: | :---: | :--- |
| 麦轮全向平移 | 左摇杆 | 左摇杆 | 左摇杆 | 默认无头模式（Field-Centric） |
| 车身原地旋转 | 右摇杆 (X) | 右摇杆 (X) | 右摇杆 (X) | — |
| 吸球滚轮 Intake | **`L2`** | **`L2`** | **`L2`** | 满 4 颗传感器确认锁定后自动停转防超持 |
| 供球并发射 Pollen | **`R2`** | **`R2`** | **`R2`** | Gen-1 前 60° 死区禁射；Gen-2 含 `0.15 s` Block/PTO 开门延时 |
| 反转吐球 Outtake | **`L1`** | **`L1`**（发射中不打断） | **`L1`** | Gen-1/Ri3D 最高优先级；Gen-2 对齐 `L1 && !R2` |
| 花铲下放 / 收起 | **`十字键 ↓ / ↑`** | **`十字键 ↓ / ↑`** | **`十字键 ↓ / ↑`** | 铲出 4 座 Flower 内堆叠的 Pollen |
| 自动朝向 Auto-Face | 未绑定 | **`□` (Square)** | 未绑定 | 按住自动将车头或车尾（取近端）对齐左摇杆移动方向 |
| 恢复默认零点 + 自瞄 | **`L3`**（`L3+R3` 防误触） | **`R1`**（松 `R2` 且静止防误触） | **`L3`** | 1:1 对齐实车 Pinpoint 定位重置键位 |
| 飞轮转速 `-50 / +50 RPM` | **`十字键 ← / →`** | 未绑定（V3.00 自动查表） | **`十字键 ← / →`** | Gen-2 比赛版按距离自动算转速与挡板角（可手动重绑微调） |
| 开关自动瞄准 | **`×` (Cross)** | 未绑定（V3.00 全程常开） | 未绑定（固定前射） | — |
| 切换无头 / 有头 | **`Create`** | 未绑定（V3.00 无头常开） | **`Create`** | Field-Centric ↔ Robot-Centric |
| 慢速微调 Slow Mode | 未绑定（可选自绑） | 未绑定（可选自绑） | 未绑定（可选自绑） | 实车程序无慢速键，需要可在按键设置自行绑定 |
| 暂停菜单 / UI | **`Options`** | **`Options`** | **`Options`** | 仅在菜单界面启用手柄导航（`×` 确认、`○` 返回、`L1/R1` 切页） |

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
│   ├── Meshes/                # 程序化 32 孔 Pollen/Nectar、五边形 GoalRib、齐平背板与红/蓝 19705 号牌网格
│   ├── Models/                # Team 19705 三款实车模型 (VESPA_19705.glb / VESPA2_TORNADO.glb / VESPA_RI3D.glb)
│   ├── Physics/               # 零摩擦麦轮底盘、聚碳酸酯围栏、Pollen/Nectar 物理材质
│   ├── Prefabs/               # 三款可运行参赛车预制体 (Gen-1 / Gen-2 TORNADO / Ri3D)
│   ├── Scenes/
│   │   └── BioBuzzArena.unity # 主赛场场景
│   ├── Scripts/
│   │   ├── Audio/             # 44.1 kHz 程序化音效与声道池管理 (BioBuzzAudioManager)
│   │   ├── Editor/            # 网格与贴图生成工具 (BioBuzzMeshFactory / TextureFactory)
│   │   ├── Field/             # Hive 物理翻转、赛场重置、多机位相机 Rig
│   │   ├── Game/              # 赛程计分、双向 G407 判罚、多分辨率、键位存储与 6 国语言词典 (BioBuzzLocalization)
│   │   ├── Network/           # 50 Hz 局域网 2v2 UDP 差量主从同步与房间发现引擎 (BioBuzzLanManager)
│   │   └── Robot/             # 麦轮底盘 (含 Auto-Face)、滚轮吸球、四连杆花铲、V3.00 自瞄炮台与远程输入抽象
│   └── UI/                    # Team 19705 红黑 MoSim 风格 UI Toolkit 界面、全手柄控制器与中/韩动态字体
├── docs/
│   ├── images/                # README 实机预览截图
│   ├── ROBOT_SUBMISSION_GUIDE.md     # 参赛车型收录指南（中文）
│   └── ROBOT_SUBMISSION_GUIDE_EN.md  # Robot Submission Guide (English)
├── README_EN.md               # 英文版项目说明
├── CHANGELOG.md               # 中文版本更新日志 (v0.1 ~ v1.1.1)
├── CHANGELOG_EN.md            # 英文版本更新日志 (v0.1 ~ v1.1.1)
└── LICENSE                    # CC BY-NC-SA 4.0 非商业开放源码协议
```

---

## 致谢与声明

- **作者**：**LGXXXXXX**（FTC **Team 19705 WXYZ** 队长）
- **AI 协作开发**：**Gemini 4 Neon**
- **机器人模型与控制参考**：**Team 19705 WXYZ**（*VESPA Gen-1*、*VESPA Gen-2 TORNADO* 与 *Ri3D* 机械结构与实车程序参考）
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
