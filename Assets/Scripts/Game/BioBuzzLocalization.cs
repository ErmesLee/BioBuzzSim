using System;
using System.Collections.Generic;
using UnityEngine;

namespace BioBuzzSim.Game
{
    /// <summary>
    /// Zero-dependency 6-language runtime localization table for BioBuzzSim.
    /// Supports Simplified Chinese, English, Traditional Chinese, Spanish, Japanese, and Korean,
    /// with first-launch OS language auto-detection, PlayerPrefs persistence, and live UI hot-swap.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class BioBuzzLocalization
    {
        public enum Language
        {
            ZhCN = 0,
            En = 1,
            ZhTW = 2,
            Es = 3,
            Ja = 4,
            Ko = 5
        }

        public const int LanguageCount = 6;
        private const string PrefKeyLanguage = "BioBuzz_Language_v1";
        private const string PrefKeyLanguageConfirmed = "BioBuzz_LanguageConfirmed_v1";

        private static bool initialized;
        private static Language currentLanguage = Language.ZhCN;

        public static event Action<Language> OnLanguageChanged;

        public static bool HasConfirmedLanguage => PlayerPrefs.GetInt(PrefKeyLanguageConfirmed, 0) == 1;

        public static Language CurrentLanguage
        {
            get
            {
                EnsureInitialized();
                return currentLanguage;
            }
        }

        public static void EnsureInitialized()
        {
            if (initialized) return;
            initialized = true;

            if (PlayerPrefs.HasKey(PrefKeyLanguage))
            {
                int saved = PlayerPrefs.GetInt(PrefKeyLanguage, (int)Language.ZhCN);
                if (saved >= 0 && saved < LanguageCount)
                {
                    currentLanguage = (Language)saved;
                    return;
                }
            }

            currentLanguage = DetectSystemLanguage();
        }

        public static Language DetectSystemLanguage()
        {
            switch (Application.systemLanguage)
            {
                case SystemLanguage.ChineseSimplified:
                case SystemLanguage.Chinese:
                    return Language.ZhCN;
                case SystemLanguage.ChineseTraditional:
                    return Language.ZhTW;
                case SystemLanguage.Spanish:
                    return Language.Es;
                case SystemLanguage.Japanese:
                    return Language.Ja;
                case SystemLanguage.Korean:
                    return Language.Ko;
                default:
                    return Language.En;
            }
        }

        public static void SetLanguage(Language lang, bool save = true)
        {
            EnsureInitialized();
            bool changed = currentLanguage != lang;
            currentLanguage = lang;
            if (save)
            {
                PlayerPrefs.SetInt(PrefKeyLanguage, (int)lang);
                PlayerPrefs.SetInt(PrefKeyLanguageConfirmed, 1);
                PlayerPrefs.Save();
            }
            if (changed) OnLanguageChanged?.Invoke(lang);
        }

        public static void ConfirmLanguage(Language lang)
        {
            EnsureInitialized();
            bool changed = currentLanguage != lang;
            currentLanguage = lang;
            PlayerPrefs.SetInt(PrefKeyLanguage, (int)lang);
            PlayerPrefs.SetInt(PrefKeyLanguageConfirmed, 1);
            PlayerPrefs.Save();
            if (changed) OnLanguageChanged?.Invoke(lang);
        }

        public static void CycleLanguage(int delta = 1)
        {
            EnsureInitialized();
            int next = ((int)currentLanguage + delta % LanguageCount + LanguageCount) % LanguageCount;
            SetLanguage((Language)next);
        }

        public static string GetLanguageNativeName(Language lang)
        {
            switch (lang)
            {
                case Language.ZhCN: return "简体中文";
                case Language.En: return "English";
                case Language.ZhTW: return "繁體中文";
                case Language.Es: return "Español";
                case Language.Ja: return "日本語";
                case Language.Ko: return "한국어";
                default: return "English";
            }
        }

        public static string CurrentLanguageNativeName => GetLanguageNativeName(CurrentLanguage);

        public static string T(string key)
        {
            EnsureInitialized();
            if (string.IsNullOrEmpty(key)) return string.Empty;
            if (Table.TryGetValue(key, out string[] row))
            {
                int idx = (int)currentLanguage;
                if (idx >= 0 && idx < row.Length && !string.IsNullOrEmpty(row[idx]))
                    return row[idx];
                if (row.Length > 1 && !string.IsNullOrEmpty(row[1])) return row[1];
                if (row.Length > 0 && !string.IsNullOrEmpty(row[0])) return row[0];
            }
            return key;
        }

        public static string F(string key, params object[] args)
        {
            string fmt = T(key);
            if (args == null || args.Length == 0) return fmt;
            try
            {
                return string.Format(fmt, args);
            }
            catch (FormatException)
            {
                return fmt;
            }
        }

        public struct ChangelogEntryData
        {
            public string Version;
            public string BadgeKey;
            public bool IsLatest;
            public string DateAuthor;
            public string[] BulletKeys;
        }

        public static readonly ChangelogEntryData[] ChangelogEntries =
        {
            new ChangelogEntryData
            {
                Version = "v1.2.2",
                BadgeKey = "cl_badge_latest",
                IsLatest = true,
                DateAuthor = "2026-12-30 · LGXXXXXX",
                BulletKeys = new[] { "cl_v122_1", "cl_v122_2" }
            },
            new ChangelogEntryData
            {
                Version = "v1.2.1",
                BadgeKey = "cl_badge_hist",
                IsLatest = false,
                DateAuthor = "2026-12-30 · LGXXXXXX",
                BulletKeys = new[] { "cl_v121_1", "cl_v121_2" }
            },
            new ChangelogEntryData
            {
                Version = "v1.2",
                BadgeKey = "cl_badge_hist",
                IsLatest = false,
                DateAuthor = "2026-12-29 · LGXXXXXX",
                BulletKeys = new[] { "cl_v12_1", "cl_v12_2", "cl_v12_3" }
            },
            new ChangelogEntryData
            {
                Version = "v1.1.1",
                BadgeKey = "cl_badge_hist",
                IsLatest = false,
                DateAuthor = "2026-12-26 · LGXXXXXX",
                BulletKeys = new[] { "cl_v111_1", "cl_v111_2" }
            },
            new ChangelogEntryData
            {
                Version = "v1.1",
                BadgeKey = "cl_badge_hist",
                IsLatest = false,
                DateAuthor = "2026-12-26 · LGXXXXXX",
                BulletKeys = new[] { "cl_v11_1", "cl_v11_2", "cl_v11_3", "cl_v11_4" }
            },
            new ChangelogEntryData
            {
                Version = "v1.0",
                BadgeKey = "cl_badge_hist",
                IsLatest = false,
                DateAuthor = "2026-12-25 · LGXXXXXX",
                BulletKeys = new[] { "cl_v10_1", "cl_v10_2", "cl_v10_3" }
            },
            new ChangelogEntryData
            {
                Version = "v0.3.3 Beta",
                BadgeKey = "cl_badge_hist",
                IsLatest = false,
                DateAuthor = "2026-12-24 · LGXXXXXX",
                BulletKeys = new[] { "cl_v033_1", "cl_v033_2", "cl_v033_3" }
            },
            new ChangelogEntryData
            {
                Version = "v0.3.2 Beta",
                BadgeKey = "cl_badge_hist",
                IsLatest = false,
                DateAuthor = "2026-12-24 · LGXXXXXX",
                BulletKeys = new[] { "cl_v032_1", "cl_v032_2", "cl_v032_3" }
            },
            new ChangelogEntryData
            {
                Version = "v0.3.1 Beta",
                BadgeKey = "cl_badge_hist",
                IsLatest = false,
                DateAuthor = "2026-12-24 · LGXXXXXX",
                BulletKeys = new[] { "cl_v031_1", "cl_v031_2", "cl_v031_3" }
            },
            new ChangelogEntryData
            {
                Version = "v0.3 Beta",
                BadgeKey = "cl_badge_hist",
                IsLatest = false,
                DateAuthor = "2026-12-24 · LGXXXXXX",
                BulletKeys = new[] { "cl_v03_1", "cl_v03_2", "cl_v03_3" }
            },
            new ChangelogEntryData
            {
                Version = "v0.2.2 Beta",
                BadgeKey = "cl_badge_hist",
                IsLatest = false,
                DateAuthor = "2026-12-24 · LGXXXXXX",
                BulletKeys = new[] { "cl_v022_1", "cl_v022_2", "cl_v022_3", "cl_v022_4" }
            },
            new ChangelogEntryData
            {
                Version = "v0.2.1 Beta",
                BadgeKey = "cl_badge_hist",
                IsLatest = false,
                DateAuthor = "2026-12-23 · LGXXXXXX",
                BulletKeys = new[] { "cl_v021_1", "cl_v021_2", "cl_v021_3", "cl_v021_4" }
            },
            new ChangelogEntryData
            {
                Version = "v0.2 Beta",
                BadgeKey = "cl_badge_hist",
                IsLatest = false,
                DateAuthor = "2026-12-23 · LGXXXXXX",
                BulletKeys = new[] { "cl_v02_1", "cl_v02_2", "cl_v02_3", "cl_v02_4", "cl_v02_5" }
            },
            new ChangelogEntryData
            {
                Version = "v0.1 Beta",
                BadgeKey = "cl_badge_first",
                IsLatest = false,
                DateAuthor = "2026-12-22 · LGXXXXXX",
                BulletKeys = new[] { "cl_v01_1", "cl_v01_2", "cl_v01_3" }
            }
        };

        // Order per entry: [0]=ZhCN, [1]=En, [2]=ZhTW, [3]=Es, [4]=Ja, [5]=Ko
        private static readonly Dictionary<string, string[]> Table = new Dictionary<string, string[]>
        {
            // ===== COMMON / NAV =====
            ["back"] = new[] { "返回", "Back", "返回", "Volver", "戻る", "뒤로" },
            ["reset_defaults"] = new[] { "恢复默认", "Reset Defaults", "恢復預設", "Restablecer", "初期値に戻す", "기본값 복원" },
            ["unset"] = new[] { "未设置", "Unbound", "未設定", "Sin asignar", "未設定", "미설정" },
            ["lang_pill"] = new[] { "语言 · 简体中文", "LANG · English", "語言 · 繁體中文", "IDIOMA · Español", "言語 · 日本語", "언어 · 한국어" },
            ["lang_tooltip"] = new[] { "切换界面语言 (6 种语言)", "Switch Language (6 Languages)", "切換介面語言 (6 種語言)", "Cambiar idioma (6 idiomas)", "言語を切替 (6言語)", "언어 변경 (6개 언어)" },

            // ===== MAIN MENU =====
            ["tooltip_scores"] = new[] { "历史成绩", "Scores", "歷史成績", "Puntuaciones", "スコア履歴", "기록" },
            ["tooltip_settings"] = new[] { "键位与设置", "Settings", "鍵位與設定", "Ajustes", "設定", "설정" },
            ["gp_connected"] = new[] { "手柄已连接 ({0})", "Gamepad Connected ({0})", "手把已連線 ({0})", "Mando conectado ({0})", "コントローラー接続 ({0})", "게임패드 연결됨 ({0})" },
            ["gp_ready"] = new[] { "PS5 / 键盘模式", "PS5 / Keyboard Ready", "PS5 / 鍵盤模式", "PS5 / Teclado listo", "PS5 / キーボード待機", "PS5 / 키보드 대기" },
            ["menu_play"] = new[] { "开始游戏", "Play", "開始遊戲", "Jugar", "プレイ", "플레이" },
            ["menu_scores"] = new[] { "历史成绩", "Scores", "歷史成績", "Puntuaciones", "スコア履歴", "기록" },
            ["menu_settings"] = new[] { "键位设置", "Settings", "鍵位設定", "Ajustes", "設定", "설정" },
            ["menu_credits"] = new[] { "关于作者", "Credits", "關於作者", "Créditos", "クレジット", "제작진" },
            ["menu_quit"] = new[] { "退出模拟", "Quit", "退出模擬", "Salir", "終了", "종료" },
            ["menu_play_header"] = new[] { "选择模式", "Select Mode", "選擇模式", "Seleccionar modo", "モード選択", "모드 선택" },
            ["menu_free_practice"] = new[] { "自由练习", "Free Practice", "自由練習", "Práctica libre", "フリー練習", "자유 연습" },
            ["menu_timed_challenge"] = new[] { "计时挑战  2:00 TeleOp", "Timed Challenge  2:00 TeleOp", "計時挑戰  2:00 TeleOp", "Desafío 2:00 TeleOp", "2:00 タイムアタック", "2:00 타임 챌린지" },
            ["menu_lan_pk"] = new[] { "局域网联机  1v1~2v2", "LAN Multiplayer  1v1–2v2", "區網連線  1v1~2v2", "Multijugador LAN  1v1–2v2", "LAN対戦  1v1〜2v2", "LAN 대전  1v1~2v2" },
            ["menu_auto_planner"] = new[] { "自动阶段规划  PedroPathing", "Autonomous Planner  PedroPathing", "自動階段規劃  PedroPathing", "Planificador Auto  PedroPathing", "自動フェーズ設計  PedroPathing", "자율 주행 설계  PedroPathing" },
            ["menu_nav_hint"] = new[] { "左摇杆 / 方向键 移动  ·  × 确认  ·  ○ 返回", "Left Stick / Arrows Move  ·  × Confirm  ·  ○ Back", "左搖桿 / 方向鍵 移動  ·  × 確認  ·  ○ 返回", "Stick izq. / Flechas Mover  ·  × Aceptar  ·  ○ Volver", "左スティック / 矢印 移動  ·  × 決定  ·  ○ 戻る", "왼쪽 스틱 / 방향키 이동  ·  × 확인  ·  ○ 뒤로" },

            // ===== MATCH SETUP =====
            ["tips_title"] = new[] { "操作要点", "Quick Tips", "操作要點", "Consejos rápidos", "操作ガイド", "조작 팁" },
            ["tips_subtitle"] = new[] { "PS5 即插即用 · 键盘可自定义", "PS5 Plug & Play · Custom Keyboard", "PS5 隨插即用 · 鍵盤可自訂", "PS5 Plug & Play · Teclado editable", "PS5 プラグ&プレイ · キー設定可", "PS5 플러그앤플레이 · 키보드 설정" },
            ["tip1_key"] = new[] { "PS5  L2", "PS5  L2", "PS5  L2", "PS5  L2", "PS5  L2", "PS5  L2" },
            ["tip1_head"] = new[] { "滚轮物理吸球", "Contact Intake", "滾輪物理吸球", "Recolección física", "ローラー物理吸込", "롤러 물리 인테이크" },
            ["tip1_body"] = new[] { "接触 Pollen 卷入弹仓（满 4 颗双传感器自动停转防超持、松 L2 低速反转退卡球，超载触发 G407）；Nectar 自动从上部排出", "Rollers pull Pollen on contact (dual sensors stop at 4; release L2 to eject jammed 5th; >4 triggers G407). Nectar auto-ejects overhead.", "接觸 Pollen 捲入彈倉（滿 4 顆雙感測器自動停轉防超持、放開 L2 低速反轉退卡球，超載觸發 G407）；Nectar 自動從上部排出", "Los rodillos recogen Pollen al contacto (se detienen a 4; soltar L2 expulsa la 5.ª; >4 activa G407). Nectar sale por el canal superior.", "Pollenを接触吸込（4個満倉で自動停止・L2離すと詰まり球排出、超過でG407）。Nectarは上部チャネルから自動排出。", "접촉 시 Pollen 흡입 (4개 만재 시 자동 정지, L2 해제 시 걸린 공 배출, 초과 시 G407). Nectar는 상단 채널로 자동 배출." },
            ["tip1_body_gen2"] = new[] { "窄球路高速滚轮卷入 Pollen（满 4 颗自动停转防超持）；无法吸大球 Nectar，碰触大球会卡死在进料口，按 L1 反转吐出即可脱困！", "Narrow high-speed path pulls Pollen cleanly (auto-stops at 4); CANNOT intake 91 mm Nectar — Nectar jams at the front roller until cleared with L1 Outtake!", "窄球路高速滾輪捲入 Pollen（滿 4 顆自動停轉防超持）；無法吸大球 Nectar，碰觸大球會卡死在進料口，按 L1 反轉吐出即可脫困！", "Canal estrecho para Pollen (para en 4); NO puede tragar Nectar de 91 mm — se atasca en la entrada hasta expulsarlo con L1.", "狭幅高速パスでPollenを吸込（4個自動停止）。大球Nectarは入口に詰まり吸込不可、L1逆転で排出してください！", "좁은 경로로 Pollen 고속 흡입(4개 자동 정지). 대형 Nectar는 입구에 끼어 흡입 불가 — L1 역회전으로 배출하세요!" },
            ["tip1_body_ri3d"] = new[] { "3D 打印模具浇筑 38A 硅胶宽幅滚轮 + 74mm 木板球路卷入 Pollen（满 4 颗停转）；大球 Nectar 会卡在进料口，按 L1 反转吐出", "Custom-cast 38A silicone wide rollers + 74mm wood path pull Pollen fast (auto-stops at 4); 91mm Nectar jams at intake — press L1 to clear!", "3D 列印模具澆鑄 38A 矽膠寬幅滾輪 + 74mm 木板球路捲入 Pollen（滿 4 顆停轉）；大球 Nectar 會卡在進料口，按 L1 反轉吐出", "Rodillos de silicona 38A moldeados + canal de madera de 74 mm para Pollen; Nectar de 91 mm se atasca en la entrada (L1 para expulsar).", "自作38Aシリコン広幅ローラー＋74mm木板パスでPollen高速吸込。Nectarは入口で詰まるためL1逆転で排出！", "직접 주조한 38A 실리콘 광폭 롤러 + 74mm 목재 경로로 Pollen 흡입. Nectar는 입구에 끼어 L1 역회전 필요!" },
            ["tip2_key"] = new[] { "PS5  R2", "PS5  R2", "PS5  R2", "PS5  R2", "PS5  R2", "PS5  R2" },
            ["tip2_head"] = new[] { "固定 73° 挡板 · 300° 炮台", "Fixed 73° Hood · 300° Turret", "固定 73° 擋板 · 300° 砲台", "Capó fijo 73° · Torreta 300°", "固定73°フード・300°タレット", "고정 73° 후드 · 300° 터릿" },
            ["tip2_body"] = new[] { "自瞄仅控制左右偏航（车头 ±30° 共 60° 死区禁射），固定 4200 RPM（十字键 ←/→ ±50 调速）；移动发射叠加底盘惯性", "Auto-aim tracks Yaw only (front ±30° 60° dead zone blocks fire); fixed 73° hood @ 4200 RPM (D-Pad ←/→ ±50). Moving shots inherit robot velocity.", "自瞄僅控制左右偏航（車頭 ±30° 共 60° 死區禁射），固定 4200 RPM（十字鍵 ←/→ ±50 調速）；移動發射疊加底盤慣性", "Auto-apuntado solo en guiñada (zona muerta frontal de 60°); 4200 RPM fijos (Cruceta ←/→ ±50) e inercia real al moverse.", "自動照準は左右旋回のみ（前方60°死角は発射不可）。固定4200 RPM（十字キー←/→ ±50）で移動慣性も反映。", "자동 조준은 좌우 회전만 제어(전방 60° 사각 발사 불가). 고정 4200 RPM(십자키 ←/→ ±50) 및 이동 관성 반영." },
            ["tip2_head_gen2"] = new[] { "可变角度挡板 · 360° 龙卷风", "Adjustable Hood · 360° Tornado", "可變角度擋板 · 360° 龍捲風", "Capó ajustable · Tornado 360°", "可変フード・360°トルネード", "가변 각도 후드 · 360° 토네이도" },
            ["tip2_body_gen2"] = new[] { "±260° 连续炮台 + 三飞轮龙卷风！按实车 V3.00 曲线自动联动 RPM 与 48°–78° 可调挡板（0.15s Block/PTO 延时，按住 □ 自动对准行进方向）", "±260° turret + triple-flywheel Tornado! Real V3.00 distance-LUT RPM + 48°–78° Axon hood (0.15s Block/PTO gate delay; hold □ for Auto-Face drive).", "±260° 連續砲台 + 三飛輪龍捲風！按實車 V3.00 曲線自動聯動 RPM 與 48°–78° 可調擋板（0.15s Block/PTO 延時，按住 □ 自動對準行進方向）", "Torreta ±260° + triple volante Tornado: curva real V3.00 de RPM + capó 48°–78° (retardo Block/PTO 0.15s; mantén □ para Auto-Face).", "±260°連続タレット＋3連トルネード！実車V3.00距離LUTでRPMと48°–78°フードを連動制御（0.15sゲート遅延・□長押しAuto-Face対応）。", "±260° 연속 터릿 + 3연속 토네이도! 실차 V3.00 거리 LUT RPM + 48°–78° 가변 후드(0.15s 게이트 지연, □ 홀드 Auto-Face 지원)." },
            ["tip2_head_ri3d"] = new[] { "扎带固定 60° 双飞轮前射", "Fixed 60° Dual-Flywheel", "束帶固定 60° 雙飛輪前射", "Doble volante fijo a 60°", "固定60° デュアルフライホイール", "고정 60° 듀얼 플라이휠" },
            ["tip2_body_ri3d"] = new[] { "还原 72 小时 Ri3D 扎带固定前射设计：无炮台旋转，直接用麦轮车头对准 Hive 发射（60° 仰角，←/→ ±50 RPM 调射程）", "Authentic 72h Ri3D zip-tied forward shooter: aim with your Mecanum chassis toward the Hive (fixed 60° launch, D-Pad ←/→ ±50 RPM for range).", "還原 72 小時 Ri3D 束帶固定前射設計：無砲台旋轉，直接用麥輪車頭對準 Hive 發射（60° 仰角，←/→ ±50 RPM 調射程）", "Auténtico Ri3D de 72 h fijado al frente: apunta girando el chasis Mecanum hacia la Hive (60° fijos, ←/→ ±50 RPM).", "72時間Ri3D実車の結束バンド固定を再現！タレット非回転、車体をHiveへ向けて60°固定発射（←/→ ±50 RPM）。", "72시간 Ri3D 실차의 고정형 슈터 재현! 메카넘 차체로 Hive를 조준해 60° 고정 발사 (←/→ ±50 RPM 조절)." },
            ["tip3_body_ri3d"] = new[] { "十字键 ↓ 放下 304mm 拉绳舵机可回收花铲斜坡贴地扫球（撞墙自动回弹保护），十字键 ↑ 绞盘拉绳收起", "D-Pad ↓ drops the 304mm servo-string retractable ramp flush to tiles (auto-retracts on walls); D-Pad ↑ reels it upright.", "十字鍵 ↓ 放下 304mm 拉繩舵機可回收花鏟斜坡貼地掃球（撞牆自動回彈保護），十字鍵 ↑ 絞盤拉繩收起", "Cruceta ↓ baja la rampa retráctil con cuerda de 304 mm (cede al chocar con muros); Cruceta ↑ la recoge con cabrestante.", "十字キー↓で304mmワイヤー式リトラクタブルランプを展開（壁接触で自動回避）、十字キー↑で巻上げ収納。", "십자키 ↓로 304mm 와이어 접이식 램프를 펼치고(벽 충돌 시 자동 회피), 십자키 ↑로 윈치를 감아 접습니다." },
            ["tip3_key"] = new[] { "PS5  十字键 ↓/↑", "PS5  D-Pad ↓/↑", "PS5  十字鍵 ↓/↑", "PS5  Cruceta ↓/↑", "PS5  十字キー ↓/↑", "PS5  십자키 ↓/↑" },
            ["tip3_head"] = new[] { "顺墙铲出花粉", "Flower Scoop", "順牆鏟出花粉", "Pala de flores", "フラワースクープ", "플라워 스쿠프" },
            ["tip3_body"] = new[] { "十字键 ↓ 放下花铲贴近 Flower 斜坡配合 L2 吸球；十字键 ↑ 收起花铲（出筒后自动收平）", "D-Pad ↓ deploys the 4-bar scoop into Flowers with L2 intake; D-Pad ↑ stows cleanly once clear of green tubes.", "十字鍵 ↓ 放下花鏟貼近 Flower 斜坡配合 L2 吸球；十字鍵 ↑ 收起花鏟（出筒後自動收平）", "Cruceta ↓ baja la pala en las Flores junto con L2; Cruceta ↑ la recoge de forma segura al salir.", "十字キー↓でスクープ展開しFlowerからL2吸込、十字キー↑で安全に収納。", "십자키 ↓로 스쿠프를 내려 Flower에서 L2 흡입, 십자키 ↑로 안전하게 접기." },
            ["tip4_key"] = new[] { "真实力臂翻转", "Newtonian Torque", "真實力臂翻轉", "Par real PhysX", "物理トルク反転", "물리 토크 플립" },
            ["tip4_head"] = new[] { "Hive 翻转 +20", "Hive Tip +20", "Hive 翻轉 +20", "Volteo Hive +20", "Hive 反転 +20", "Hive 플립 +20" },
            ["tip4_body"] = new[] { "真实物理力矩触发 Hive 翻转得 +20 分；终场结算 Cell +2 / Garden +1 / Park +5", "True gravity torque tips the Hive for +20 pts; End-of-Match awards Cell +2, Garden +1, and Loading Zone Park +5.", "真實物理力矩觸發 Hive 翻轉得 +20 分；終場結算 Cell +2 / Garden +1 / Park +5", "El par real vuelca la Hive (+20 pts); al final: Cell +2, Garden +1 y Park en Loading Zone +5.", "実物理トルクでHive反転+20点。終了時にCell +2 / Garden +1 / Park +5。", "실제 물리 토크로 Hive 플립 +20점. 종료 시 Cell +2 / Garden +1 / Park +5." },
            ["robots_title"] = new[] { "参赛机型", "Robots", "參賽機型", "Robots", "ロボット", "로봇" },
            ["setup_keybinds_btn"] = new[] { "完整键位", "Keybinds", "完整鍵位", "Controles", "キー設定", "키 설정" },
            ["robot_spec_title"] = new[] { "Team 19705 WXYZ · VESPA Gen-1（红方联盟）", "Team 19705 WXYZ · VESPA Gen-1 (Red Alliance)", "Team 19705 WXYZ · VESPA Gen-1（紅方聯盟）", "Team 19705 WXYZ · VESPA Gen-1 (Alianza Roja)", "Team 19705 WXYZ · VESPA Gen-1（レッド同盟）", "Team 19705 WXYZ · VESPA Gen-1 (레드 얼라이언스)" },
            ["robot_spec_desc"] = new[] { "实车标定麦轮 (104mm · 2.28 m/s) · 4 球防超持滚轮 · 固定 73° 挡板双飞轮 (4200 RPM, ←/→ ±50) · 300° 炮台（前 60° 死区）", "Real 104mm Mecanum (2.28 m/s) · 4-ball intake protection · Fixed 73° dual-flywheel (4200 RPM, ←/→ ±50) · 300° turret (60° nose dead zone)", "實車標定麥輪 (104mm · 2.28 m/s) · 4 球防超持滾輪 · 固定 73° 擋板雙飛輪 (4200 RPM, ←/→ ±50) · 300° 砲台（前 60° 死區）", "Mecanum 104mm (2.28 m/s) · Protección 4 bolas · Volantes fijos 73° (4200 RPM, ←/→ ±50) · Torreta 300° (zona muerta frontal 60°)", "104mmメカナム (2.28 m/s)・4球満倉保護・固定73°双フライホイール (4200 RPM, ←/→ ±50)・300°タレット（前方60°死角）", "104mm 메카넘 (2.28 m/s) · 4구 만재 보호 · 고정 73° 듀얼 플라이휠 (4200 RPM, ←/→ ±50) · 300° 터릿 (전방 60° 사각)" },
            ["robot_gen2_spec_title"] = new[] { "Team 19705 WXYZ · VESPA Gen-2「TORNADO」", "Team 19705 WXYZ · VESPA Gen-2 \"TORNADO\"", "Team 19705 WXYZ · VESPA Gen-2「TORNADO」", "Team 19705 WXYZ · VESPA Gen-2 \"TORNADO\"", "Team 19705 WXYZ · VESPA Gen-2「TORNADO」", "Team 19705 WXYZ · VESPA Gen-2 \"TORNADO\"" },
            ["robot_gen2_spec_desc"] = new[] { "实车 Pedro 标定底盘 (2.16 m/s · 按住 □ Auto-Face) · 三飞轮 V3.00 距离联动 RPM + 48°–78° 可调挡板 · ±260° 炮台 · 窄球路（大球卡口，L1 退球）", "Pedro-calibrated drive (2.16 m/s · Hold □ Auto-Face) · Triple-flywheel V3.00 distance-LUT RPM + 48°–78° hood · ±260° turret · Narrow path (Nectar jams, L1 clears)", "實車 Pedro 標定底盤 (2.16 m/s · 按住 □ Auto-Face) · 三飛輪 V3.00 距離聯動 RPM + 48°–78° 可調擋板 · ±260° 砲台 · 窄球路（大球卡口，L1 退球）", "Chasis Pedro real (2.16 m/s · □ Auto-Face) · Triple volante LUT V3.00 + capó 48°–78° · Torreta ±260° · Canal estrecho (Nectar se atasca, L1 libera)", "実車Pedro校正 (2.16 m/s・□ Auto-Face)・3連V3.00距離LUT＋可変48°–78°フード・±260°タレット・狭幅パス（大球詰まりはL1排出）", "실차 Pedro 보정 (2.16 m/s · □ Auto-Face) · 3연속 V3.00 거리 LUT + 48°–78° 후드 · ±260° 터릿 · 좁은 경로 (Nectar 끼임 시 L1 배출)" },
            ["robot_short_gen1"] = new[] { "VESPA Gen-1", "VESPA Gen-1", "VESPA Gen-1", "VESPA Gen-1", "VESPA Gen-1", "VESPA Gen-1" },
            ["robot_short_gen2"] = new[] { "VESPA 2 · TORNADO", "VESPA 2 · TORNADO", "VESPA 2 · TORNADO", "VESPA 2 · TORNADO", "VESPA 2 · TORNADO", "VESPA 2 · TORNADO" },
            ["robot_short_ri3d"] = new[] { "Ri3D", "Ri3D", "Ri3D", "Ri3D", "Ri3D", "Ri3D" },
            ["robot_ri3d_spec_title"] = new[] { "Team 19705 WXYZ · Ri3D（72h 激光木板车 · 125s 100 分）", "Team 19705 WXYZ · Ri3D (72h Plywood · 100 pts in 125s)", "Team 19705 WXYZ · Ri3D（72h 雷射木板車 · 125s 100 分）", "Team 19705 WXYZ · Ri3D (Madera 72h · 100 pts en 125s)", "Team 19705 WXYZ · Ri3D（72時間合板機・125秒100点）", "Team 19705 WXYZ · Ri3D (72시간 합판 · 125초 100점)" },
            ["robot_ri3d_spec_desc"] = new[] { "激光切割桦木板机身 · 自制浇筑 38A 硅胶宽吸球 + 拉绳可回收花铲斜坡 · 扎带固定 60° 独立双飞轮前射 · 74mm 窄通道（大球卡口，L1 吐出）", "Laser-cut birch plywood · Custom-cast 38A silicone intake + servo-string retractable ramp · Zip-tied fixed 60° dual-flywheel shooter · 74mm path (Nectar jams, L1 clears)", "雷射切割樺木板機身 · 自製澆鑄 38A 矽膠寬吸球 + 拉繩可回收花鏟斜坡 · 束帶固定 60° 獨立雙飛輪前射 · 74mm 窄通道（大球卡口，L1 吐出）", "Contrachapado láser · Rodillos de silicona 38A + rampa retráctil con cuerda · Doble volante fijo 60° · Canal 74mm (Nectar se atasca, L1 libera)", "レーザー合板フレーム・自作38Aシリコン吸込＋ワイヤー式スクープランプ・固定60°独立双フライホイール・74mm狭幅パス（大球詰まりはL1排出）", "레이저 합판 프레임 · 주조 38A 실리콘 인테이크 + 와이어 접이식 램프 · 고정 60° 듀얼 플라이휠 · 74mm 경로 (Nectar 끼임 시 L1 배출)" },
            ["match_settings_title"] = new[] { "比赛设置", "Match Settings", "比賽設定", "Ajustes de partida", "マッチ設定", "경기 설정" },
            ["mode_label"] = new[] { "游戏模式", "Game Mode", "遊戲模式", "Modo de juego", "ゲームモード", "게임 모드" },
            ["camera_label"] = new[] { "初始视角", "Camera", "初始視角", "Cámara", "初期カメラ", "초기 카메라" },
            ["drive_label"] = new[] { "操控坐标系", "Drive Mode", "操控座標系", "Conducción", "操縦モード", "주행 모드" },
            ["autoaim_label"] = new[] { "自动瞄准", "Auto-Aim", "自動瞄準", "Auto-apuntado", "自動照準", "자동 조준" },
            ["fov_label"] = new[] { "驾驶台视场角", "Driver FOV", "駕駛台視場角", "FOV conductor", "視点 FOV", "드라이버 FOV" },
            ["best_record_label"] = new[] { "2:00 计时最佳纪录", "2:00 Best Record", "2:00 計時最佳紀錄", "Mejor marca 2:00", "2:00 ベスト記録", "2:00 최고 기록" },
            ["setup_start_btn"] = new[] { "开始比赛", "Start Match", "開始比賽", "Iniciar partida", "マッチ開始", "경기 시작" },
            ["mode_timed"] = new[] { "计时挑战 2:00 TeleOp", "Timed 2:00 TeleOp", "計時挑戰 2:00 TeleOp", "Desafío 2:00 TeleOp", "2:00 タイムアタック", "2:00 타임 챌린지" },
            ["mode_free"] = new[] { "自由练习", "Free Practice", "自由練習", "Práctica libre", "フリー練習", "자유 연습" },
            ["drive_field"] = new[] { "无头场地系 (Field)", "Field-Centric", "無頭場地系 (Field)", "Centrado al campo", "フィールド基準 (無頭)", "필드 기준 (헤드리스)" },
            ["drive_robot"] = new[] { "车头朝向系 (Robot)", "Robot-Centric", "車頭朝向系 (Robot)", "Centrado al robot", "ロボット基準 (有頭)", "로봇 기준" },
            ["rule_timed_title"] = new[] { "计时挑战（BIOBUZZ 官方 2:00 手动阶段）", "Timed Challenge (Official 2:00 TeleOp)", "計時挑戰（BIOBUZZ 官方 2:00 手動階段）", "Desafío cronometrado (2:00 TeleOp oficial)", "タイムアタック（公式 2:00 TeleOp）", "타임 챌린지 (공식 2:00 TeleOp)" },
            ["rule_free_title"] = new[] { "自由练习（无限时长 · 随时复位）", "Free Practice (Unlimited · Reset Anytime)", "自由練習（無限時長 · 隨時復位）", "Práctica libre (Sin límite · Reinicio libre)", "フリー練習（時間無制限・いつでもリセット）", "자유 연습 (시간 무제한 · 언제든 초기화)" },
            ["rule_timed_desc"] = new[] { "严格 2:00 手动计时（3 秒发车、1:00 Nectar 解锁、最后 30 秒 Endgame），实时统计 Hive 翻转 +20 分，终场自动结算 Cell / Garden / Park 并录入排行榜。", "Strict 2:00 TeleOp timer (3s countdown, 1:00 Nectar unlock, 0:30 Endgame). Tracks live Hive Tips (+20) and auto-scores Cell / Garden / Park to the local leaderboard.", "嚴格 2:00 手動計時（3 秒發車、1:00 Nectar 解鎖、最後 30 秒 Endgame），即時統計 Hive 翻轉 +20 分，終場自動結算 Cell / Garden / Park 並登錄排行榜。", "Temporizador oficial de 2:00 (cuenta de 3 s, Nectar al 1:00, Endgame a 0:30). Registra volteos Hive (+20) y suma Cell / Garden / Park al ranking.", "公式2:00タイマー（3秒カウント、1:00 Nectar解放、残り30秒Endgame）。Hive反転+20を計測し終了時にCell/Garden/Parkを自動集計。", "공식 2:00 타이머 (3초 카운트, 1:00 Nectar 해금, 0:30 엔드게임). 실시간 Hive 플립(+20)과 종료 시 Cell/Garden/Park 자동 합산." },
            ["rule_free_desc"] = new[] { "无倒计时限制，保留实时 Hive 翻转记分与弹仓状态，适合反复练习麦轮走位、顺墙花铲与自动瞄准节奏，随时可重置全场。", "No match clock. Keeps live Hive Tip scoring and hopper telemetry so you can drill mecanum driving, Flower scooping, and shooting cycles freely.", "無倒數計時限制，保留即時 Hive 翻轉記分與彈倉狀態，適合反覆練習麥輪走位、順牆花鏟與自動瞄準節奏，隨時可重置全場。", "Sin límite de tiempo. Mantiene puntuación Hive y estado del cargador para practicar conducción, pala de flores y disparo a tu ritmo.", "時間制限なし。Hive反転スコアと残弾表示を保ったまま、メカナム走法・スクープ・連射リズムを自由に反復練習可能。", "시간 제한 없음. 실시간 Hive 점수 및 탄창 상태를 유지하며 메카넘 주행, 스쿠프, 슈팅 리듬을 자유롭게 연습할 수 있습니다." },
            ["pts_fmt"] = new[] { "{0} 分", "{0} pts", "{0} 分", "{0} pts", "{0} 点", "{0}점" },

            // ===== CAMERAS =====
            ["cam_driver"] = new[] { "驾驶台视角 (Driver)", "Driver Station", "駕駛台視角 (Driver)", "Estación de piloto", "ドライバー視点", "드라이버 스테이션" },
            ["cam_broadcast"] = new[] { "转播视角 (Broadcast)", "Broadcast", "轉播視角 (Broadcast)", "Transmisión", "中継カメラ", "중계 시점" },
            ["cam_follow"] = new[] { "跟车视角 (Follow)", "Robot Follow", "跟車視角 (Follow)", "Seguimiento", "追従カメラ", "로봇 추적" },
            ["cam_topdown"] = new[] { "顶视俯瞰 (Top-Down)", "Top-Down", "頂視俯瞰 (Top-Down)", "Vista superior", "トップダウン", "탑다운 시점" },
            ["cam_free"] = new[] { "自由环绕 (Free)", "Free Orbit", "自由環繞 (Free)", "Órbita libre", "フリーカメラ", "자유 회전" },

            // ===== IN-GAME HUD & PAUSE =====
            ["countdown_sub"] = new[] { "2:00 TELEOP 准备发车", "2:00 TELEOP · GET READY", "2:00 TELEOP 準備發車", "2:00 TELEOP · PREPARADOS", "2:00 TELEOP 開始カウント", "2:00 TELEOP 경기 시작 준비" },
            ["pause_title"] = new[] { "游戏暂停", "Game Paused", "遊戲暫停", "Juego en pausa", "一時停止", "일시 정지" },
            ["pause_resume"] = new[] { "继续游戏", "Resume", "繼續遊戲", "Reanudar", "ゲームに戻る", "계속하기" },
            ["pause_restart"] = new[] { "重新开始", "Restart Match", "重新開始", "Reiniciar partida", "やり直す", "경기 재시작" },
            ["pause_restart_pk"] = new[] { "重新开赛", "Restart PK", "重新開賽", "Reiniciar PK", "対戦を再開", "PK 재시작" },
            ["pause_settings"] = new[] { "键位与设置", "Open Settings", "鍵位與設定", "Ajustes", "設定を開く", "설정 열기" },
            ["pause_scores"] = new[] { "历史成绩", "View Scores", "歷史成績", "Puntuaciones", "スコア履歴", "기록 보기" },
            ["pause_setup"] = new[] { "返回比赛设置", "Return to Setup", "返回比賽設定", "Volver a ajustes", "マッチ設定へ", "경기 설정으로" },
            ["pause_main_menu"] = new[] { "返回主菜单", "Main Menu", "返回主選單", "Menú principal", "メインメニュー", "메인 메뉴" },
            ["pause_disconnect"] = new[] { "断开并返回主菜单", "Disconnect & Leave", "斷開並返回主選單", "Desconectar y salir", "切断してメニューへ", "연결 끊고 나가기" },
            ["pause_nav_hint"] = new[] { "左摇杆 / 方向键 移动  ·  × 确认  ·  ○ 返回游戏", "Left Stick / Arrows Move  ·  × Confirm  ·  ○ Resume", "左搖桿 / 方向鍵 移動  ·  × 確認  ·  ○ 返回遊戲", "Stick / Flechas Mover  ·  × Aceptar  ·  ○ Reanudar", "左スティック / 矢印 移動  ·  × 決定  ·  ○ 再開", "스틱 / 방향키 이동  ·  × 확인  ·  ○ 게임 복귀" },
            ["corner_hint"] = new[] { "Esc 暂停 · 1-6 视角", "Esc Pause · 1-6 Cam", "Esc 暫停 · 1-6 視角", "Esc Pausa · 1-6 Cám.", "Esc ポーズ · 1-6 視点", "Esc 일시정지 · 1-6 시점" },

            ["sb_title_timed"] = new[] { "BioBuzz Simulator  ·  2:00 计时挑战", "BioBuzz Simulator  ·  2:00 Timed Challenge", "BioBuzz Simulator  ·  2:00 計時挑戰", "BioBuzz Simulator  ·  Desafío 2:00", "BioBuzz Simulator  ·  2:00 タイムアタック", "BioBuzz Simulator  ·  2:00 타임 챌린지" },
            ["sb_title_free"] = new[] { "BioBuzz Simulator  ·  自由练习", "BioBuzz Simulator  ·  Free Practice", "BioBuzz Simulator  ·  自由練習", "BioBuzz Simulator  ·  Práctica libre", "BioBuzz Simulator  ·  フリー練習", "BioBuzz Simulator  ·  자유 연습" },
            ["sb_lan_red"] = new[] { "LAN PK · 红方 (RED)  ·  {0}", "LAN PK · RED  ·  {0}", "LAN PK · 紅方 (RED)  ·  {0}", "LAN PK · ROJO  ·  {0}", "LAN PK · レッド  ·  {0}", "LAN PK · 레드  ·  {0}" },
            ["sb_lan_blue"] = new[] { "LAN PK · 蓝方 (BLUE)  ·  {0}", "LAN PK · BLUE  ·  {0}", "LAN PK · 藍方 (BLUE)  ·  {0}", "LAN PK · AZUL  ·  {0}", "LAN PK · ブルー  ·  {0}", "LAN PK · 블루  ·  {0}" },
            ["lan_mode_short_pk"] = new[] { "2:00 红蓝 PK", "2:00 PK", "2:00 紅藍 PK", "2:00 PK", "2:00 対戦", "2:00 PK" },
            ["lan_mode_short_free"] = new[] { "局域网自由联机", "LAN Free", "區網自由連線", "LAN Libre", "LAN フリー", "LAN 자유" },
            ["sb_eom_solo"] = new[] { "终盘 +{0}", "EOM +{0}", "終盤 +{0}", "FIN +{0}", "終了 +{0}", "종료 +{0}" },
            ["sb_eom_lan"] = new[] { "终盘 红+{0} 蓝+{1}", "EOM R+{0} B+{1}", "終盤 紅+{0} 藍+{1}", "FIN R+{0} A+{1}", "終了 赤+{0} 青+{1}", "종료 적+{0} 청+{1}" },
            ["ind_aim_on"] = new[] { "自瞄", "AIM", "自瞄", "AUTO", "照準", "조준" },
            ["ind_aim_off"] = new[] { "手动", "MAN", "手動", "MAN", "手動", "수동" },
            ["ind_deadzone"] = new[] { "死区", "DEAD", "死區", "ZONA", "死角", "사각" },
            ["ind_fixed_60"] = new[] { "固定60°", "FIX 60°", "固定60°", "FIJO 60°", "固定60°", "고정60°" },
            ["ind_nectar_jam"] = new[] { "卡大球", "JAM!", "卡大球", "ATASCO", "詰まり", "걸림!" },
            ["ind_scoop"] = new[] { "花铲", "SCOOP", "花鏟", "PALA", "スクープ", "스쿠프" },
            ["ind_field"] = new[] { "无头", "FIELD", "無頭", "CAMPO", "無頭", "필드" },
            ["ind_robot"] = new[] { "车头", "ROBOT", "車頭", "ROBOT", "有頭", "로봇" },
            ["badge_red_dq"] = new[] { "{0}红牌 DQ · {1}+{2}", "{0}RED DQ · {1}+{2}", "{0}紅牌 DQ · {1}+{2}", "{0}ROJA DQ · {1}+{2}", "{0}レッドDQ · {1}+{2}", "{0}레드 DQ · {1}+{2}" },
            ["badge_yellow"] = new[] { "{0}黄牌 · {1}+{2}", "{0}YELLOW · {1}+{2}", "{0}黃牌 · {1}+{2}", "{0}AMARILLA · {1}+{2}", "{0}イエロー · {1}+{2}", "{0}옐로 · {1}+{2}" },
            ["badge_foul"] = new[] { "{0}G407 {1}+{2}", "{0}G407 {1}+{2}", "{0}G407 {1}+{2}", "{0}G407 {1}+{2}", "{0}G407 {1}+{2}", "{0}G407 {1}+{2}" },
            ["side_short_red"] = new[] { "红", "R ", "紅", "R ", "赤", "적" },
            ["side_short_blue"] = new[] { "蓝", "B ", "藍", "A ", "青", "청" },
            ["opp_short_red"] = new[] { "红", "R", "紅", "R", "赤", "적" },
            ["opp_short_blue"] = new[] { "蓝", "B", "藍", "A", "青", "청" },

            // ===== SUMMARY PANEL =====
            ["sum_solo_title"] = new[] { "2:00 手动计时挑战结束", "Match Complete · 2:00 TeleOp", "2:00 手動計時挑戰結束", "Partida terminada · 2:00 TeleOp", "マッチ終了 · 2:00 TeleOp", "경기 종료 · 2:00 TeleOp" },
            ["sum_solo_caption"] = new[] { "官方最终得分", "FINAL SCORE", "官方最終得分", "PUNTUACIÓN FINAL", "最終スコア", "최종 점수" },
            ["sum_pk_caption"] = new[] { "红蓝对抗最终胜负", "LAN PK RESULT", "紅藍對抗最終勝負", "RESULTADO LAN PK", "LAN 対戦結果", "LAN PK 결과" },
            ["sum_best_fmt"] = new[] { "历史最高 BEST: {0}", "PERSONAL BEST: {0}", "歷史最高 BEST: {0}", "MEJOR MARCA: {0}", "自己ベスト: {0}", "최고 기록: {0}" },
            ["sum_new_best"] = new[] { "新纪录！NEW BEST", "NEW BEST RECORD!", "新紀錄！NEW BEST", "¡NUEVO RÉCORD!", "自己ベスト更新！", "신기록 달성!" },
            ["sum_hive_lbl"] = new[] { "Hive 翻转（+20 分/次）", "Hive Tips (+20 each)", "Hive 翻轉（+20 分/次）", "Volteos Hive (+20 c/u)", "Hive 反転 (+20/回)", "Hive 플립 (+20/회)" },
            ["sum_cell_lbl"] = new[] { "高位 Cell 存球（+2 分/颗）", "Raised Cell Balls (+2 each)", "高位 Cell 存球（+2 分/顆）", "Bolas en Cell (+2 c/u)", "高位 Cell (+2/個)", "상단 Cell (+2/개)" },
            ["sum_garden_lbl"] = new[] { "Garden 存球（+1 分/颗）", "Garden Balls (+1 each)", "Garden 存球（+1 分/顆）", "Bolas en Garden (+1 c/u)", "Garden (+1/個)", "Garden (+1/개)" },
            ["sum_park_lbl"] = new[] { "Loading Zone Park（+5 分）", "Loading Zone Park (+5)", "Loading Zone Park（+5 分）", "Estacionar Loading Zone (+5)", "Loading Zone 駐車 (+5)", "Loading Zone 주차 (+5)" },
            ["sum_penalty_lbl"] = new[] { "G407 超载判罚 / 红黄牌", "G407 Fouls & Cards", "G407 超載判罰 / 紅黃牌", "Faltas G407 y tarjetas", "G407 反則・カード", "G407 반칙 및 카드" },
            ["sum_play_again"] = new[] { "再来一局", "Play Again", "再來一局", "Jugar de nuevo", "もう一度", "다시 하기" },
            ["sum_setup"] = new[] { "比赛设置", "Setup", "比賽設定", "Ajustes", "設定へ", "경기 설정" },
            ["sum_menu"] = new[] { "主菜单", "Menu", "主選單", "Menú", "メニュー", "메뉴" },
            ["sum_lobby"] = new[] { "返回大厅", "Lobby", "返回大廳", "Sala LAN", "ロビーへ", "로비로" },
            ["sum_close_room"] = new[] { "关闭房间", "Close Room", "關閉房間", "Cerrar sala", "部屋を閉じる", "방 닫기" },
            ["sum_leave_room"] = new[] { "断开连接", "Leave", "斷開連線", "Salir", "退出", "나가기" },
            ["sum_times_fmt"] = new[] { "{0} 次 · +{1}", "{0}× · +{1}", "{0} 次 · +{1}", "{0}× · +{1}", "{0} 回 · +{1}", "{0}회 · +{1}" },
            ["sum_balls_fmt"] = new[] { "{0} 颗 · +{1}", "{0} · +{1}", "{0} 顆 · +{1}", "{0} · +{1}", "{0} 個 · +{1}", "{0}개 · +{1}" },
            ["sum_parked"] = new[] { "已停靠 · +5", "Parked · +5", "已停靠 · +5", "Estacionado · +5", "駐車完了 · +5", "주차 완료 · +5" },
            ["sum_not_parked"] = new[] { "未停靠 · +0", "Not Parked · +0", "未停靠 · +0", "Sin estacionar · +0", "未駐車 · +0", "미주차 · +0" },
            ["sum_foul_red"] = new[] { "{0} 次大犯规 (蓝盟 +{1}) · 红牌 DQ", "{0} Major Fouls (Blue +{1}) · RED DQ", "{0} 次大犯規 (藍盟 +{1}) · 紅牌 DQ", "{0} faltas graves (Azul +{1}) · ROJA DQ", "重大反則 {0}回 (青+{1}) · レッドDQ", "중반칙 {0}회 (블루 +{1}) · 레드 DQ" },
            ["sum_foul_yellow"] = new[] { "{0} 次大犯规 (蓝盟 +{1}) · 黄牌", "{0} Major Fouls (Blue +{1}) · YELLOW", "{0} 次大犯規 (藍盟 +{1}) · 黃牌", "{0} faltas graves (Azul +{1}) · AMARILLA", "重大反則 {0}回 (青+{1}) · イエロー", "중반칙 {0}회 (블루 +{1}) · 옐로카드" },
            ["sum_foul_only"] = new[] { "{0} 次大犯规 (蓝盟 +{1})", "{0} Major Fouls (Blue +{1})", "{0} 次大犯規 (藍盟 +{1})", "{0} faltas graves (Azul +{1})", "重大反則 {0}回 (青+{1})", "중반칙 {0}회 (블루 +{1})" },
            ["sum_foul_clean"] = new[] { "无犯规 · 干净完赛", "No Fouls · Clean Match", "無犯規 · 乾淨完賽", "Sin faltas · Partida limpia", "反則なし · クリーン完走", "반칙 없음 · 클린 경기" },

            // PK Summary
            ["pk_red_dq_win_title"] = new[] { "蓝方红牌判负 · 红方获胜 (DQ)!", "BLUE DQ · RED ALLIANCE WINS!", "藍方紅牌判負 · 紅方獲勝 (DQ)!", "¡AZUL DQ · GANA ALIANZA ROJA!", "青レッドDQ · レッド同盟勝利！", "블루 레드카드 DQ · 레드 승리!" },
            ["pk_red_dq_win_hero"] = new[] { "红方胜 (DQ)", "RED WINS (DQ)", "紅方勝 (DQ)", "GANA ROJO (DQ)", "赤勝利 (DQ)", "레드 승리 (DQ)" },
            ["pk_red_dq_win_sub"] = new[] { "蓝方两黄变红判负 · 终盘 红 {0} : 蓝 DQ", "Blue disqualified (2 Yellows) · Red {0} : Blue DQ", "藍方兩黃變紅判負 · 終盤 紅 {0} : 藍 DQ", "Azul descalificado (2 amarillas) · Rojo {0} : Azul DQ", "青2枚累積退場 · 赤 {0} : 青 DQ", "블루 경고 누적 실격 · 레드 {0} : 블루 DQ" },
            ["pk_blue_dq_win_title"] = new[] { "红方红牌判负 · 蓝方获胜 (DQ)!", "RED DQ · BLUE ALLIANCE WINS!", "紅方紅牌判負 · 藍方獲勝 (DQ)!", "¡ROJO DQ · GANA ALIANZA AZUL!", "赤レッドDQ · ブルー同盟勝利！", "레드 레드카드 DQ · 블루 승리!" },
            ["pk_blue_dq_win_hero"] = new[] { "蓝方胜 (DQ)", "BLUE WINS (DQ)", "藍方勝 (DQ)", "GANA AZUL (DQ)", "青勝利 (DQ)", "블루 승리 (DQ)" },
            ["pk_blue_dq_win_sub"] = new[] { "红方两黄变红判负 · 终盘 红 DQ : 蓝 {0}", "Red disqualified (2 Yellows) · Red DQ : Blue {0}", "紅方兩黃變紅判負 · 終盤 紅 DQ : 藍 {0}", "Rojo descalificado (2 amarillas) · Rojo DQ : Azul {0}", "赤2枚累積退場 · 赤 DQ : 青 {0}", "레드 경고 누적 실격 · 레드 DQ : 블루 {0}" },
            ["pk_red_win_title"] = new[] { "比赛结束 · 红方联盟获胜！", "Match Complete · RED ALLIANCE WINS!", "比賽結束 · 紅方聯盟獲勝！", "Fin · ¡GANA ALIANZA ROJA!", "試合終了 · レッド同盟の勝利！", "경기 종료 · 레드 얼라이언스 승리!" },
            ["pk_blue_win_title"] = new[] { "比赛结束 · 蓝方联盟获胜！", "Match Complete · BLUE ALLIANCE WINS!", "比賽結束 · 藍方聯盟獲勝！", "Fin · ¡GANA ALIANZA AZUL!", "試合終了 · ブルー同盟の勝利！", "경기 종료 · 블루 얼라이언스 승리!" },
            ["pk_draw_title"] = new[] { "比赛结束 · 红蓝平局！", "Match Complete · DRAW!", "比賽結束 · 紅藍平局！", "Fin · ¡EMPATE!", "試合終了 · 引き分け！", "경기 종료 · 무승부!" },
            ["pk_score_sub"] = new[] { "红方 RED  vs  蓝方 BLUE · 官方终盘总分", "RED vs BLUE · Official Final Score", "紅方 RED  vs  藍方 BLUE · 官方終盤總分", "ROJO vs AZUL · Puntuación final oficial", "レッド vs ブルー · 公式最終スコア", "레드 vs 블루 · 공식 최종 점수" },
            ["pk_draw_sub"] = new[] { "红方 RED  vs  蓝方 BLUE · 平分秋色", "RED vs BLUE · Dead Heat", "紅方 RED  vs  藍方 BLUE · 平分秋色", "ROJO vs AZUL · Empate exacto", "レッド vs ブルー · 同点", "레드 vs 블루 · 동점" },
            ["pk_row_hive"] = new[] { "红 {0}次 (+{1})  |  蓝 {2}次 (+{3})", "R {0}× (+{1})  |  B {2}× (+{3})", "紅 {0}次 (+{1})  |  藍 {2}次 (+{3})", "R {0}× (+{1})  |  A {2}× (+{3})", "赤 {0}回 (+{1})  |  青 {2}回 (+{3})", "적 {0}회 (+{1})  |  청 {2}회 (+{3})" },
            ["pk_row_ball"] = new[] { "红 {0}颗 (+{1})  |  蓝 {2}颗 (+{3})", "R {0} (+{1})  |  B {2} (+{3})", "紅 {0}顆 (+{1})  |  藍 {2}顆 (+{3})", "R {0} (+{1})  |  A {2} (+{3})", "赤 {0}個 (+{1})  |  青 {2}個 (+{3})", "적 {0}개 (+{1})  |  청 {2}개 (+{3})" },
            ["pk_row_park"] = new[] { "红 {0}  |  蓝 {1}", "R {0}  |  B {1}", "紅 {0}  |  藍 {1}", "R {0}  |  A {1}", "赤 {0}  |  青 {1}", "적 {0}  |  청 {1}" },
            ["pk_card_red"] = new[] { "红牌DQ", "RED DQ", "紅牌DQ", "ROJA DQ", "赤DQ", "레드DQ" },
            ["pk_card_yellow"] = new[] { "黄牌", "YELLOW", "黃牌", "AMARILLA", "黄", "옐로" },
            ["pk_card_clean"] = new[] { "干净", "Clean", "乾淨", "Limpio", "クリーン", "클린" },
            ["pk_row_penalty"] = new[] { "红犯规{0}({1}, 蓝+{2}) | 蓝犯规{3}({4}, 红+{5})", "R:{0} ({1}, B+{2}) | B:{3} ({4}, R+{5})", "紅犯規{0}({1}, 藍+{2}) | 藍犯規{3}({4}, 紅+{5})", "R:{0} ({1}, A+{2}) | A:{3} ({4}, R+{5})", "赤反則{0}({1}, 青+{2}) | 青反則{3}({4}, 赤+{5})", "적:{0}({1}, 청+{2}) | 청:{3}({4}, 적+{5})" },

            // ===== SETTINGS TABS & FIELDS =====
            ["tab_controls"] = new[] { "操控设置", "Controls", "操控設定", "Controles", "操縦設定", "조작 설정" },
            ["tab_keybinds"] = new[] { "按键设置", "Keybinds", "按鍵設定", "Teclas", "キー設定", "키 설정" },
            ["tab_display"] = new[] { "画面音效", "Display & Lang", "畫面音效", "Pantalla e idioma", "表示・言語", "화면 · 언어" },
            ["tab_changelog"] = new[] { "更新日志", "Changelog", "更新日誌", "Novedades", "更新履歴", "업데이트" },
            ["sec_controls"] = new[] { "操控与辅助", "Driving & Turret", "操控與輔助", "Conducción y torreta", "走行とタレット補助", "주행 및 터릿 보조" },
            ["set_slow_speed"] = new[] { "慢速模式倍率", "Slow Mode Speed", "慢速模式倍率", "Velocidad lenta", "スローモード倍率", "저속 모드 배율" },
            ["set_deadzone"] = new[] { "摇杆死区", "Stick Deadzone", "搖桿死區", "Zona muerta stick", "スティック不感帯", "스틱 데드존" },
            ["sec_keybinds"] = new[] { "按键设置（PS5 手柄与键盘均可点击自定义）", "Keybinds (Click PS5 or Keyboard Slot to Rebind)", "按鍵設定（PS5 手把與鍵盤均可點擊自訂）", "Controles (Pulsa ranura PS5 o teclado para editar)", "キー設定（PS5・キーボードともに変更可能）", "키 설정 (PS5 및 키보드 모두 변경 가능)" },
            ["kb_hint_idle"] = new[] { "左列=PS5 手柄 · 右列=键盘（默认空）· Backspace / □ 清空 · 恢复默认重置", "Left=PS5 · Right=Keyboard (Empty by default) · Backspace / □ Clear · Reset restores defaults", "左欄=PS5 手把 · 右欄=鍵盤（預設空）· Backspace / □ 清空 · 恢復預設重置", "Izq.=PS5 · Der.=Teclado (vacío) · Retroceso / □ Borrar · Restablecer", "左=PS5 · 右=キーボード(初期空) · Backspace / □ クリア · 初期値リセット", "좌=PS5 · 우=키보드(기본 비움) · Backspace / □ 지우기 · 기본값 복원" },
            ["kb_hint_gp"] = new[] { "正在监听 PS5 手柄：请按任意手柄按键绑定 · Options / Esc 取消 · Backspace 清空", "Listening for PS5 input... Press any button · Options / Esc Cancel · Backspace Clear", "正在監聽 PS5 手把：請按任意手把按鍵綁定 · Options / Esc 取消 · Backspace 清空", "Esperando botón PS5... Pulsa un botón · Options / Esc Cancelar · Retroceso Borrar", "PS5ボタン入力待ち… 任意のボタンを押す · Options / Esc キャンセル · Backspace クリア", "PS5 입력 대기 중... 원하는 버튼 입력 · Options / Esc 취소 · Backspace 지우기" },
            ["kb_hint_kb"] = new[] { "正在监听键盘：请按任意键盘按键绑定 · Backspace / □ 清空 · Esc / ○ 取消", "Listening for Keyboard... Press any key · Backspace / □ Clear · Esc / ○ Cancel", "正在監聽鍵盤：請按任意鍵盤按鍵綁定 · Backspace / □ 清空 · Esc / ○ 取消", "Esperando tecla... Pulsa una tecla · Retroceso / □ Borrar · Esc / ○ Cancelar", "キー入力待ち… 任意のキーを押す · Backspace / □ クリア · Esc / ○ キャンセル", "키보드 입력 대기 중... 원하는 키 입력 · Backspace / □ 지우기 · Esc / ○ 취소" },
            ["kb_press_key"] = new[] { "按键盘键...", "Press key...", "按鍵盤鍵...", "Pulsa tecla...", "キー入力...", "키 입력..." },
            ["kb_press_gp"] = new[] { "按手柄键...", "Press btn...", "按手把鍵...", "Pulsa botón...", "ボタン入力...", "버튼 입력..." },

            ["ps5_ls_up"] = new[] { "PS5 左摇杆↑", "PS5 L-Stick ↑", "PS5 左搖桿↑", "PS5 Stick Izq.↑", "PS5 左スティック↑", "PS5 좌스틱 ↑" },
            ["ps5_ls_down"] = new[] { "PS5 左摇杆↓", "PS5 L-Stick ↓", "PS5 左搖桿↓", "PS5 Stick Izq.↓", "PS5 左スティック↓", "PS5 좌스틱 ↓" },
            ["ps5_ls_left"] = new[] { "PS5 左摇杆←", "PS5 L-Stick ←", "PS5 左搖桿←", "PS5 Stick Izq.←", "PS5 左スティック←", "PS5 좌스틱 ←" },
            ["ps5_ls_right"] = new[] { "PS5 左摇杆→", "PS5 L-Stick →", "PS5 左搖桿→", "PS5 Stick Izq.→", "PS5 左スティック→", "PS5 좌스틱 →" },
            ["ps5_rs_left"] = new[] { "PS5 右摇杆←", "PS5 R-Stick ←", "PS5 右搖桿←", "PS5 Stick Der.←", "PS5 右スティック←", "PS5 우스틱 ←" },
            ["ps5_rs_right"] = new[] { "PS5 右摇杆→", "PS5 R-Stick →", "PS5 右搖桿→", "PS5 Stick Der.→", "PS5 右スティック→", "PS5 우스틱 →" },
            ["ps5_dpad_up"] = new[] { "PS5 十字键↑", "PS5 D-Pad ↑", "PS5 十字鍵↑", "PS5 Cruceta ↑", "PS5 十字キー↑", "PS5 십자키 ↑" },
            ["ps5_dpad_down"] = new[] { "PS5 十字键↓", "PS5 D-Pad ↓", "PS5 十字鍵↓", "PS5 Cruceta ↓", "PS5 十字キー↓", "PS5 십자키 ↓" },
            ["ps5_dpad_left"] = new[] { "PS5 十字键←", "PS5 D-Pad ←", "PS5 十字鍵←", "PS5 Cruceta ←", "PS5 十字キー←", "PS5 십자키 ←" },
            ["ps5_dpad_right"] = new[] { "PS5 十字键→", "PS5 D-Pad →", "PS5 十字鍵→", "PS5 Cruceta →", "PS5 十字キー→", "PS5 십자키 →" },

            ["act_fwd"] = new[] { "麦轮向前", "Drive Forward", "麥輪向前", "Avanzar", "前進", "전진" },
            ["act_bwd"] = new[] { "麦轮向后", "Drive Backward", "麥輪向後", "Retroceder", "後退", "후진" },
            ["act_left"] = new[] { "麦轮向左", "Strafe Left", "麥輪向左", "Desplazar izq.", "左移動", "좌측 이동" },
            ["act_right"] = new[] { "麦轮向右", "Strafe Right", "麥輪向右", "Desplazar der.", "右移動", "우측 이동" },
            ["act_turnl"] = new[] { "车身左转", "Turn Left", "車身左轉", "Girar izq.", "左旋回", "좌회전" },
            ["act_turnr"] = new[] { "车身右转", "Turn Right", "車身右轉", "Girar der.", "右旋回", "우회전" },
            ["act_autofacing"] = new[] { "自动朝向 Auto-Face", "Auto-Face Drive", "自動朝向 Auto-Face", "Auto-Face dirección", "Auto-Face 自動整列", "Auto-Face 자동 정렬" },
            ["act_reset_def"] = new[] { "恢复默认零点+自瞄", "Reset Heading + Aim", "恢復預設零點+自瞄", "Restablecer rumbo+aim", "方位リセット+自動照準", "기본 방위+조준 복원" },
            ["act_zero_head"] = new[] { "当前车头设为零点", "Zero Current Heading", "當前車頭設為零點", "Fijar rumbo actual", "現在向きを0点に", "현재 방향 영점 설정" },
            ["act_reset_field"] = new[] { "重置场地", "Reset Field", "重置場地", "Reiniciar campo", "フィールド初期化", "필드 초기화" },
            ["act_intake"] = new[] { "硅胶滚轮吸球", "Roller Intake", "矽膠滾輪吸球", "Recoger (Intake)", "ローラー吸込", "롤러 인테이크" },
            ["act_fire"] = new[] { "发射 Pollen + 推球", "Fire Pollen + Feed", "發射 Pollen + 推球", "Disparar Pollen", "Pollen発射 + 供給", "Pollen 발사 + 공급" },
            ["act_scoop_down"] = new[] { "放下花铲", "Scoop Down", "放下花鏟", "Bajar pala", "スクープ展開", "스쿠프 내리기" },
            ["act_scoop_up"] = new[] { "收起花铲", "Scoop Up", "收起花鏟", "Subir pala", "スクープ収納", "스쿠프 올리기" },
            ["act_outtake"] = new[] { "反转吐球 Outtake", "Reverse Outtake", "反轉吐球 Outtake", "Expulsar (Outtake)", "逆転排出", "역회전 배출" },
            ["act_slow"] = new[] { "精细慢速模式", "Precision Slow Mode", "精細慢速模式", "Modo lento preciso", "低速精密モード", "정밀 저속 모드" },
            ["act_toggle_drive"] = new[] { "切换无头 / 车头系", "Toggle Field / Robot", "切換無頭 / 車頭系", "Cambiar modo mando", "無頭 / 有頭 切替", "필드 / 로봇 전환" },
            ["act_toggle_aim"] = new[] { "炮台自动瞄准", "Toggle Auto-Aim", "砲台自動瞄準", "Alternar Auto-Aim", "自動照準 ON/OFF", "자동 조준 전환" },
            ["act_rpm_down"] = new[] { "飞轮降速 -50 RPM", "Flywheel -50 RPM", "飛輪降速 -50 RPM", "Volante -50 RPM", "フライホイール -50 RPM", "플라이휠 -50 RPM" },
            ["act_rpm_up"] = new[] { "飞轮增速 +50 RPM", "Flywheel +50 RPM", "飛輪增速 +50 RPM", "Volante +50 RPM", "フライホイール +50 RPM", "플라이휠 +50 RPM" },

            ["sec_display"] = new[] { "画面、音效与语言", "Display, Audio & Language", "畫面、音效與語言", "Pantalla, audio e idioma", "表示・サウンド・言語", "화면 · 사운드 · 언어" },
            ["set_default_cam"] = new[] { "默认开场视角", "Default Camera", "預設開場視角", "Cámara inicial", "初期カメラ", "기본 카메라" },
            ["set_show_fps"] = new[] { "显示右下角 FPS", "Show FPS Counter", "顯示右下角 FPS", "Mostrar FPS", "FPS 表示", "FPS 표시" },
            ["set_volume"] = new[] { "主音量", "Master Volume", "主音量", "Volumen maestro", "マスター音量", "마스터 볼륨" },
            ["set_language"] = new[] { "界面语言", "Language", "介面語言", "Idioma", "表示言語", "언어 설정" },
            ["set_display_mode"] = new[] { "显示模式", "Display Mode", "顯示模式", "Modo de pantalla", "表示モード", "화면 모드" },
            ["set_resolution"] = new[] { "屏幕分辨率", "Resolution", "螢幕解析度", "Resolución", "解像度", "해상도" },
            ["disp_exclusive"] = new[] { "全屏模式", "Fullscreen", "全螢幕模式", "Pantalla completa", "フルスクリーン", "전체 화면" },
            ["disp_borderless"] = new[] { "全屏窗口模式", "Windowed Fullscreen", "全螢幕視窗模式", "Ventana sin bordes", "ウィンドウフルスクリーン", "창 전체 화면" },
            ["disp_windowed"] = new[] { "窗口模式", "Windowed", "視窗模式", "Modo ventana", "ウィンドウ", "창 모드" },
            ["disp_exclusive_opt"] = new[] { "全屏模式（切窗隐藏）", "Fullscreen (Hides on Alt-Tab)", "全螢幕模式（切窗隱藏）", "Pantalla completa (oculta al cambiar)", "フルスクリーン（切替時最小化）", "전체 화면 (전환 시 숨김)" },
            ["disp_borderless_opt"] = new[] { "全屏窗口模式（切窗不隐藏）", "Windowed Fullscreen (Stays Visible)", "全螢幕視窗模式（切窗不隱藏）", "Ventana sin bordes (visible al cambiar)", "ウィンドウフルスクリーン（切替時も表示）", "창 전체 화면 (전환 시 유지)" },
            ["disp_windowed_opt"] = new[] { "窗口模式（自由缩放）", "Windowed (Resizable)", "視窗模式（自由縮放）", "Modo ventana (redimensionable)", "ウィンドウ（サイズ変更可）", "창 모드 (크기 조절 가능)" },
            ["sec_changelog"] = new[] { "版本更新日志", "Release Changelog", "版本更新日誌", "Registro de cambios", "リリース履歴", "버전 업데이트 기록" },

            ["set_gp_hint_kb"] = new[] { "左摇杆 / 方向键 移动  ·  × 改键（支持 PS5 与键盘）  ·  □ 清空单键  ·  ○ 返回  ·  L1 / R1 切页", "Stick / Arrows Move  ·  × Rebind (PS5 / KB)  ·  □ Clear  ·  ○ Back  ·  L1 / R1 Tabs", "左搖桿 / 方向鍵 移動  ·  × 改鍵（支援 PS5 與鍵盤）  ·  □ 清空單鍵  ·  ○ 返回  ·  L1 / R1 切頁", "Stick / Flechas Mover  ·  × Reasignar  ·  □ Borrar  ·  ○ Volver  ·  L1 / R1 Pestañas", "左スティック / 矢印 移動  ·  × 割当変更  ·  □ クリア  ·  ○ 戻る  ·  L1 / R1 タブ", "스틱 / 방향키 이동  ·  × 키 변경  ·  □ 지우기  ·  ○ 뒤로  ·  L1 / R1 탭" },
            ["set_gp_hint_cl"] = new[] { "左摇杆 / 方向键 上下滚动日志  ·  ○ 返回  ·  L1 / R1 切页", "Stick / Arrows Scroll Changelog  ·  ○ Back  ·  L1 / R1 Tabs", "左搖桿 / 方向鍵 上下捲動日誌  ·  ○ 返回  ·  L1 / R1 切頁", "Stick / Flechas Desplazar  ·  ○ Volver  ·  L1 / R1 Pestañas", "左スティック / 矢印 スクロール  ·  ○ 戻る  ·  L1 / R1 タブ", "스틱 / 방향키 스크롤  ·  ○ 뒤로  ·  L1 / R1 탭" },
            ["set_gp_hint_std"] = new[] { "左摇杆 / 方向键 移动  ·  × 确认 / 滑条左右调节  ·  ○ 返回  ·  L1 / R1 切页", "Stick / Arrows Move  ·  × Confirm / Adjust  ·  ○ Back  ·  L1 / R1 Tabs", "左搖桿 / 方向鍵 移動  ·  × 確認 / 滑條左右調節  ·  ○ 返回  ·  L1 / R1 切頁", "Stick / Flechas Mover  ·  × Aceptar / Ajustar  ·  ○ Volver  ·  L1 / R1 Pestañas", "左スティック / 矢印 移動  ·  × 決定 / 調整  ·  ○ 戻る  ·  L1 / R1 タブ", "스틱 / 방향키 이동  ·  × 확인 / 조절  ·  ○ 뒤로  ·  L1 / R1 탭" },

            // ===== SCORES OVERLAY =====
            ["scores_tab_title"] = new[] { "历史成绩 · 2:00 TeleOp", "2:00 TeleOp Scores", "歷史成績 · 2:00 TeleOp", "Puntuaciones · 2:00 TeleOp", "スコア履歴 · 2:00 TeleOp", "기록 · 2:00 TeleOp" },
            ["kpi_best"] = new[] { "2:00 计时最高分", "BEST SCORE", "2:00 計時最高分", "MEJOR PUNTUACIÓN", "ハイスコア", "최고 점수" },
            ["kpi_max_tips"] = new[] { "单局最多 Hive 翻转", "MAX HIVE TIPS", "單局最多 Hive 翻轉", "MÁX. VOLTEOS HIVE", "最多 Hive 反転", "최다 Hive 플립" },
            ["kpi_matches"] = new[] { "已完成场次", "MATCHES PLAYED", "已完成場次", "PARTIDAS JUGADAS", "完了マッチ数", "완료 경기 수" },
            ["sec_leaderboard"] = new[] { "Top 5 本地最佳记录", "Top 5 Local Leaderboard", "Top 5 本機最佳紀錄", "Top 5 clasificación local", "ローカル Top 5 ランキング", "로컬 Top 5 순위표" },
            ["scores_empty"] = new[] { "暂无 2:00 计时挑战记录。前往「开始游戏 → 计时挑战」完成一局即可自动上榜！", "No 2:00 Timed Challenge records yet. Complete a match via Play → Timed Challenge to rank!", "暫無 2:00 計時挑戰紀錄。前往「開始遊戲 → 計時挑戰」完成一局即可自動上榜！", "Aún no hay récords de 2:00. ¡Completa una partida en Jugar → Desafío 2:00!", "2:00 タイムアタックの記録はまだありません。「プレイ → タイムアタック」で挑戦しよう！", "2:00 타임 챌린지 기록이 아직 없습니다. 「플레이 → 타임 챌린지」를 완주해 기록을 세워보세요!" },
            ["scores_clear"] = new[] { "清空记录", "Clear History", "清空紀錄", "Borrar historial", "履歴クリア", "기록 초기화" },
            ["score_detail_fmt"] = new[] { "Hive 翻转 {0} 次 (+{1})  ·  终盘结算 +{2}", "Hive Tips {0}× (+{1})  ·  End-of-Match +{2}", "Hive 翻轉 {0} 次 (+{1})  ·  終盤結算 +{2}", "Volteos Hive {0}× (+{1})  ·  Final +{2}", "Hive 反転 {0}回 (+{1})  ·  終了加算 +{2}", "Hive 플립 {0}회 (+{1})  ·  종료 점수 +{2}" },

            // ===== CREDITS OVERLAY (Team 19705 WXYZ Captain!) =====
            ["credits_tab_title"] = new[] { "关于作者与致谢", "Credits & Attribution", "關於作者與致謝", "Créditos y agradecimientos", "クレジット", "제작진 및 정보" },
            ["credits_author_role"] = new[] { "AUTHOR  ·  作者  ·  FTC TEAM 19705 WXYZ 队长", "AUTHOR  ·  CAPTAIN OF FTC TEAM 19705 WXYZ", "AUTHOR  ·  作者  ·  FTC TEAM 19705 WXYZ 隊長", "AUTOR  ·  CAPITÁN DE FTC TEAM 19705 WXYZ", "作者  ·  FTC TEAM 19705 WXYZ キャプテン", "제작자  ·  FTC TEAM 19705 WXYZ 주장 (CAPTAIN)" },
            ["credits_subtitle"] = new[] { "FTC BIOBUZZ 2026–2027 赛场驾驶模拟器  ·  Team 19705 WXYZ", "FTC BIOBUZZ 2026–2027 3D Driver Simulator  ·  Team 19705 WXYZ", "FTC BIOBUZZ 2026–2027 賽場駕駛模擬器  ·  Team 19705 WXYZ", "Simulador 3D FTC BIOBUZZ 2026–2027  ·  Team 19705 WXYZ", "FTC BIOBUZZ 2026–2027 3D ドライビングシミュレーター  ·  Team 19705 WXYZ", "FTC BIOBUZZ 2026–2027 3D 드라이버 시뮬레이터  ·  Team 19705 WXYZ" },
            ["credits_ver_lbl"] = new[] { "当前版本", "Version", "當前版本", "Versión", "バージョン", "현재 버전" },
            ["credits_ver_val"] = new[] { "v1.2.2 (Windows 64-bit · 三车型 · 自动规划 · 局域网 2v2 · 6 国语言)", "v1.2.2 (Windows 64-bit · 3 Robots · Auto Planner · LAN 2v2 · 6 Languages)", "v1.2.2 (Windows 64-bit · 三車型 · 自動規劃 · 區網 2v2 · 6 國語言)", "v1.2.2 (Windows 64-bit · 3 Robots · Plan Auto · LAN 2v2 · 6 idiomas)", "v1.2.2 (Windows 64-bit · 3機体 · 自動計画 · LAN 2v2 · 6言語)", "v1.2.2 (Windows 64-bit · 3기체 · 자율 플래너 · LAN 2v2 · 6개 언어)" },
            ["credits_ai_lbl"] = new[] { "AI 协作开发", "AI Co-Development", "AI 協作開發", "Codesarrollo IA", "AI 共同開発", "AI 공동 개발" },
            ["credits_cad_lbl"] = new[] { "参赛机型模型", "Robot CAD", "參賽機型模型", "CAD del robot", "ロボット CAD", "로봇 CAD" },
            ["credits_rules_lbl"] = new[] { "赛季规则参考", "Season Rules", "賽季規則參考", "Reglas de temporada", "シーズンルール参考", "시즌 규정 참고" },
            ["credits_ui_lbl"] = new[] { "界面风格致敬", "UI Inspiration", "介面風格致敬", "Inspiración UI", "UI デザイン参考", "UI 스타일 참고" },
            ["credits_nav_hint"] = new[] { "× 确认  ·  ○ 返回主菜单", "× Confirm  ·  ○ Back to Menu", "× 確認  ·  ○ 返回主選單", "× Aceptar  ·  ○ Volver al menú", "× 決定  ·  ○ メニューへ戻る", "× 확인  ·  ○ 메인 메뉴로" },
            ["credits_close"] = new[] { "返回主菜单", "Back to Menu", "返回主選單", "Volver al menú", "メニューに戻る", "메인 메뉴로" },

            // ===== LAN LOBBY =====
            ["lan_tab_title"] = new[] { "局域网红蓝对抗 · LAN 1v1~2v2 大厅", "LAN Red vs Blue · 1v1–2v2 Lobby", "區網紅藍對抗 · LAN 1v1~2v2 大廳", "Sala LAN Rojo vs Azul (1v1–2v2)", "LAN 対戦ロビー (最大 2v2)", "LAN 레드 vs 블루 로비 (최대 2v2)" },
            ["lan_host_title"] = new[] { "创建联机房间  HOST (MAX 2v2)", "HOST ROOM (UP TO 2v2)", "建立連線房間  HOST (MAX 2v2)", "CREAR SALA (HASTA 2v2)", "部屋を作成（最大 2v2）", "방 만들기 (최대 2v2)" },
            ["lan_local_ip"] = new[] { "本机局域网 IP", "Local LAN IP", "本機區網 IP", "IP local LAN", "ローカル LAN IP", "로컬 LAN IP" },
            ["lan_mode_lbl"] = new[] { "对战模式", "Match Mode", "對戰模式", "Modo de duelo", "対戦モード", "대전 모드" },
            ["lan_robot_lbl"] = new[] { "参赛机型", "Robot", "參賽機型", "Robot", "使用機体", "로봇 선택" },
            ["lan_mode_pk"] = new[] { "2:00 红蓝对抗 (红牌判负)", "2:00 Red vs Blue PK (Red Card DQ)", "2:00 紅藍對抗 (紅牌判負)", "2:00 PK (Tarjeta Roja = DQ)", "2:00 対戦 (レッドカード即敗北)", "2:00 PK (레드카드 즉시 실격)" },
            ["lan_mode_free"] = new[] { "局域网自由联机 (无限时)", "LAN Free Practice (Unlimited)", "區網自由連線 (無限時)", "LAN Libre (Sin límite)", "LAN フリー対戦 (時間無制限)", "LAN 자유 플레이 (무제한)" },
            ["lan_host_hint"] = new[] { "最高支持 2v2 共 4 人局域网联机！进房后所有玩家均可自由点选红/蓝阵营槽位，红蓝两边均至少有 1 人即可开赛；G407 超载给对方 +20 分，两黄变红全联盟判负。", "Supports up to 2v2 (4 players)! Anyone in the room can freely pick Red or Blue slots. Match starts once both sides have >= 1 player. G407 gives opponent +20; 2 Yellows = instant DQ!", "最高支援 2v2 共 4 人區網連線！進房後可自由點選紅/藍陣營槽位，紅藍兩邊均至少有 1 人即可開賽；G407 超載給對方 +20 分，兩黃變紅全聯盟判負。", "¡Hasta 2v2 (4 jugadores)! Elige libremente ranura Roja o Azul en la sala. Se requiere al menos 1 jugador por bando para empezar.", "最大2v2（4人）対応！入室後に赤・青の空き枠を自由に選択でき、両陣営に1人以上そろうと開始できます。G407反則は相手+20点、イエロー2枚で即DQ！", "최대 2v2(4인) LAN 지원! 입장 후 레드/블루 빈 슬롯을 자유롭게 선택할 수 있으며 양 팀 모두 1명 이상일 때 시작할 수 있습니다." },
            ["lan_host_start"] = new[] { "创建联机房间", "Create LAN Room", "建立連線房間", "Crear sala LAN", "LAN ルーム作成", "LAN 방 만들기" },
            ["lan_host_stop"] = new[] { "关闭房间", "Close Room", "關閉房間", "Cerrar sala", "部屋を閉じる", "방 닫기" },
            ["lan_start_pk"] = new[] { "开始比赛", "Start Match", "開始比賽", "Iniciar partida", "マッチ開始", "경기 시작" },
            ["lan_start_need_both"] = new[] { "需红蓝双方均有玩家", "Need Players on Both Sides", "需紅藍雙方均有玩家", "Faltan ambos bandos", "赤青両方にプレイヤー必要", "양 팀 모두 플레이어 필요" },
            ["lan_slot_red1"] = new[] { "红方 1 号位  RED 1", "RED 1", "紅方 1 號位  RED 1", "ROJO 1", "レッド 1", "레드 1" },
            ["lan_slot_red2"] = new[] { "红方 2 号位  RED 2", "RED 2", "紅方 2 號位  RED 2", "ROJO 2", "レッド 2", "레드 2" },
            ["lan_slot_blue1"] = new[] { "蓝方 1 号位  BLUE 1", "BLUE 1", "藍方 1 號位  BLUE 1", "AZUL 1", "ブルー 1", "블루 1" },
            ["lan_slot_blue2"] = new[] { "蓝方 2 号位  BLUE 2", "BLUE 2", "藍方 2 號位  BLUE 2", "AZUL 2", "ブルー 2", "블루 2" },
            ["lan_slot_join_empty"] = new[] { "空位 · 点击加入", "Empty · Click to Join", "空位 · 點擊加入", "Vacío · Clic para entrar", "空き枠 · クリックで参加", "빈 자리 · 클릭하여 선택" },
            ["lan_slot_tag_you"] = new[] { "你", "YOU", "你", "TÚ", "自分", "나" },
            ["lan_slot_tag_host"] = new[] { "房主", "HOST", "房主", "HOST", "ホスト", "방장" },
            ["lan_room_slots_hint"] = new[] { "点击任意空槽切换红蓝阵营 · 两边均有玩家即可开赛", "Click any empty slot to switch side · Both sides need >= 1 player", "點擊任意空槽切換紅藍陣營 · 兩邊均有玩家即可開賽", "Pulsa una ranura vacía para cambiar · Mín. 1 por bando", "空き枠クリックで陣営変更 · 両陣営1人以上で開始可能", "빈 슬롯 클릭으로 팀 변경 · 양 팀 1명 이상 시 시작" },
            ["lan_room_waiting_fmt"] = new[] { "{0}/{1} 等待加入", "{0}/{1} Open", "{0}/{1} 等待加入", "{0}/{1} Abierta", "{0}/{1} 募集中", "{0}/{1} 대기 중" },
            ["lan_room_inmatch_fmt"] = new[] { "{0}/{1} 对战中", "{0}/{1} In Match", "{0}/{1} 對戰中", "{0}/{1} En curso", "{0}/{1} 対戦中", "{0}/{1} 경기 중" },
            ["lan_st_ready_2v2"] = new[] { "房间就绪 ({0}v{1}) · 房主可点击「开始比赛」发车！", "Room Ready ({0}v{1}) · Host can click 'Start Match'!", "房間就緒 ({0}v{1}) · 房主可點擊「開始比賽」發車！", "Sala lista ({0}v{1}) · ¡El anfitrión puede iniciar!", "準備完了 ({0}v{1}) · ホストは「マッチ開始」を押せます！", "경기 준비 완료 ({0}v{1}) · 방장이 「경기 시작」을 누르세요!" },
            ["lan_st_need_both_sides"] = new[] { "当前阵容 {0}v{1} · 红蓝双方均需至少 1 名玩家才可开赛", "Current teams {0}v{1} · Both Red & Blue need at least 1 player to start", "目前陣容 {0}v{1} · 紅藍雙方均需至少 1 名玩家才可開賽", "Equipos {0}v{1} · Se requiere al menos 1 jugador por bando", "現在 {0}v{1} · 赤青両陣営に1人以上必要です", "현재 {0}v{1} · 레드와 블루 양 팀에 최소 1명씩 필요합니다" },
            ["lan_rooms_title"] = new[] { "搜索局域网房间", "LAN ROOMS", "搜尋區網房間", "SALAS LAN", "LAN ルーム検索", "LAN 방 검색" },
            ["lan_refresh"] = new[] { "刷新", "Refresh", "重新整理", "Actualizar", "更新", "새로고침" },
            ["lan_rooms_empty"] = new[] { "暂未发现附近房间 · 请确认房主已点「创建联机房间」且在同一 Wi-Fi / 手机热点下（无需输 IP，搜到后点一下即可加入）", "No rooms found yet. Make sure the Host clicked 'Create LAN Room' on the same Wi-Fi / hotspot (one-click join, no IP needed).", "暫未發現附近房間 · 請確認房主已點「建立連線房間」且在同一 Wi-Fi / 手機熱點下（無需輸 IP，搜到後點一下即可加入）", "Sin salas cercanas. Confirma que el anfitrión creó la sala LAN en el mismo Wi-Fi o punto de acceso.", "近くの部屋が見つかりません。同じWi-Fi/テザリング上でホストがLANルームを作成しているか確認してください。", "주변 방이 없습니다. 같은 Wi-Fi / 핫스팟에서 호스트가 LAN 방을 만들었는지 확인하세요 (IP 입력 불필요)." },
            ["lan_fallback_lbl"] = new[] { "搜不到房间时可用 · 手动 IP 直连", "Direct IP Connect (Fallback)", "搜不到房間時可用 · 手動 IP 直連", "Conexión directa por IP (Alternativa)", "見つからない場合 · IP 直接接続", "방이 보이지 않을 때 · 수동 IP 직접 연결" },
            ["lan_host_ip_lbl"] = new[] { "房主 IP", "Host IP", "房主 IP", "IP anfitrión", "ホスト IP", "호스트 IP" },
            ["lan_join_ip"] = new[] { "IP 直连", "Connect", "IP 直連", "Conectar", "接続", "직접 연결" },
            ["lan_disconnect"] = new[] { "断开连接", "Disconnect", "斷開連線", "Desconectar", "切断", "연결 끊기" },
            ["lan_footer_hint"] = new[] { "支持同 Wi-Fi / 手机热点直连 · 亦支持输入 127.0.0.1 本机双开测试 · × 确认 · ○ 返回", "Works on same Wi-Fi / mobile hotspot · Supports 127.0.0.1 local loopback · × Confirm · ○ Back", "支援同 Wi-Fi / 手機熱點直連 · 亦支援輸入 127.0.0.1 本機雙開測試 · × 確認 · ○ 返回", "Funciona en Wi-Fi / hotspot local · Soporta 127.0.0.1 · × Aceptar · ○ Volver", "同一Wi-Fi・テザリング対応 · 127.0.0.1 同一PCテスト対応 · × 決定 · ○ 戻る", "동일 Wi-Fi / 핫스팟 지원 · 127.0.0.1 로컬 테스트 가능 · × 확인 · ○ 뒤로" },
            ["lan_room_full"] = new[] { "已满", "Full", "已滿", "Llena", "満員", "만원" },
            ["lan_room_join"] = new[] { "加入", "Join", "加入", "Unirse", "参加", "참가" },
            ["lan_room_inmatch"] = new[] { "2/2 对战中", "2/2 In Match", "2/2 對戰中", "2/2 En curso", "2/2 対戦中", "2/2 경기 중" },
            ["lan_room_waiting"] = new[] { "1/2 等待蓝方加入", "1/2 Waiting for Blue", "1/2 等待藍方加入", "1/2 Esperando Azul", "1/2 ブルー待機中", "1/2 블루 대기 중" },
            ["lan_room_lan"] = new[] { "局域网", "LAN", "區網", "LAN", "LAN", "LAN" },
            ["lan_scan_hosting"] = new[] { "当前作为红方房主广播中 · 同局域网队友将自动搜到你的房间", "Broadcasting as Red Host · Players on the same LAN will see your room automatically", "目前作為紅方房主廣播中 · 同區網隊友將自動搜到你的房間", "Transmitiendo como anfitrión rojo · Los jugadores en la misma LAN verán tu sala", "レッドホストとしてブロードキャスト中 · 同一LANの仲間が自動検出します", "레드 호스트 브로드캐스트 중 · 같은 LAN 플레이어가 자동으로 방을 찾습니다" },
            ["lan_scan_joined"] = new[] { "已加入蓝方阵营 · {0}", "Joined Blue Alliance · {0}", "已加入藍方陣營 · {0}", "Unido a Alianza Azul · {0}", "ブルー同盟として参加中 · {0}", "블루 얼라이언스 참가됨 · {0}" },
            ["lan_scan_connecting"] = new[] { "正在尝试连接红方主机...", "Connecting to Red Host...", "正在嘗試連線紅方主機...", "Conectando al anfitrión rojo...", "レッドホストへ接続中...", "레드 호스트 연결 중..." },
            ["lan_scan_found"] = new[] { "已发现 {0} 个局域网房间（实时刷新中{1}）", "Found {0} LAN room(s) (live scanning{1})", "已發現 {0} 個區網房間（即時重新整理中{1}）", "{0} sala(s) LAN encontrada(s) (actualizando{1})", "{0} 件のLANルームを検出（更新中{1}）", "LAN 방 {0}개 발견 (실시간 검색 중{1})" },
            ["lan_scan_searching"] = new[] { "正在自动搜索局域网房间（Multicast + 子网广播{0}）", "Scanning for LAN rooms (Multicast + Broadcast{0})", "正在自動搜尋區網房間（Multicast + 子網廣播{0}）", "Buscando salas LAN (Multicast + Broadcast{0})", "LANルームを自動検索中（Multicast + ブロードキャスト{0}）", "LAN 방 자동 검색 중 (Multicast + 브로드캐스트{0})" },
            ["lan_roster_red"] = new[] { "红方阵营 RED", "RED ALLIANCE", "紅方陣營 RED", "ALIANZA ROJA", "レッド同盟", "레드 얼라이언스" },
            ["lan_roster_blue"] = new[] { "蓝方阵营 BLUE", "BLUE ALLIANCE", "藍方陣營 BLUE", "ALIANZA AZUL", "ブルー同盟", "블루 얼라이언스" },
            ["lan_roster_you_host"] = new[] { "本机房主 · 已就绪", "You (Host) · Ready", "本機房主 · 已就緒", "Tú (Anfitrión) · Listo", "あなた(ホスト) · 準備完了", "나 (호스트) · 준비 완료" },
            ["lan_roster_you_blue"] = new[] { "本机蓝方 · 已就绪", "You (Blue) · Ready", "本機藍方 · 已就緒", "Tú (Azul) · Listo", "あなた(ブルー) · 準備完了", "나 (블루) · 준비 완료" },
            ["lan_roster_waiting"] = new[] { "等待蓝方加入...", "Waiting for Blue...", "等待藍方加入...", "Esperando jugador azul...", "ブルー参加待ち...", "블루 참가 대기 중..." },

            // ===== LAN MANAGER STATUSES =====
            ["lan_st_idle"] = new[] { "未连接 · 请选择创建联机房间或加入局域网房间", "Disconnected · Create a LAN room or join an open room", "未連線 · 請選擇建立連線房間或加入區網房間", "Desconectado · Crea una sala LAN o únete a una abierta", "未接続 · LANルームを作成するか既存の部屋へ参加してください", "연결 안 됨 · LAN 방을 만들거나 열린 방에 참가하세요" },
            ["lan_st_host_fail"] = new[] { "创建房间失败（端口 {0} 被占用）：{1}", "Failed to host (port {0} in use): {1}", "建立房間失敗（連接埠 {0} 被佔用）：{1}", "Error al crear sala (puerto {0} ocupado): {1}", "部屋作成失敗（ポート {0} 使用中）：{1}", "방 생성 실패 (포트 {0} 사용 중): {1}" },
            ["lan_st_hosting"] = new[] { "已创建房间 ({0}:{1}) · 最多支持 2v2，等待其他玩家加入...", "Room open ({0}:{1}) · Up to 2v2, waiting for players...", "已建立房間 ({0}:{1}) · 最多支援 2v2，等待其他玩家加入...", "Sala creada ({0}:{1}) · Hasta 2v2, esperando jugadores...", "部屋作成済み ({0}:{1}) · 最大2v2、参加待ち...", "방 생성됨 ({0}:{1}) · 최대 2v2, 플레이어 대기 중..." },
            ["lan_st_bad_ip"] = new[] { "无效的 IP 地址：{0}", "Invalid IP address: {0}", "無效的 IP 位址：{0}", "Dirección IP no válida: {0}", "無効なIPアドレス：{0}", "잘못된 IP 주소: {0}" },
            ["lan_st_client_fail"] = new[] { "初始化客户端网络失败：{0}", "Client network init failed: {0}", "初始化用戶端網路失敗：{0}", "Error al iniciar cliente de red: {0}", "クライアント通信初期化失敗：{0}", "클라이언트 네트워크 초기화 실패: {0}" },
            ["lan_st_connecting"] = new[] { "正在连接红方主机 {0}:{1} ...", "Connecting to Red Host {0}:{1} ...", "正在連線紅方主機 {0}:{1} ...", "Conectando a {0}:{1} ...", "レッドホスト {0}:{1} へ接続中...", "레드 호스트 {0}:{1} 연결 중..." },
            ["lan_st_pk_live"] = new[] { "红蓝 2:00 对抗进行中", "2:00 Red vs Blue PK in progress", "紅藍 2:00 對抗進行中", "Duelo 2:00 Rojo vs Azul en curso", "2:00 レッド対ブルー対戦中", "2:00 레드 vs 블루 PK 진행 중" },
            ["lan_st_free_live"] = new[] { "局域网自由联机进行中", "LAN Free Practice in progress", "區網自由連線進行中", "Práctica libre LAN en curso", "LANフリー練習中", "LAN 자유 플레이 진행 중" },
            ["lan_st_blue_ready"] = new[] { "蓝方已连接 ({0}) · 准备就绪", "Blue connected ({0}) · Ready to start", "藍方已連線 ({0}) · 準備就緒", "Azul conectado ({0}) · Listo", "ブルー接続済み ({0}) · 準備完了", "블루 연결됨 ({0}) · 시작 준비 완료" },
            ["lan_st_blue_lost"] = new[] { "蓝方连接已断开 · 重新等待蓝方加入 ({0}:{1})", "Blue disconnected · Waiting again ({0}:{1})", "藍方連線已中斷 · 重新等待藍方加入 ({0}:{1})", "Azul desconectado · Esperando de nuevo ({0}:{1})", "ブルー切断 · 再参加待ち ({0}:{1})", "블루 연결 끊김 · 재접속 대기 중 ({0}:{1})" },
            ["lan_st_blue_joined"] = new[] { "蓝方已加入 ({0}) · 点击「开始红蓝对抗」发车！", "Blue joined ({0}) · Click 'Start 1v1 PK' to begin!", "藍方已加入 ({0}) · 點擊「開始紅藍對抗」發車！", "Azul unido ({0}) · ¡Pulsa 'Iniciar duelo PK'!", "ブルー参加 ({0}) · 「対戦スタート」で開始！", "블루 참가 ({0}) · 「1v1 PK 시작」을 눌러 시작하세요!" },
            ["lan_st_blue_left"] = new[] { "蓝方已主动退出 · 等待新玩家加入 ({0}:{1})", "Blue left the room · Waiting for player ({0}:{1})", "藍方已主動退出 · 等待新玩家加入 ({0}:{1})", "Azul salió · Esperando nuevo jugador ({0}:{1})", "ブルー退出 · 次の参加者待ち ({0}:{1})", "블루가 퇴장했습니다 · 새 플레이어 대기 중 ({0}:{1})" },
            ["lan_st_timeout"] = new[] { "连接超时 · 请确认房主已创建房间且在同一局域网（或放行防火墙）", "Connection timed out · Verify Host is running on the same LAN / check firewall", "連線逾時 · 請確認房主已建立房間且在同一區網（或放行防火牆）", "Tiempo agotado · Verifica sala activa en la misma LAN y cortafuegos", "接続タイムアウト · 同一LANでホスト起動中かファイアウォールを確認してください", "연결 시간 초과 · 같은 LAN에서 방이 열려 있는지 및 방화벽을 확인하세요" },
            ["lan_st_host_lost"] = new[] { "与红方主机连接中断（超时）", "Lost connection to Red Host (timed out)", "與紅方主機連線中斷（逾時）", "Se perdió la conexión con el anfitrión rojo", "レッドホストとの接続が切れました", "레드 호스트와의 연결이 끊어졌습니다" },
            ["lan_st_connected_wait"] = new[] { "已加入房间 {0} · 可自由点选红蓝槽位，等待房主开赛...", "Joined room {0} · Pick your alliance slot, waiting for Host...", "已加入房間 {0} · 可自由點選紅藍槽位，等待房主開賽...", "Unido a {0} · Elige bando, esperando al anfitrión...", "部屋 {0} に参加 · 陣営を選択し開始待機中...", "방 {0} 참가됨 · 팀 슬롯을 선택하고 방장의 시작을 기다리세요..." },
            ["lan_st_host_closed"] = new[] { "红方房主已关闭房间", "Red Host closed the room", "紅方房主已關閉房間", "El anfitrión rojo cerró la sala", "レッドホストが部屋を閉じました", "레드 호스트가 방을 닫았습니다" },

            // ===== REFEREE ALERTS (G407) =====
            ["ref_side_red"] = new[] { "红方", "RED", "紅方", "ROJO", "レッド", "레드" },
            ["ref_side_blue"] = new[] { "蓝方", "BLUE", "藍方", "AZUL", "ブルー", "블루" },
            ["ref_ally_red"] = new[] { "红盟", "Red", "紅盟", "Rojo", "赤同盟", "레드" },
            ["ref_ally_blue"] = new[] { "蓝盟", "Blue", "藍盟", "Azul", "青同盟", "블루" },
            ["ref_warn"] = new[] { "[警告] G407 卡球超载 ({0}/{1})！松开 L2 退球，或按 L1 / 发射！", "[WARNING] G407 Overload ({0}/{1})! Release L2 to eject, or press L1 / Fire!", "[警告] G407 卡球超載 ({0}/{1})！放開 L2 退球，或按 L1 / 發射！", "[AVISO] Sobrecarga G407 ({0}/{1}). ¡Suelta L2 o pulsa L1 / Disparo!", "[警告] G407 超過保持 ({0}/{1})！L2離して排出か L1/発射！", "[경고] G407 과적 ({0}/{1})! L2를 놓거나 L1/발사로 배출하세요!" },
            ["ref_warn_carry"] = new[] { "[警告] G407 车顶/车内卡球 ({0}/{1})！车上携带也算持球，请立即甩落或排出！", "[WARNING] G407 Roof/Chassis Carry ({0}/{1})! Balls on/in robot count — shake off or eject!", "[警告] G407 車頂/車內卡球 ({0}/{1})！車上攜帶也算持球，請立即甩落或排出！", "[AVISO] G407 Balón en chasis ({0}/{1}). ¡Cuenta como control, suéltalo ya!", "[警告] G407 車体上・内部保持 ({0}/{1})！すぐ落として排出してください！", "[경고] G407 차체 위/내부 보유 ({0}/{1})! 즉시 떨어뜨리거나 배출하세요!" },
            ["ref_warn_corner"] = new[] { "[警告] G407 角落圈球控球 ({0}/{1})！车与角落围住的球也算控制，请立即让开！", "[WARNING] G407 Corner Trapping ({0}/{1})! Balls sealed in a corner count — back away!", "[警告] G407 角落圈球控球 ({0}/{1})！車與角落圍住的球也算控制，請立即讓開！", "[AVISO] G407 Retención en esquina ({0}/{1}). ¡Los balones bloqueados cuentan, apártate!", "[警告] G407 コーナー囲い込み ({0}/{1})！角に閉じ込めた球も保持扱い、離れてください！", "[경고] G407 코너 가두기 ({0}/{1})! 코너에 가둔 공도 보유로 인정됩니다. 비켜주세요!" },
            ["ref_major"] = new[] { "[大犯规] {0} G407 超持 ({1}/{2}) · {3} +{4} 分！", "[MAJOR FOUL] {0} G407 ({1}/{2}) · {3} +{4} pts!", "[大犯規] {0} G407 超持 ({1}/{2}) · {3} +{4} 分！", "[FALTA GRAVE] {0} G407 ({1}/{2}) · {3} +{4} pts!", "[重大反則] {0} G407 ({1}/{2}) · {3} +{4}点！", "[중반칙] {0} G407 ({1}/{2}) · {3} +{4}점!" },
            ["ref_yellow"] = new[] { "[黄牌] {0} YELLOW CARD (G407 {1}/{2}) · {3} +{4}！", "[YELLOW CARD] {0} G407 ({1}/{2}) · {3} +{4} pts!", "[黃牌] {0} YELLOW CARD (G407 {1}/{2}) · {3} +{4}！", "[TARJETA AMARILLA] {0} G407 ({1}/{2}) · {3} +{4}!", "[イエローカード] {0} G407 ({1}/{2}) · {3} +{4}！", "[옐로카드] {0} G407 ({1}/{2}) · {3} +{4}점!" },
            ["ref_red_pk"] = new[] { "[红牌 DQ] {0} 两黄变红直接判负！{1}获胜！", "[RED CARD DQ] {0} disqualified! {1} WINS!", "[紅牌 DQ] {0} 兩黃變紅直接判負！{1}獲勝！", "[ROJA DQ] ¡{0} descalificado! ¡GANA {1}!", "[レッドカードDQ] {0} 退場失格！{1} の勝利！", "[레드카드 DQ] {0} 실격 패배! {1} 승리!" },
            ["ref_red_solo"] = new[] { "[红牌 DQ] 累计两张黄牌 (G407 {0}/{1})！{2} +{3}", "[RED CARD DQ] 2 Yellow Cards (G407 {0}/{1})! {2} +{3}", "[紅牌 DQ] 累計兩張黃牌 (G407 {0}/{1})！{2} +{3}", "[ROJA DQ] 2 amarillas (G407 {0}/{1}). {2} +{3}", "[レッドカードDQ] イエロー2枚累積 (G407 {0}/{1})！{2} +{3}", "[레드카드 DQ] 옐로카드 2회 누적 (G407 {0}/{1})! {2} +{3}" },

            // ===== AUTONOMOUS PEDROPATHING 2D PLANNER & DUAL-ROBOT COOP =====
            ["auto_title"] = new[] { "自动阶段路线编排 · PedroPathing 2D", "Autonomous Planner · PedroPathing 2D", "自動階段路線編排 · PedroPathing 2D", "Planificador Auto · PedroPathing 2D", "自動フェーズ設計 · PedroPathing 2D", "자율 주행 설계 · PedroPathing 2D" },
            ["auto_subtitle"] = new[] { "红方双车配合 · 点空地添点 · 拖动路点/手柄/箭头 · Shift+点图设零点 · 右键删点", "Red 1+2 Coop · Click to add · Drag nodes/handles/heading · Shift+Click origin · Right-click delete", "紅方雙車配合 · 點空地添點 · 拖曳路點/手柄/箭頭 · Shift+點圖設零點 · 右鍵刪點", "Rojo 1+2 · Clic añadir · Arrastra nodos/manijas · Shift+Clic origen · Clic der. borrar", "レッド2台連携 · クリック追加 · ドラッグ調整 · Shift+クリック原点設定 · 右クリック削除", "레드 2대 협동 · 클릭 추가 · 드래그 편집 · Shift+클릭 원점 지정 · 우클릭 삭제" },
            ["auto_preset_fmt"] = new[] { "模板: {0}", "Preset: {0}", "範本: {0}", "Plantilla: {0}", "プリセット: {0}", "프리셋: {0}" },
            ["auto_preset_0"] = new[] { "双车 8 球翻巢", "Dual 8-Ball Tip", "雙車 8 球翻巢", "Doble 8 bolas", "2台8球反転", "듀얼 8구 플립" },
            ["auto_preset_1"] = new[] { "北花筒清扫+狙击", "Flower + Sniper", "北花筒清掃+狙擊", "Flor + Tirador", "北花回収+狙撃", "플라워+스나이퍼" },
            ["auto_preset_2"] = new[] { "空白路线", "Blank Route", "空白路線", "Ruta vacía", "白紙ルート", "빈 경로" },
            ["auto_copy_json"] = new[] { "复制 JSON", "Copy JSON", "複製 JSON", "Copiar JSON", "JSONコピー", "JSON 복사" },
            ["auto_paste_json"] = new[] { "粘贴 JSON", "Paste JSON", "貼上 JSON", "Pegar JSON", "JSON貼付", "JSON 붙여넣기" },
            ["auto_export_java"] = new[] { "导出 Pedro Java", "Export Pedro Java", "匯出 Pedro Java", "Exportar Java", "Pedro Java出力", "Pedro Java 내보내기" },
            ["auto_legend"] = new[] { "红1/橙红2 · 青=C1/C2手柄 · 黄=发射 · 蓝=等待 · 绿=放铲 · 紫=收铲", "Red 1/Amber 2 · Cyan=Bezier · Gold=Fire · Blue=Wait · Green=Scoop Down · Purple=Scoop Up", "紅1/橙紅2 · 青=C1/C2手柄 · 黃=發射 · 藍=等待 · 綠=放鏟 · 紫=收鏟", "Rojo 1/Ámbar 2 · Cian=Bézier · Oro=Tiro · Azul=Espera · Verde=Bajar pala · Morado=Subir", "赤1/橙2 · 青=ベジェ · 金=発射 · 水=待機 · 緑=展開 · 紫=収納", "레드1/주황2 · 청록=베지어 · 금=발사 · 파랑=대기 · 초록=내림 · 보라=올림" },
            ["auto_play_2d"] = new[] { "▶ 2D 预览", "▶ Preview", "▶ 2D 預覽", "▶ Vista 2D", "▶ 2D再生", "▶ 2D 미리보기" },
            ["auto_pause_2d"] = new[] { "⏸ 暂停", "⏸ Pause", "⏸ 暫停", "⏸ Pausa", "⏸ 停止", "⏸ 일시정지" },
            ["auto_col_ok"] = new[] { "双车安全 · 最小间距 {0:F2} m", "Safe · Min gap {0:F2} m", "雙車安全 · 最小間距 {0:F2} m", "Seguro · Mín. {0:F2} m", "安全 · 最小距離 {0:F2} m", "안전 · 최소 간격 {0:F2} m" },
            ["auto_col_single"] = new[] { "单车模式 · 无双车冲突", "Single Bot · Clear", "單車模式 · 無雙車衝突", "Un solo robot", "単機モード", "단독 모드" },
            ["auto_col_warn"] = new[] { "⚠ 路径碰撞风险 @ {0:F1}s (点此定位)", "⚠ Conflict @ {0:F1}s (Click to view)", "⚠ 路徑碰撞風險 @ {0:F1}s (點此定位)", "⚠ Colisión @ {0:F1}s (Clic)", "⚠ 衝突リスク @ {0:F1}s (クリック確認)", "⚠ 충돌 위험 @ {0:F1}s (클릭 확인)" },
            ["auto_tab_red1"] = new[] { "红 1 · RED 1 (主车)", "RED 1 (Lead)", "紅 1 · RED 1 (主車)", "ROJO 1 (Líder)", "レッド1 (主機)", "레드 1 (메인)" },
            ["auto_tab_red2"] = new[] { "红 2 · RED 2 (僚车)", "RED 2 (Partner)", "紅 2 · RED 2 (僚車)", "ROJO 2 (Aliado)", "レッド2 (僚機)", "레드 2 (파트너)" },
            ["auto_enable_red2"] = new[] { "启用红 2 协同", "Enable Red 2", "啟用紅 2 協同", "Activar Rojo 2", "レッド2を有効化", "레드 2 활성화" },
            ["auto_robot_lbl"] = new[] { "参赛机型", "Robot Model", "參賽機型", "Modelo robot", "使用ロボット", "로봇 기체" },
            ["auto_delay_lbl"] = new[] { "起步延时", "Start Delay", "起步延時", "Retardo inicio", "発進遅延", "출발 지연" },
            ["auto_origin_lbl"] = new[] { "坐标零点", "Coord Origin", "座標零點", "Origen coord.", "座標原点", "좌표 원점" },
            ["auto_origin_offset_lbl"] = new[] { "零点偏移", "Origin (in/°)", "零點偏移", "Desfase (in/°)", "原点位置/角", "원점 (in/°)" },
            ["auto_origin_bl"] = new[] { "左下角 Pedro (0..144)", "SW Pedro (0..144)", "左下角 Pedro (0..144)", "SO Pedro (0..144)", "左下 Pedro (0..144)", "좌하단 Pedro (0..144)" },
            ["auto_origin_center"] = new[] { "场地中心 (-72..+72)", "Center (-72..+72)", "場地中心 (-72..+72)", "Centro (-72..+72)", "中央 (-72..+72)", "중앙 (-72..+72)" },
            ["auto_origin_tl"] = new[] { "左上角 (NW)", "Top-Left (NW)", "左上角 (NW)", "Sup. Izq. (NO)", "左上 (NW)", "좌상단 (NW)" },
            ["auto_origin_br"] = new[] { "右下角 (SE)", "Bottom-Right (SE)", "右下角 (SE)", "Inf. Der. (SE)", "右下 (SE)", "우하단 (SE)" },
            ["auto_origin_tr"] = new[] { "右上角 (NE)", "Top-Right (NE)", "右上角 (NE)", "Sup. Der. (NE)", "右上 (NE)", "우상단 (NE)" },
            ["auto_origin_custom"] = new[] { "自定义零点", "Custom Origin", "自訂零點", "Origen propio", "カスタム原点", "사용자 원점" },
            ["auto_origin_use_wp"] = new[] { "当前点设零", "Origin = Pt", "當前點設零", "Origen = Pto", "選択点を原点", "선택점을 원점" },
            ["auto_origin_zero_start"] = new[] { "起点归零(含朝向)", "Zero At Start", "起點歸零(含朝向)", "Cero en inicio", "始点で0点化", "시작점 영점화" },
            ["auto_toast_origin_set"] = new[] { "✓ 已更新自定义坐标零点 (0, 0)", "✓ Updated custom coordinate origin (0, 0)", "✓ 已更新自訂座標零點 (0, 0)", "✓ Origen personalizado actualizado", "✓ カスタム座標原点を更新しました", "✓ 사용자 좌표 원점 업데이트 완료" },
            ["auto_toast_origin_start"] = new[] { "✓ 已将起点设为 (0, 0, 0°) 零点", "✓ Zeroed origin & axis at Start Pose (0, 0, 0°)", "✓ 已將起點設為 (0, 0, 0°) 零點", "✓ Origen y eje en cero en el inicio", "✓ 始点を (0, 0, 0°) 原点に設定しました", "✓ 시작점을 (0, 0, 0°) 원점으로 설정 완료" },
            ["auto_wp_start"] = new[] { "起点 S", "Start S", "起點 S", "Inicio S", "開始点 S", "시작점 S" },
            ["auto_wp_num"] = new[] { "路点 #{0}", "Waypoint #{0}", "路點 #{0}", "Punto #{0}", "経由点 #{0}", "경유지 #{0}" },
            ["auto_wp_add"] = new[] { "+ 末尾添点", "+ Add Point", "+ 末尾添點", "+ Añadir", "+ 点追加", "+ 점 추가" },
            ["auto_wp_del"] = new[] { "删除路点", "Delete Point", "刪除路點", "Borrar", "削除", "삭제" },
            ["auto_wp_reset"] = new[] { "重置本车", "Reset Bot", "重置本車", "Reiniciar", "初期化", "초기화" },
            ["auto_coords_lbl"] = new[] { "路点坐标", "Position", "路點座標", "Posición", "座標位置", "좌표 위치" },
            ["auto_heading_lbl"] = new[] { "朝向角度", "Heading", "朝向角度", "Rumbo", "車体角度", "방향 각도" },
            ["auto_curve_lbl"] = new[] { "曲线类型", "Curve Type", "曲線類型", "Tipo curva", "曲線タイプ", "곡선 유형" },
            ["auto_curve_cubic"] = new[] { "三次贝塞尔 (Cubic)", "Cubic Bezier", "三次貝塞爾 (Cubic)", "Bézier cúbica", "3次ベジェ (Cubic)", "3차 베지어 (Cubic)" },
            ["auto_curve_quad"] = new[] { "二次贝塞尔 (Quad)", "Quadratic Bezier", "二次貝塞爾 (Quad)", "Bézier cuadrática", "2次ベジェ (Quad)", "2차 베지어 (Quad)" },
            ["auto_curve_line"] = new[] { "直线段 (Line)", "Straight Line", "直線段 (Line)", "Línea recta", "直線 (Line)", "직선 (Line)" },
            ["auto_hmode_lbl"] = new[] { "朝向插值", "Heading Mode", "朝向插值", "Interpolación", "角度補間", "방향 보간" },
            ["auto_hmode_linear"] = new[] { "线性插值 (Linear)", "Linear Interp", "線性插值 (Linear)", "Lineal", "線形補間 (Linear)", "선형 보간 (Linear)" },
            ["auto_hmode_tangent"] = new[] { "沿切线 (Tangent)", "Tangent Follow", "沿切線 (Tangent)", "Tangente", "接線追従 (Tangent)", "접선 추종 (Tangent)" },
            ["auto_hmode_const"] = new[] { "锁定恒定 (Const)", "Constant", "鎖定恆定 (Const)", "Constante", "一定角度 (Const)", "고정 각도 (Const)" },
            ["auto_speed_lbl"] = new[] { "巡航速度", "Cruise Speed", "巡航速度", "Velocidad", "巡航速度", "주행 속도" },
            ["auto_transit_lbl"] = new[] { "途中动作", "In-Transit", "途中動作", "En ruta", "移動中動作", "이동 중 동작" },
            ["auto_chip_intake"] = new[] { "吸球 Intake", "Intake", "吸球 Intake", "Recoger", "吸込", "인테이크" },
            ["auto_chip_scoop"] = new[] { "放铲 Scoop", "Scoop", "放鏟 Scoop", "Pala", "スクープ", "스쿠프" },
            ["auto_chip_aim"] = new[] { "自瞄 Aim", "Auto-Aim", "自瞄 Aim", "Auto-apuntar", "自動照準", "자동 조준" },
            ["auto_wait_lbl"] = new[] { "到位等待", "Dwell Wait", "到位等待", "Espera", "到達待機", "도착 대기" },
            ["auto_fire_lbl"] = new[] { "到位发射", "Fire At Point", "到位發射", "Disparar", "到達発射", "도착 발사" },
            ["auto_fire_dur_lbl"] = new[] { "发射时长", "Fire Duration", "發射時長", "Duración tiro", "発射時間", "발사 시간" },
            ["auto_point_act_lbl"] = new[] { "到位动作", "At-Point", "到位動作", "En el punto", "到達時動作", "도착 시 동작" },
            ["auto_move_scoop_lbl"] = new[] { "途中花铲", "Move Scoop", "途中花鏟", "Pala en ruta", "移動中スクープ", "이동 중 스쿠프" },
            ["auto_point_scoop_lbl"] = new[] { "到位花铲", "Point Scoop", "到位花鏟", "Pala en punto", "到達時スクープ", "도착 시 스쿠프" },
            ["auto_scoop_keep"] = new[] { "保持", "Keep", "保持", "Mantener", "維持", "유지" },
            ["auto_scoop_down"] = new[] { "放铲", "Down", "放鏟", "Bajar", "展開", "내림" },
            ["auto_scoop_up"] = new[] { "收铲", "Up", "收鏟", "Subir", "収納", "올림" },
            ["auto_chip_outtake"] = new[] { "吐球 Outtake", "Outtake", "吐球 Outtake", "Expulsar", "逆転排出", "역회전 배출" },
            ["auto_launch_sandbox"] = new[] { "▶ 30s 自动演练 (3D 实测)", "▶ 30s Auto Sandbox (3D)", "▶ 30s 自動演練 (3D 實測)", "▶ Sandbox Auto 30s", "▶ 30s 自動テスト (3D)", "▶ 30s 자율 테스트 (3D)" },
            ["auto_launch_full230"] = new[] { "★ 2:30 完整正赛 (Auto → TeleOp)", "★ 2:30 Full Match (Auto → TeleOp)", "★ 2:30 完整正賽 (Auto → TeleOp)", "★ Partido 2:30 (Auto → TeleOp)", "★ 2:30 フルマッチ (Auto→TeleOp)", "★ 2:30 풀 매치 (Auto→TeleOp)" },
            ["auto_footer_hint"] = new[] { "真实 PhysX 3D 双车运行 · 实测出线(+3)/翻巢(+20)/停靠(+5)与碰撞 · Esc 返回", "Live 3D PhysX dual-robot run · Tests Leave (+3), Hive (+20), Park (+5) & collisions · Esc Back", "真實 PhysX 3D 雙車運行 · 實測出線(+3)/翻巢(+20)/停靠(+5)與碰撞 · Esc 返回", "Simulación 3D PhysX real · Salida(+3), Hive(+20), Park(+5) y colisiones · Esc Volver", "実物理3D2台連動 · 離脱(+3)/反転(+20)/駐車(+5)・衝突検証 · Esc 戻る", "실물리 3D 2대 연동 · 이탈(+3)/플립(+20)/주차(+5)·충돌 검증 · Esc 뒤로" },
            ["auto_toast_json_copied"] = new[] { "✓ 已复制双车路线 JSON 到剪贴板", "✓ Copied dual-robot JSON plan to clipboard", "✓ 已複製雙車路線 JSON 到剪貼簿", "✓ Plan JSON copiado al portapapeles", "✓ 2台ルートJSONをコピーしました", "✓ 2대 경로 JSON 복사 완료" },
            ["auto_toast_json_pasted"] = new[] { "✓ 已从剪贴板导入路线配置！", "✓ Imported Auto plan from clipboard!", "✓ 已從剪貼簿匯入路線配置！", "✓ ¡Plan importado del portapapeles!", "✓ クリップボードから読込完了！", "✓ 클립보드에서 경로를 불러왔습니다!" },
            ["auto_toast_json_invalid"] = new[] { "✕ 剪贴板不是有效的 BioBuzz 自动路线 JSON", "✕ Clipboard does not contain valid Auto JSON", "✕ 剪貼簿不是有效的 BioBuzz 自動路線 JSON", "✕ JSON de plan no válido", "✕ 有効なルートJSONではありません", "✕ 유효한 자율 경로 JSON이 아닙니다" },
            ["auto_toast_java_copied"] = new[] { "✓ 已导出 {0} PedroPathing Java 代码到剪贴板！", "✓ Exported {0} PedroPathing Java code to clipboard!", "✓ 已匯出 {0} PedroPathing Java 程式碼到剪貼簿！", "✓ Código PedroPathing Java ({0}) copiado", "✓ {0} のPedroPathing Javaコードをコピーしました！", "✓ {0} PedroPathing Java 코드 복사 완료!" },
            ["auto_toast_preset"] = new[] { "✓ 已切换战术模板：{0}", "✓ Loaded preset: {0}", "✓ 已切換戰術範本：{0}", "✓ Plantilla cargada: {0}", "✓ プリセット切替：{0}", "✓ 프리셋 적용: {0}" },
            ["auto_countdown_sub"] = new[] { "0:30 AUTO 自动阶段准备发车", "0:30 AUTONOMOUS · GET READY", "0:30 AUTO 自動階段準備發車", "0:30 AUTÓNOMO · PREPARADOS", "0:30 AUTO 開始カウント", "0:30 자율 주행 시작 준비" },
            ["sb_title_auto_sandbox"] = new[] { "BioBuzz Simulator  ·  30s 自动演练 (PedroPathing)", "BioBuzz Simulator  ·  30s Auto Sandbox (PedroPathing)", "BioBuzz Simulator  ·  30s 自動演練 (PedroPathing)", "BioBuzz Simulator  ·  Auto 30s (PedroPathing)", "BioBuzz Simulator  ·  30s 自動テスト", "BioBuzz Simulator  ·  30s 자율 테스트" },
            ["sb_title_full_auto"] = new[] { "BioBuzz Simulator  ·  2:30 完整正赛 (0:30 AUTO)", "BioBuzz Simulator  ·  2:30 Full Match (0:30 AUTO)", "BioBuzz Simulator  ·  2:30 完整正賽 (0:30 AUTO)", "BioBuzz Simulator  ·  Partido 2:30 (AUTO)", "BioBuzz Simulator  ·  2:30 フルマッチ (AUTO)", "BioBuzz Simulator  ·  2:30 풀 매치 (AUTO)" },
            ["sb_title_full_teleop"] = new[] { "BioBuzz Simulator  ·  2:30 完整正赛 (2:00 TELEOP)", "BioBuzz Simulator  ·  2:30 Full Match (2:00 TELEOP)", "BioBuzz Simulator  ·  2:30 完整正賽 (2:00 TELEOP)", "BioBuzz Simulator  ·  Partido 2:30 (TELEOP)", "BioBuzz Simulator  ·  2:30 フルマッチ (TELEOP)", "BioBuzz Simulator  ·  2:30 풀 매치 (TELEOP)" },
            ["sb_auto_eom_ok"] = new[] { "出线 +{0}", "Leave +{0}", "出線 +{0}", "Salida +{0}", "離脱 +{0}", "이탈 +{0}" },
            ["sb_auto_eom_hit"] = new[] { "⚠撞车 {0}", "⚠Hit {0}", "⚠撞車 {0}", "⚠Choque {0}", "⚠衝突 {0}", "⚠충돌 {0}" },
            ["auto_speed_btn"] = new[] { "倍速 {0:0.#}×", "Speed {0:0.#}×", "倍速 {0:0.#}×", "Vel. {0:0.#}×", "速度 {0:0.#}×", "배속 {0:0.#}×" },
            ["pause_edit_auto"] = new[] { "返回修改自动路线", "Edit Auto Plan", "返回修改自動路線", "Editar ruta Auto", "自動ルートを編集", "자율 경로 편집" },
            ["sum_auto_title"] = new[] { "30s 自动阶段演练完成", "30s Autonomous Sandbox Complete", "30s 自動階段演練完成", "Sandbox Autónomo 30s Completado", "30s 自動テスト完了", "30s 자율 주행 테스트 완료" },
            ["sum_full230_title"] = new[] { "2:30 完整正赛结束 (Auto + TeleOp)", "2:30 Full Match Complete (Auto + TeleOp)", "2:30 完整正賽結束 (Auto + TeleOp)", "Partido 2:30 Completo (Auto + TeleOp)", "2:30 フルマッチ終了 (Auto + TeleOp)", "2:30 풀 매치 종료 (Auto + TeleOp)" },
            ["sum_auto_caption"] = new[] { "30s 自动阶段实测得分", "AUTO SANDBOX SCORE", "30s 自動階段實測得分", "PUNTUACIÓN AUTO", "自動フェーズ得点", "자율 주행 점수" },
            ["sum_auto_leave_sub"] = new[] { "自动出线 Leave: {0} 车 (+{1})  ·  自动停靠: {2} 车 (+{3})", "Auto Leave: {0} bot(s) (+{1})  ·  Auto Park: {2} (+{3})", "自動出線 Leave: {0} 車 (+{1})  ·  自動停靠: {2} 車 (+{3})", "Salida Auto: {0} (+{1})  ·  Park Auto: {2} (+{3})", "自動離脱: {0}台 (+{1})  ·  自動駐車: {2}台 (+{3})", "자율 이탈: {0}대 (+{1})  ·  자율 주차: {2}대 (+{3})" },
            ["sum_auto_col_clean"] = new[] { "3D 双车 0 碰撞 · 无犯规", "0 3D Collisions · Clean", "3D 雙車 0 碰撞 · 無犯規", "0 colisiones 3D · Limpio", "3D衝突0回 · クリーン", "3D 충돌 0회 · 클린" },
            ["sum_auto_col_hit"] = new[] { "⚠ 3D 双车碰撞 {0} 次 (首次 @ {1:F1}s)", "⚠ {0} 3D Collision(s) (first @ {1:F1}s)", "⚠ 3D 雙車碰撞 {0} 次 (首次 @ {1:F1}s)", "⚠ {0} colisiones 3D (1.ª @ {1:F1}s)", "⚠ 3D衝突 {0}回 (初回 @ {1:F1}s)", "⚠ 3D 충돌 {0}회 (최초 @ {1:F1}s)" },
            ["sum_auto_park_row"] = new[] { "自动停靠 {0} 车 · +{1}", "Auto Park {0} bot(s) · +{1}", "自動停靠 {0} 車 · +{1}", "Park Auto {0} · +{1}", "自動駐車 {0}台 · +{1}", "자율 주차 {0}대 · +{1}" },
            ["sum_auto_eom_deferred"] = new[] { "{0} 颗 · 终场计分 (+0)", "{0} · EOM Only (+0)", "{0} 顆 · 終場計分 (+0)", "{0} · Solo final (+0)", "{0} 個 · 終盤集計 (+0)", "{0}개 · 종료 집계 (+0)" },
            ["sum_full_park_row"] = new[] { "自动 +{0} · 终场 +{1}", "Auto +{0} · TeleOp +{1}", "自動 +{0} · 終場 +{1}", "Auto +{0} · Final +{1}", "自動 +{0} · 終盤 +{1}", "자율 +{0} · 종료 +{1}" },
            ["sum_edit_auto"] = new[] { "修改路线", "Edit Plan", "修改路線", "Editar ruta", "ルート編集", "경로 편집" },

            // ===== CHANGELOG ENTRIES =====
            ["cl_badge_latest"] = new[] { "当前版本 LATEST", "LATEST", "當前版本 LATEST", "ACTUAL", "最新版", "최신 버전" },
            ["cl_badge_hist"] = new[] { "历史版本", "ARCHIVE", "歷史版本", "ANTERIOR", "過去版", "이전 버전" },
            ["cl_badge_first"] = new[] { "首个测试版", "INITIAL BETA", "首個測試版", "PRIMERA BETA", "初回ベータ", "초기 베타" },

            ["cl_v122_1"] = new[] { "• Blender 冠军赛场场馆与官方结构件精模重构：使用 Blender 全新构建体育馆工字钢壁柱、四弦 3D 铝桁架与工业 LED 顶灯、双屏实时计分台与 FMS 路由器、带 REV Driver Hub 底座与红蓝灯带的联盟操控台、镀锌钢架伸缩看台与下垂隔离栏，以及 80/20 槽铝中央 A-Frame、AndyMark 风格围栏、模压加强筋装球盒、花筒五金件与 Hive 液压阻尼转轴，同时完整保留原有物理碰撞体实现零回归。", "• Blender Pro Arena & Field Fixture Overhaul: Rebuilt the gymnasium (steel pilasters, 3D box trusses & high-bay LEDs, dual-monitor live scoring table with FMS router & status stack light, alliance driver stations with REV Driver Hub docks & LED bars, galvanized bleachers & stanchions) plus 1:1 80/20 T-slot A-Frame, AndyMark-style perimeter walls, ribbed trays, Flower hardware, and Hive hydraulic damper hubs with zero physics collider changes.", "• Blender 冠軍賽場場館與官方結構件精模重構：全新建構體育館鋼柱、3D 鋁桁架與工礦頂燈、雙屏計分台、紅藍操控台、鍍鋅鋼架看台、80/20 槽鋁中央 A-Frame、圍欄、模壓裝球盒、花筒五金件與 Hive 液壓阻尼轉軸，原有碰撞體零改動。", "• Rediseño en Blender del pabellón y estructuras 1:1: cerchas 3D, mesa de puntuación con doble monitor, estaciones de pilotos con LED, gradas metálicas, A-Frame 80/20, perímetro AndyMark, bandejas reforzadas, Flores y amortiguadores del Hive sin alterar colisionadores.", "• Blender製アリーナ＆1:1構造体刷新：3Dアルミトラス・高天井LED・2画面スコアテーブル・REV Driver Hub搭載ステーション・観客席・80/20 Aフレーム・外周フレーム・補強トレイ・Flower金具・Hiveダンパー軸を刷新（物理コライダー完全維持）。", "• Blender 챔피언십 경기장 및 1:1 구조물 리모델링: 3D 트러스·고천장 LED·듀얼 모니터 스코어 테이블·REV Driver Hub 거치대·관람석·80/20 A-프레임·외곽 프레임·강화 트레이·Flower 부품·Hive 댐퍼 축 전면 업그레이드(물리 콜라이더 무변경)." },
            ["cl_v122_2"] = new[] { "• URP 渲染画质升级与原生材质烘焙：修复赛场后处理配置并启用 ACES 色调映射、轻度 Bloom 与室内反射探针（Arena_ReflectionProbe），金属、铝型材与三台实车质感全面提升；所有精模材质统一烘焙为独立原生 URP/Lit 资产，消除首帧编译闪粉与独立包 Shader 裁剪风险。", "• URP Lighting Upgrade & Native Material Baking: Repaired BioBuzzVolumeProfile (ACES Tonemapping, subtle Bloom, Color Adjustments & Vignette) and added an indoor Arena_ReflectionProbe for authentic reflections across aluminum, chrome, and all three robots; baked all imported arena materials into standalone URP/Lit assets to eliminate shader glitches in standalone builds.", "• URP 渲染畫質升級與原生材質烘焙：修復後處理配置並啟用 ACES 色調映射、輕度 Bloom 與室內反射探針，全面提升金屬與三台實車質感；所有精模材質統一烘焙為原生 URP/Lit 資產確保獨立包穩定。", "• Mejora URP y horneado de materiales nativos: perfil de posprocesado reparado (ACES, Bloom y sonda de reflejos interior) con todos los materiales convertidos a URP/Lit nativos para compilaciones independientes estables.", "• URP描画強化＆ネイティブURP/Lit化：ACESトーンマップ・控えめなBloom・室内ReflectionProbeを導入して金属と3機体の質感を向上し、全インポート材質を独立URP/Litアセット化。", "• URP 렌더링 강화 및 네이티브 URP/Lit 베이크: ACES 톤매핑·은은한 Bloom·실내 ReflectionProbe를 적용하고 모든 임포트 머티리얼을 독립 URP/Lit 에셋으로 변환해 독립 빌드 안정성 확보." },

            ["cl_v121_1"] = new[] { "• 自动阶段自定义坐标系零点：支持左下角 PedroPathing (0..144\")、场地中心 (-72..+72\")、四角预设及任意自定义 X / Y / 轴向旋转角 θ°，支持一键「当前点设零」「起点归零（含朝向）」与 2D 赛场图 Shift + 点击直接落零点，画布实时绘制零点与 +X / +Y 坐标轴。", "• Custom Coordinate Origin in Auto Planner: Added SW PedroPathing (0..144\"), Field Center (-72..+72\"), corner presets, and arbitrary X / Y / rotation offset θ°, plus one-click Origin = Point, Zero At Start (with heading), Shift+Click map placement, and live +X / +Y axis gizmo on the 2D field.", "• 自動階段自訂座標系零點：支援左下角 PedroPathing、場地中心、四角預設與任意 X / Y / 軸向角 θ°，支援一鍵「當前點設零」「起點歸零（含朝向）」與 Shift + 點圖落零點，畫布即時顯示 +X / +Y 座標軸。", "• Origen de coordenadas personalizable en Auto: preajustes PedroPathing, Centro (-72..+72\"), esquinas y X / Y / ángulo θ° libres, botones Origen = Punto y Cero en inicio, Shift+Clic en el mapa y ejes +X / +Y en vivo.", "• 自動フェーズ座標原点のカスタマイズ対応：左下PedroPathing・中央(-72..+72\")・四隅プリセット、任意X/Y/回転角θ°、選択点/始点ゼロ化、Shift+クリック配置、2D画面の+X/+Y軸表示に対応。", "• 자율 주행 사용자 지정 좌표 원점: 좌하단 PedroPathing·중앙(-72..+72\")·모서리 프리셋 및 임의 X/Y/회전각 θ°, 선택점/시작점 영점화, Shift+클릭 지정 및 2D +X/+Y 축 표시 지원." },
            ["cl_v121_2"] = new[] { "• 坐标编辑、JSON 与 PedroPathing Java 全链路同步：切换或旋转零点后，路点 X / Y 输入框与导出的 PedroPathing PathBuilder Java 代码自动按当前坐标系换算并附带 Origin 注释头，旧版路线 JSON 保持完全兼容。", "• End-to-End Custom Frame Sync: Waypoint X / Y numeric inputs, saved JSON plans, and exported PedroPathing PathBuilder Java code automatically transform poses and headings into the active origin frame (with an Origin header comment) while staying backward-compatible with v1.2 JSON.", "• 座標編輯、JSON 與 PedroPathing Java 全鏈路同步：切換或旋轉零點後，路點 X / Y 輸入與匯出的 PedroPathing Java 程式碼自動換算並附帶 Origin 註解，完全相容舊版 JSON。", "• Sincronización total del marco: las entradas X / Y, los planes JSON y el código Java PedroPathing exportado convierten automáticamente posiciones y rumbos al origen activo (compatible con JSON v1.2).", "• 座標入力・JSON・PedroPathing Java出力を完全連動：選択した原点と軸回転に合わせてX/Y表示とJava出力のPose/角度を自動変換し、v1.2のJSONとも後方互換を維持。", "• 좌표 입력·JSON·PedroPathing Java 출력 완벽 연동: 선택한 원점과 축 회전에 맞춰 웨이포인트 X/Y와 Java 내보내기 Pose·각도를 자동 변환하며 v1.2 JSON과 호환 유지." },

            ["cl_v12_1"] = new[] { "• 红方双车自动阶段规划器与 PedroPathing 导出：新增 2D 贝塞尔可视化编辑器，支持红 1 / 红 2 双车协同、坐标与时间精确数值输入、途中与到位独立 3 态花铲控制、2D 双车冲突预警回放，以及 30s 自动演练与 2:30 完整正赛实测；支持一键复制/粘贴 JSON 路线并导出标准 PedroPathing PathBuilder Java 代码。", "• Dual-Robot Autonomous Planner & PedroPathing Export: Added a 2D Bezier planner for Red 1 & Red 2 with exact numeric inputs, independent 3-state scoop actions in transit and at waypoints, 2D collision timeline preview, 30s Auto Sandbox and 2:30 Full Match runs, clipboard JSON sharing, and one-click PedroPathing PathBuilder Java export.", "• 紅方雙車自動階段規劃器與 PedroPathing 匯出：新增 2D 貝塞爾視覺化編輯器，支援紅 1 / 紅 2 協同、精準數值輸入、獨立 3 態花鏟動作、2D 碰撞預警、30s 自動演練與 2:30 完整正賽，並可匯出 JSON 與 PedroPathing Java 程式碼。", "• Planificador Autónomo doble y exportación PedroPathing: editor Bézier 2D para Rojo 1 y Rojo 2 con entrada numérica exacta, control independiente de pala en 3 estados, vista previa de colisiones, pruebas de 30 s y partido completo 2:30, JSON y exportación Java PedroPathing.", "• 赤2台自動フェーズ計画＆PedroPathing出力：2Dベジェ編集、正確な数値入力、移動中・到達時の3状態スクープ制御、衝突予測プレビュー、30s自動テスト・2:30フルマッチ対応、JSON共有とPedroPathing Java出力を搭載。", "• 레드 2대 자율 주행 플래너 및 PedroPathing 내보내기: 2D 베지어 편집기, 정밀 수치 입력, 이동/도착 독립 3상태 스쿠프 제어, 충돌 미리보기, 30초 자율 테스트·2:30 풀 매치, JSON 공유 및 PedroPathing Java 내보내기 지원." },
            ["cl_v12_2"] = new[] { "• 三车花筒吸球与实机物理深度修复：重构三车花铲物理倾角与出口间隙，彻底解决花筒绿笼卡球与换车失效；修复 Ri3D 枪口自撞、倒计时飞轮预转、贴墙吐球防穿墙、G407 花筒误判，以及 30s 自动阶段计分严格对齐官方 Table 10-2（仅计出线/停靠/翻巢）。", "• 3-Robot Flower Scooping & PhysX Overhaul: Recalibrated scoop blade geometry and cage clearance across all three robots, fixed Ri3D muzzle self-collision, countdown flywheel arming, wall-safe eject, G407 Flower false positives, and aligned 30s Auto Sandbox scoring strictly with official Table 10-2 (Leave / Park / Hive Tips only).", "• 三車花筒吸球與實機物理修復：重校三車花鏟傾角與花筒間隙，解決綠籠卡球與換車失效；修復 Ri3D 槍口自撞、倒數飛輪預轉、貼牆吐球防穿牆與 30s 自動階段官方計分規則對齊。", "• Mejora física de recolección en Flores y puntuación Auto: recalibración de palas para los 3 robots, corrección de colisión interna en Ri3D, precarga de volantes en cuenta atrás y puntuación Auto 30 s alineada con la Tabla 10-2 oficial.", "• 全3機体Flower回収＆物理大改修：スクープ角度・クリアランス再校正、Ri3D銃口干渉・カウントダウン中フライホイール維持・壁貫通排出修正、さらに30s自動フェーズ得点を公式Table 10-2に厳密準拠。", "• 전 3기체 Flower 흡입 및 물리 대개선: 스쿠프 각도·간극 재보정, Ri3D 발사구 자가 충돌·카운트다운 플라이휠 유지·벽 관통 배출 수정, 30초 자율 점수를 공식 Table 10-2에 엄격 정렬." },
            ["cl_v12_3"] = new[] { "• 全库 35+ 项缺陷加固与 1 代蓝牌支持：修复贴墙停滞超时、原地转向死锁、数字框焦点冲突、倒计时暂停跳发车、退场冻结幽灵球、2v2 断线槽位清理与日语文本错字；为 VESPA 1 代预制体补齐红蓝可切换 19705 队号牌。", "• 35+ Stability Fixes & VESPA Gen-1 Alliance Plates: Fixed wall-stall timeout, in-place turn deadlocks, planner text-field focus glitches, countdown pause-resume, ghost balls on robot deactivation, 2v2 mid-match disconnect cleanup, and Japanese typos; added switchable Red/Blue 19705 plates to the VESPA Gen-1 prefab.", "• 全庫 35+ 項穩定性修復與 1 代藍牌支援：修復貼牆停滯、原地轉向死鎖、輸入框焦點衝突、倒數暫停恢復、退場幽靈球與 2v2 斷線清理；為 VESPA 1 代預製體補齊紅藍可切換隊號牌。", "• Más de 35 correcciones de estabilidad y placas Gen-1: solucionados bloqueos junto a muros, foco de campos numéricos, pausa en cuenta atrás, desconexiones 2v2 y placas Rojo/Azul intercambiables en VESPA Gen-1.", "• 35件以上の安定性修正＆Gen-1青プレート対応：壁沿い停止・その場旋回・入力欄フォーカス・カウントダウン一時停止・2v2途中切断処理を修正し、VESPA Gen-1プレハブに赤青切替19705プレートを追加。", "• 35건 이상 안정성 수정 및 Gen-1 블루 번호판 지원: 벽 정체·제자리 회전·입력창 포커스·카운트다운 일시정지·2v2 중도 이탈 정리 수정 및 VESPA Gen-1 프리팹 적/청 번호판 전환 추가." },

            ["cl_v111_1"] = new[] { "• VESPA 1 / 2 分车型默认 PS5 键位 1:1 对齐实车程序：改为按车型独立存储 PS5 键位配置——VESPA Gen-1 对齐 VespaGoBildaTeleOp（L2 吸球、R2 发射、L1 吐球、十字上下花铲、十字左右 ±50 RPM、× 开关自瞄、Create 切换无头/有头、L3 重置定位）；VESPA 2 TORNADO 对齐 V3.00 比赛版（L2 吸球、R2 发射、L1 吐球且发射中不打断、□ 按住 Auto-Face、R1 静止防误触重置定位，默认不绑定手动 RPM/自瞄/有头切换与慢速键）。", "• Per-Robot Real-Code PS5 Default Keybinds (VESPA 1 vs VESPA 2): PS5 bindings are now stored per robot — VESPA Gen-1 mirrors VespaGoBildaTeleOp (L2/R2/L1, D-Pad Scoop & ±50 RPM, × Auto-Aim, Create Drive Mode, L3 Reset), while VESPA 2 TORNADO mirrors V3.00 match TeleOp (L2/R2, L1 Outtake guarded during R2 fire, Hold □ Auto-Face, R1 idle-guarded Pose Reset; no default manual RPM/Aim/Drive-Mode/Slow binds).", "• VESPA 1 / 2 分車型預設 PS5 鍵位 1:1 對齊實車程式：改為按車型獨立儲存 PS5 鍵位——VESPA Gen-1 對齊 VespaGoBildaTeleOp（L3 重置、× 自瞄、←/→ ±50 RPM、Create 切模式）；VESPA 2 TORNADO 對齊 V3.00 比賽版（□ 按住 Auto-Face、R1 靜止防誤觸重置、L1 發射中不打斷）。", "• Controles PS5 por robot (VESPA 1 vs VESPA 2): perfiles independientes fieles al código real — Gen-1 mantiene L3/×/←→/Create y Gen-2 V3.00 usa □ Auto-Face, R1 reinicio en reposo y L1 sin interrumpir R2.", "• VESPA 1 / 2 機種別デフォルトPS5キー配置を実車プログラムに1:1準拠：機種ごとに独立保存し、Gen-1はL3・×・←→・Create、Gen-2 V3.00は□ Auto-Face・R1停止時リセット・R2発射中のL1誤作動防止を再現。", "• VESPA 1 / 2 기체별 기본 PS5 키 설정 실차 1:1 정렬: 기체별 독립 저장 적용 — Gen-1은 L3·×·←→·Create, Gen-2 V3.00은 □ Auto-Face·R1 정지 시 리셋·R2 발사 중 L1 차단 구현." },
            ["cl_v111_2"] = new[] { "• 按键设置界面升级：新增「自动朝向 Auto-Face」可自定义键位行（支持 PS5 与键盘改键），按键设置标题实时标示当前所选车型，且切入 VESPA 2 自动恢复无头 + 自瞄常开。", "• Keybinds UI Upgrade: Added customizable Auto-Face row (PS5 & Keyboard), live active-robot profile header in Settings → Keybinds, and automatic Field-Centric + Auto-Aim restoration when switching into VESPA 2.", "• 按鍵設定介面升級：新增「自動朝向 Auto-Face」自訂列，標題即時顯示目前車型，切入 VESPA 2 自動恢復無頭＋自瞄常開。", "• Interfaz de controles mejorada: añadida fila reasignable Auto-Face, título con el robot activo y restauración automática de modo campo + auto-apuntado en VESPA 2.", "• キー設定UI強化：Auto-Faceのカスタム割当行を追加し選択中ロボット名を表示、VESPA 2切替時に無頭・自動照準ONを自動復帰。", "• 키 설정 UI 개선: Auto-Face 사용자 지정 행 추가, 선택 기체 프로필 표시 및 VESPA 2 전환 시 필드 기준+자동 조준 자동 복원." },

            ["cl_v11_1"] = new[] { "• Team 19705 三款实车齐发 & 材质细节精校：新增 VESPA Gen-2「TORNADO」（三飞轮、Axon 可调挡板、±260° 连续炮台、V3.00 距离联动 RPM + 0.15 s 开门延时与按住 □ Auto-Face）与 Ri3D（72h 桦木板、固定 60° 双飞轮与拉绳花铲）；精细区分碳板/桦木/PLA/REV Hub 材质，全车麦轮与飞轮物理联动，三车统一原版 19705 运动队号字体，圣诞彩蛋留作 v1.0 限定。", "• Three Playable Team 19705 Robots & Material Polish: Added VESPA Gen-2 \"TORNADO\" (triple flywheels, Axon adjustable hood, ±260° turret, V3.00 distance-LUT RPM, 0.15 s gate delay & Hold-Square Auto-Face) and Ri3D (72h birch plywood, fixed 60° dual flywheels & string ramp); separated carbon/birch/PLA/REV Hub materials, articulated wheels & flywheels, unified authentic Varsity 19705 team plates, and retired seasonal Christmas decor as v1.0-exclusive.", "• Team 19705 三款實車齊發 & 材質細節精校：新增 VESPA Gen-2「TORNADO」（三飛輪、可調擋板、±260° 連續砲台、V3.00 曲線與 Auto-Face）與 Ri3D（72h 樺木板、固定 60° 雙飛輪）；精細區分碳板/樺木/PLA/Hub 材質，全車麥輪飛輪聯動並統一原版 19705 字體。", "• Tres robots Team 19705 y materiales detallados: añadidos VESPA Gen-2 \"TORNADO\" (triple volante, deflector ajustable, torreta ±260°, curva V3.00 y Auto-Face) y Ri3D (madera 72h, 60° fijo); ruedas y volantes articulados y placas 19705 unificadas.", "• Team 19705実機3種勢揃い＆質感刷新：VESPA Gen-2「TORNADO」（3連フライホイール・可変フード・±260°タレット・V3.00曲線・Auto-Face）とRi3D（72h樺合板・固定60°）を追加。カーボン/合板/PLA/Hub質感を分離し全車メカナム・フライホイール連動と19705公式書体を統一。", "• Team 19705 실전 기체 3종 완성 및 재질 개선: VESPA Gen-2 'TORNADO'(트리플 플라이휠·가변 후드·±260° 터릿·V3.00 곡선·Auto-Face) 및 Ri3D(72h 자작나무·고정 60°) 추가, 전 기체 메카넘/플라이휠 연동 및 정품 19705 폰트 통일." },
            ["cl_v11_2"] = new[] { "• 三车弹道重算、大球惯性甩脱 & 麦轮移速校准：对齐 PhysX 空气阻尼重算三车弹道（Gen-2 压低顶点 ~60 cm 实测零误差入箱，Ri3D 精准覆盖红方 1.20–1.75 m 连续命中甜区）；卡在吸球口的大球 Nectar 松开 L2 后支持倒车/急刹/甩头惯性甩脱；重算斜向与边走边转麦轮移速。", "• 3-Robot Ballistic Recalibration, Nectar Shake-Off & Mecanum Fix: Matched PhysX linear drag across all 3 robots (slashing Gen-2 apex by ~60 cm with 0.000 m hit accuracy; tuning Ri3D to a continuous 1.20–1.75 m sweet spot); jammed Nectar can now be shaken/backed off naturally when releasing L2; fixed diagonal/turning Mecanum speed.", "• 三車彈道重算、大球慣性甩脫 & 麥輪移速校準：對齊 PhysX 阻尼重算三車彈道（Gen-2 壓低頂點 ~60 cm，Ri3D 覆蓋 1.20–1.75 m 連續甜區）；卡口大球鬆開 L2 後可倒車/甩車甩脫。", "• Balística recalibrada, liberación de Nectar y cinemática Mecanum: arcos PhysX calibrados para los 3 robots (Gen-2 ~60 cm más bajo, Ri3D ventana continua 1.20–1.75 m); Nectar atascado se suelta al soltar L2 y sacudir/retroceder.", "• 3機体弾道再計算・Nectar振り落とし・メカナム速度補正：PhysX空気抵抗を厳密反映（Gen-2頂点約60cm低減、Ri3D 1.20–1.75m連続命中）；詰まったNectarはL2離脱後のバックや振り回しで自然排出可能に。", "• 3기체 탄도 재계산·Nectar 털어내기·메카넘 속도 보정: PhysX 공기저항 정밀 반영(Gen-2 탄도 고점 약 60cm 하향, Ri3D 1.20–1.75m 연속 명중), 낀 Nectar는 L2 해제 후 후진/흔들기로 자연 탈출." },
            ["cl_v11_3"] = new[] { "• 官方 G407 非常规持球判罚 & 3.0 s 瞬时宽限：车顶/车内卡球、卡口 Nectar 及车角贴紧两条围栏（≤ 4.5 cm）围成封闭三角形圈球均计入总控球数，统一对齐官方手册 3.0 s 瞬时口头警告宽限期与每 3.0 s 追罚；移除顶部遮挡视野的警告弹窗（保留底栏红闪与黄红牌角标）并同步联机。", "• Official Unconventional G407 Control & 3.0 s Momentary Grace: Balls riding on roof/inside chassis, jammed Nectar, and balls sealed tight (<= 4.5 cm) inside a corner triangle count toward G407 with the official 3.0 s MOMENTARY warning window; removed the top-center popup banner for unobstructed arena sightlines (keeping bottom scoreboard flashes & card badges) with zero-overhead LAN sync.", "• 官方 G407 非常規持球判罰 & 3.0 s 瞬時寬限：車頂/車內卡球、卡口 Nectar 及貼緊雙圍欄（≤ 4.5 cm）角落封口圈球均計入控球數，對齊官方 3.0 s 寬限；移除頂部擋視野彈窗並同步連線。", "• Control no convencional G407 y margen oficial de 3.0 s: cuenta balones sobre/dentro del chasis, Nectar atascado y encerrados en esquinas (<= 4.5 cm) con ventana oficial MOMENTARY de 3.0 s; se eliminó el banner superior intrusivo.", "• 公式G407変則保持判定＆3.0秒猶予：車体上/内部・詰まりNectar・両壁≤4.5cmのコーナー囲い込みを合算し公式MOMENTARY 3.0秒猶予に統一。視界を遮る上部バナーを廃止しLAN同期。", "• 공식 G407 비정규 보유 판정 및 3.0초 유예: 차체 위/내부·낀 Nectar·양 벽 ≤4.5cm 코너 가두기를 합산하며 공식 3.0초 MOMENTARY 유예 적용, 시야를 가리던 상단 팝업 제거 및 LAN 동기화." },
            ["cl_v11_4"] = new[] { "• 多分辨率显示、开屏选语 & 全界面手柄通测：新增开屏 6 国语言欢迎页、全屏/全屏窗口/窗口三种显示模式与多分辨率下拉栏；全 11 套界面与下拉菜单手柄导航全面打通，并修复新车满 4 球传感器、联机 2v2 槽位设置等 9 项缺陷。", "• Multi-Resolution Display, Language Splash & Full Gamepad UI: Added first-launch 6-language splash, Fullscreen / Borderless / Windowed display modes with multi-resolution selector, full PS5 navigation across all 11 screens & dropdowns, and fixed 9 gameplay/LAN bugs including Gen-2/Ri3D full-hopper sensors.", "• 多解析度顯示、開屏選語 & 全介面手把通測：新增開屏 6 國語言歡迎頁、三種顯示模式與解析度下拉選單；打通全部 11 套介面手把導覽並修復 9 項缺陷。", "• Multirresolución, pantalla de idioma y navegación total con mando: modos Pantalla completa / Sin bordes / Ventana, bienvenida de 6 idiomas, soporte DualSense en las 11 pantallas y 9 correcciones.", "• マルチ解像度・初回言語選択＆全11画面コントローラー対応：フルスクリーン/ボーダレス/ウィンドウ切替、初回6言語選択、全11画面＆ドロップダウンのPS5操作対応、および9件の不具合修正。", "• 다중 해상도·초기 언어 선택 및 전 11화면 패드 지원: 전체/테두리 없는 창/창 모드 및 해상도 선택, 초기 6개 언어 화면, 모든 메뉴/드롭다운 PS5 조작 및 9건의 버그 수정." },

            ["cl_v10_1"] = new[] { "• Team 19705 WXYZ 红黑专属 UI 皮肤：全面重绘主菜单、赛前设置、暂停结算与联机大厅为炭黑 + 绯红战队主题（保留官方 FTC 蓝方阵营与计分栏原色）。", "• Team 19705 WXYZ Crimson & Obsidian UI Theme: Restyled menus, setup, settings, pause/summary, and LAN lobby into Team 19705 red-and-black while preserving official FTC Blue alliance colors.", "• Team 19705 WXYZ 紅黑專屬 UI 主題：全面升級炭黑＋緋紅戰隊視覺，同時保留官方 FTC 藍方陣營辨識色。", "• Tema visual Rojo y Negro Team 19705 WXYZ: interfaz rediseñada en rojo carmesí y negro obsidiana manteniendo el azul oficial FTC.", "• Team 19705 WXYZ レッド＆ブラックUIテーマ：全メニューをチームカラーの紅黒デザインへ刷新（青陣営の公式カラーは維持）。", "• Team 19705 WXYZ 레드 & 블랙 UI 테마: 전체 메뉴를 팀 컬러인 레드/블랙으로 개편(공식 FTC 블루 진영 색상 유지)." },
            ["cl_v10_2"] = new[] { "• 圣诞节限定彩蛋（12.24–12.26 自动开启 / F12 随时切换）：新增赛场四角圣诞树与礼盒、围栏外沿呼吸彩灯、计分台显示器圣诞帽、场馆柔和飘雪、蜂巢翻转《Jingle Bells》铃铛声，以及 2026.12.25 首发日限定庆祝礼花与纪念欢迎卡。", "• Christmas Seasonal Easter Eggs (Dec 24–26 auto-on / F12 toggle): Added 4 corner Christmas trees & gifts, twinkling perimeter fairy lights, scoring-monitor Santa hats, gentle stadium snowfall, Hive-tip Jingle Bells chime, and an exclusive 2026-12-25 launch-day fireworks & welcome celebration.", "• 聖誕節限定彩蛋（12.24–12.26 自動開啟 / F12 切換）：新增四角聖誕樹、圍欄彩燈、螢幕聖誕帽、場館飄雪、翻巢鈴鐺音效及 2026.12.25 首發限定禮花與歡迎賀卡。", "• Sorpresas de Navidad (24–26 dic / tecla F12): árboles navideños, luces, gorros en los monitores, nieve, campanillas al volcar el Hive y celebración exclusiva del 25/12/2026.", "• クリスマス限定イースターエッグ（12/24–26自動・F12切替）：会場のクリスマスツリー、イルミネーション、モニターのサンタ帽、雪、Hive反転ジングルベル、2026年12月25日限定の記念花火＆ウェルカム演出。", "• 크리스마스 시즌 이스터에그(12/24–26 자동·F12 전환): 크리스마스트리, 페어리 라이트, 모니터 산타 모자, 눈 효과, Hive 징글벨, 2026.12.25 출시일 한정 폭죽·환영 카드." },
            ["cl_v10_3"] = new[] { "• v1.0 正式版发布与独立包加固：修复独立 Windows 构建裁剪 Unlit Shader 导致联机加入无响应的问题，全工程 0 报错 0 警告编译通过并正式发布首个公开独立版本。", "• v1.0 Official Release & Standalone Hardening: Fixed stripped Unlit shader crash on LAN join in standalone Windows builds; zero-error, zero-warning public v1.0 release.", "• v1.0 正式版發佈與獨立包加固：修正獨立 Windows 建置裁剪 Unlit Shader 導致無法入房的問題，0 錯誤 0 警告正式發佈。", "• Lanzamiento oficial v1.0: corregido el fallo de shaders en compilaciones independientes de Windows; primera versión pública estable.", "• v1.0 正式リリース：スタンドアロンビルドでのShader除外クラッシュを修正し、0エラー・0警告で初の公式公開リリース。", "• v1.0 정식 출시: 독립 Windows 빌드 셰이더 크래시 수정, 오류·경고 0건으로 첫 공개 정식 버전 출시." },
            ["cl_v033_1"] = new[] { "• 局域网最高 2v2 红蓝对抗：支持 1 房主 + 最多 3 客机，进房后可自由点选红 1 / 红 2 / 蓝 1 / 蓝 2 任意空位，红蓝两边都有人才能开赛（1v1 / 2v1 / 1v2 / 2v2）；每台车独立出生点与 4 颗预装球，车顶悬浮标记自己的车，G407 按车独立计时，停靠每车 +5。", "• LAN Up-to-2v2 Red vs Blue PK: 1 host + up to 3 clients pick any open Red 1 / Red 2 / Blue 1 / Blue 2 slot; matches start only when both alliances have a driver (1v1 / 2v1 / 1v2 / 2v2). Each robot has its own spawn and 4 preloaded Pollen, a beacon marks your own robot, G407 is tracked per robot, and each parked robot scores +5.", "• 區網最高 2v2 紅藍對抗：1 房主 + 最多 3 客機，可自由點選紅 1 / 紅 2 / 藍 1 / 藍 2 任意空位，紅藍兩邊皆有人才能開賽；每台車獨立出生點與 4 顆預裝球，車頂浮標標示自己的車。", "• PK LAN hasta 2v2: 1 anfitrión + hasta 3 clientes eligen cualquier puesto libre Rojo 1/2 o Azul 1/2; la partida solo empieza con pilotos en ambas alianzas. Cada robot tiene su salida y 4 Pollen precargados.", "• LAN最大2v2紅青対戦：ホスト1人＋最大3クライアントが赤1/赤2/青1/青2の空き枠を自由に選択、両陣営に1人以上で開始可能。各ロボットに個別スタート位置と4個のプリロード、自機上にマーカー表示。", "• LAN 최대 2v2 레드 vs 블루: 호스트 1명 + 최대 3명이 레드 1/2 · 블루 1/2 빈 슬롯을 자유롭게 선택, 양 진영에 1명 이상일 때만 시작. 로봇별 시작 위치와 프리로드 4개, 내 로봇 위 마커 표시." },
            ["cl_v033_2"] = new[] { "• 联机卡顿大修：客机逐帧平滑插值 + 速度外推，关闭副本刚体插值与碰撞体，赛中停止组播广播，快照锁定 50 Hz 物理帧并改为差量同步（2v2 平均约 335 字节/帧），收包零 GC。", "• LAN Stutter Overhaul: per-frame client interpolation with velocity extrapolation, disabled replica rigidbody interpolation & colliders, silenced in-match multicast/broadcast, 50 Hz physics-locked delta snapshots (~335 B/frame in 2v2), and zero-GC receive buffers.", "• 連線卡頓大修：客機逐幀插值 + 速度外推、比賽中停止廣播、50 Hz 差量快照（2v2 約 335 位元組/幀）。", "• Corrección de tirones LAN: interpolación por fotograma con extrapolación, sin difusión durante la partida y snapshots delta a 50 Hz (~335 B en 2v2).", "• LAN遅延の大幅改善：フレーム毎の補間と速度外挿、試合中のブロードキャスト停止、50 Hz差分スナップショット（2v2で約335 B）。", "• LAN 끊김 대폭 개선: 프레임별 보간 + 속도 외삽, 경기 중 브로드캐스트 중지, 50 Hz 델타 스냅샷(2v2 약 335 B)." },
            ["cl_v033_3"] = new[] { "• 转向提速与大厅排版修复：按实车麦轮几何将最大原地转速由 285°/s 提至 370°/s（角加/减速 42 / 50 rad/s²）；修复联机大厅「开始比赛」按钮右侧溢出错位。", "• Faster Turning & Lobby Layout Fix: raised max spin rate from 285°/s to 370°/s (42 / 50 rad/s² angular accel/decel) per real Mecanum geometry, and fixed the LAN lobby Start button overflow.", "• 轉向提速與大廳排版修正：最大原地轉速由 285°/s 提升至 370°/s，並修正連線大廳開始按鈕溢出。", "• Giro más rápido y corrección del lobby: giro máximo de 285°/s a 370°/s y botón Iniciar del lobby LAN corregido.", "• 旋回速度向上とロビー修正：最大旋回速度を285°/sから370°/sへ、LANロビーの開始ボタンのはみ出しを修正。", "• 회전 속도 향상 및 로비 레이아웃 수정: 최대 제자리 회전 285°/s → 370°/s, LAN 로비 시작 버튼 넘침 수정." },
            ["cl_v032_1"] = new[] { "• 设置页 MoSim 风格语言下拉栏：移除主菜单顶部点击切语言按钮，将「设置 → 画面音效 → 界面语言」升级为点击展开的 6 国语言下拉选择菜单（带 ✓ 选中标记，支持鼠标点选与 PS5 手柄上下选择）。", "• MoSim-Style Settings Language Dropdown: Removed the Main Menu quick button and upgraded Settings → Display → Language into a clickable 6-language dropdown popup (with active checkmark and full mouse / PS5 nav).", "• 設定頁 MoSim 風格語言下拉欄：移除主選單頂部切語言按鈕，改為「設定 → 畫面音效」內的點擊展開 6 國語言下拉選單（支援滑鼠與 PS5 手把選擇）。", "• Menú desplegable de idioma en Ajustes: se eliminó el botón del menú principal y se añadió un desplegable estilo MoSim para los 6 idiomas.", "• 設定ページのドロップダウン言語選択：メインメニュー上部ボタンを廃止し、設定→表示・言語内にクリック式の6言語ドロップダウンを実装。", "• 설정 내 MoSim 스타일 언어 드롭다운: 메인 메뉴 상단 버튼을 제거하고 설정 → 화면·언어에 클릭 선택형 6개 언어 드롭다운 메뉴를 적용." },
            ["cl_v032_2"] = new[] { "• 中央 A 字架地面实场还原：依据官方组装图 8.13 节说明（Under Tile Strips 实赛压在地垫下方），移除原先露在地垫表面的两条横条，只保留两侧真实 FrameFootBar。", "• Authentic A-Frame Floor Surface: Per Assembly Guide Section 8.13 (Under Tile Strips sit beneath the foam tiles), removed both visible on-mat strips while keeping both authentic FrameFootBar rails.", "• 中央 A 字架地面實場還原：依官方組裝圖 8.13 節移除露在地墊表面的兩條 UnderTileStrip 橫條，僅保留兩側真實 FrameFootBar。", "• Base real del marco A-Frame: se retiraron las dos tiras superficiales UnderTileStrip según la guía oficial 8.13.", "• 中央Aフレーム床面の実場再現：公式手順8.13に従いマット表面のUnderTileStrip2本を撤去し正規FrameFootBarのみ保持。", "• 중앙 A-프레임 바닥 실전 고증: 공식 조립 가이드 8.13에 따라 매트 위 UnderTileStrip 2개를 제거하고 정품 FrameFootBar만 유지." },
            ["cl_v032_3"] = new[] { "• 主菜单品牌标识通用化：左上角水印简化为 FTC BIOBUZZ · TEAM 19705（移除 VESPA 字样），为后续扩展多款参赛车型预留空间。", "• Multi-Robot Ready Watermark: Simplified the top-left Main Menu badge to FTC BIOBUZZ · TEAM 19705 (removing VESPA) in preparation for future robot additions.", "• 主選單品牌標識通用化：左上角浮水印簡化為 FTC BIOBUZZ · TEAM 19705，為後續加入更多車型預留空間。", "• Marca principal preparada para múltiples robots: simplificada a FTC BIOBUZZ · TEAM 19705.", "• マルチロボット対応の左上ロゴ整理：FTC BIOBUZZ · TEAM 19705へ簡素化し今後の機体追加に備え。", "• 멀티 로봇 대비 메인 로고 정리: 추후 다양한 로봇 추가를 위해 좌상단 배지를 FTC BIOBUZZ · TEAM 19705로 간소화." },

            ["cl_v031_1"] = new[] { "• 6 国语言全界面热切换（i18n）：新增 BioBuzzLocalization 零依赖多语言词典，支持 简体中文 / English / 繁體中文 / Español / 日本語 / 한국어 即时切换（首次启动自动匹配系统语言并持久化保存）。", "• 6-Language Live Localization (i18n): Added zero-dependency BioBuzzLocalization supporting Simplified Chinese, English, Traditional Chinese, Spanish, Japanese, and Korean with first-launch OS auto-detection and persistence.", "• 6 國語言全介面熱切換（i18n）：新增 BioBuzzLocalization 詞典，支援 6 國語言即時切換（首次啟動自動匹配系統語言）。", "• Localización en vivo en 6 idiomas: chino simplificado/tradicional, inglés, español, japonés y coreano con detección automática del sistema.", "• 6言語リアルタイム切替（i18n）：中国語(簡/繁)・英語・スペイン語・日本語・韓国語を即時切替（初回OS自動検出・保存対応）。", "• 6개 언어 실시간 전환(i18n): 중국어(간/번)·영어·스페인어·일본어·한국어 즉시 전환 및 OS 언어 자동 감지 지원." },
            ["cl_v031_2"] = new[] { "• 韩文动态字体回退与全文案覆盖：新增 MalgunDynamicOS（Malgun Gothic）回退字体确保韩文谚文零缺字；主菜单、赛前设置、局内计分栏、G407 裁判提示、局域网大厅、结算页、键位表与历代日志全量本地化。", "• Korean Hangul Fallback & Full Text Coverage: Added MalgunDynamicOS (Malgun Gothic) fallback font for crisp Korean rendering; localized every screen, live scoreboard, G407 referee alert, LAN lobby status, keybinds, and changelog.", "• 韓文動態字體回退與全文案覆蓋：新增 MalgunDynamicOS 回退字體確保韓文零缺字，所有選單、裁判提示、區網狀態與更新日誌全量本地化。", "• Fuente de respaldo coreana y cobertura total: MalgunDynamicOS para hangul nítido; todos los menús, marcador, alertas G407, sala LAN y registros traducidos.", "• 韓国語フォールバックフォント＆全画面対応：MalgunDynamicOS追加でハングル欠字ゼロ、全UI・G407警告・LANロビー・履歴を完全多言語化。", "• 한글 폴백 폰트 및 전체 텍스트 번역: MalgunDynamicOS 추가로 깨짐 없는 한글 출력, 모든 메뉴·G407 심판 알림·LAN 로비·기록 완벽 지원." },
            ["cl_v031_3"] = new[] { "• 完整中英双语开源文档：GitHub 仓库同步上线完整简体中文与英文版 README / CHANGELOG，支持顶部一键切换阅读。", "• Full Bilingual GitHub Docs: Published complete Simplified Chinese and English README and CHANGELOG docs with top-level language switcher.", "• 完整中英雙語開源文件：GitHub 倉庫同步上線完整中英文版 README 與 CHANGELOG。", "• Documentación bilingüe completa: README y CHANGELOG en chino simplificado e inglés en GitHub.", "• 完全バイリンガル文書：GitHubリポジトリに中国語・英語の完全版README / CHANGELOGを整備。", "• 완전한 중문/영문 문서: GitHub 저장소에 중국어 및 영어 README / CHANGELOG 완비." },

            ["cl_v03_1"] = new[] { "• 局域网 1v1 红蓝对抗 PK（类 MC 自动搜房 · 免服务器）：60 Hz 主从权威 UDP 联机（632 字节同步双车、双 Hive 与 56 球），采用 Multicast + 多网卡子网广播 + 主动搜房自动列出同网房间（支持 PS5 一键加入），保留手动 IP / 127.0.0.1 直连兜底。", "• Serverless LAN 1v1 Red vs Blue PK: 60 Hz host-authoritative UDP engine (~632 B world snapshots for 2 robots, 2 Hives & 56 balls) with Minecraft-style auto room discovery (Multicast + Broadcast + Query) and manual IP / 127.0.0.1 fallback.", "• 區網 1v1 紅藍對抗 PK（類 MC 自動搜房 · 免伺服器）：60 Hz 主從權威 UDP 連線（632 位元組同步雙車、雙 Hive 與 56 球），採用 Multicast + 多網卡子網廣播自動列出同網房間，保留手動 IP 直連兜底。", "• LAN 1v1 Rojo vs Azul sin servidor: motor UDP autoritativo a 60 Hz (2 robots, 2 Hives y 56 bolas) con búsqueda automática tipo Minecraft (Multicast + Broadcast) e IP manual.", "• サーバーレスLAN 1v1対戦：60 Hz権威UDP同期（2台・2 Hive・56球）＋Minecraft風自動ルーム検索＆手動IP直結に対応。", "• 무서버 LAN 1v1 레드 vs 블루 PK: 60 Hz 호스트 권위 UDP 동기화(로봇 2대, Hive 2개, 공 56개) 및 마인크래프트식 자동 방 검색, 수동 IP 직결 지원." },
            ["cl_v03_2"] = new[] { "• 蓝方 VESPA 实车与联盟号牌：保留 100% 原版 Team 19705 红铝车身，仅将左右两侧插槽队号牌换装为联盟蓝底白字 19705；对称预装蓝方 4 球、瞄准 BlueHive，客机自动切换蓝方驾驶台与蓝侧跟车视角。", "• Authentic Blue Alliance Sign Plates: Keeps Team 19705's original red-and-aluminum VESPA chassis while swapping only the slide-in side sign plates to FTC Blue 19705, with mirrored Blue spawn, 4 preloaded Pollen, and Blue Driver Station view.", "• 藍方 VESPA 實車與聯盟號牌：保留 100% 原版 Team 19705 紅鋁車身，僅將左右兩側插槽隊號牌換裝為聯盟藍底白字 19705；對稱預裝藍方 4 球並切換藍方駕駛台視角。", "• Placas azules 19705 auténticas: conserva el chasis rojo original de Team 19705 cambiando solo las placas laterales a azul 19705, con vista de piloto azul.", "• ブルー側19705プレート再現：本来の赤アルミ車体を維持したまま側面プレートのみブルー19705仕様へ換装、青ドライバー視点に対応。", "• 블루 얼라이언스 19705 팀 번호판: 원본 레드 섀시는 유지하고 측면 슬라이드 번호판만 블루 19705로 교체, 블루 드라이버 시점 자동 전환." },
            ["cl_v03_3"] = new[] { "• 官方 FTC 赛场原声 & 双向 G407 红牌判负：接入官方 3-2-1 语音倒计时、TeleOp 三声电铃、30 秒 Endgame 长汽笛与 0:00 终场蜂鸣器；红蓝双向独立执行 G407 判罚，2:00 PK 中任意一方两黄变红立即 DQ 判负！", "• Official FTC Arena Audio & Dual G407 DQ: Integrated official 3-2-1 countdown, TeleOp 3-bell start, 0:30 Endgame whistle, and match-end buzzer; dual Red/Blue G407 referees trigger instant Red Card DQ loss on a second Yellow Card.", "• 官方 FTC 賽場原聲 & 雙向 G407 紅牌判負：接入官方 3-2-1 語音倒數、TeleOp 三聲電鈴、Endgame 汽笛與終場蜂鳴器；紅藍雙向執行 G407 判罰，2:00 PK 兩黃變紅立即 DQ 判負！", "• Audio oficial FTC y DQ bilateral G407: cuenta atrás 3-2-1, triple campana TeleOp, silbato Endgame y bocina final; árbitro G407 doble con derrota inmediata por tarjeta roja.", "• 公式FTC会場サウンド＆双方G407退場ルール：公式3-2-1音声・TeleOp3連ベル・Endgame汽笛・終了ブザーを搭載し、2:00対戦ではイエロー2枚で即DQ敗北。", "• 공식 FTC 경기장 사운드 & 양방향 G407 실격: 공식 3-2-1 음성, TeleOp 3연종, 엔드게임 호각, 종료 부저 적용 및 2:00 PK 경고 누적 즉시 DQ 패배 구현." },
            ["cl_v03_4"] = new[] { "• 6 国语言即时切换 & 队长署名升级：支持 简体中文 / English / 繁體中文 / Español / 日本語 / 한국어 热切换（含韩文 Malgun Gothic 动态回退字体）；Credits 升级为 Team 19705 WXYZ 队长及 Gemini 4 Neon 致谢。", "• 6-Language Localization & Captain Credits: Instant live switching across Simplified Chinese, English, Traditional Chinese, Spanish, Japanese, and Korean (with Malgun Gothic Hangul fallback); Credits updated for Team 19705 WXYZ Captain & Gemini 4 Neon.", "• 6 國語言即時切換 & 隊長署名升級：支援 簡體中文 / English / 繁體中文 / Español / 日本語 / 한국어 熱切換（含韓文動態字體回退）；Credits 升級為 Team 19705 WXYZ 隊長與 Gemini 4 Neon 致謝。", "• 6 idiomas en vivo y créditos de Capitán: cambio instantáneo entre chino simplificado/tradicional, inglés, español, japonés y coreano; créditos actualizados al Capitán de Team 19705 WXYZ y Gemini 4 Neon.", "• 6言語リアルタイム切替＆キャプテン表記：中国語(簡/繁)・英語・スペイン語・日本語・韓国語の即時切替に対応し、Team 19705 WXYZキャプテン表記へ更新。", "• 6개 언어 실시간 전환 및 주장 표기: 중국어(간/번)·영어·스페인어·일본어·한국어(맑은 고딕 폴백 폰트 포함) 실시간 전환 및 Team 19705 WXYZ 주장 크레딧 업데이트." },

            ["cl_v022_1"] = new[] { "• 中央 A-Frame 与红蓝 Hive 1:1 官方尺寸重构：按竞赛手册 9.6 节重建 49.46×38.95 in 外扩四脚支架（转轴高 43.95 in）与 20.0×14.0×11.625 in 宽五边形 Hive Cell（背对背 18.8 in），底排真实平铺 7 颗 Pollen。", "• 1:1 Official Center A-Frame & Hives: Rebuilt the 49.46×38.95 in splayed A-Frame (43.95 in pivot) and 20.0×14.0×11.625 in pentagonal Hive Cells (18.8 in gap, 7 Pollen across floor).", "• 中央 A-Frame 與紅藍 Hive 1:1 官方尺寸重構：重建 49.46×38.95 in 四腳外擴支架（轉軸高 43.95 in）與 20.0×14.0×11.625 in 寬五邊形 Hive Cell，底排平鋪 7 顆 Pollen。", "• Reconstrucción 1:1 del A-Frame y Hives oficiales: estructura 49.46×38.95 in (eje a 43.95 in) y celdas pentagonales 20.0×14.0×11.625 in con 7 Pollen por fila.", "• 中央Aフレーム＆Hiveを公式1:1寸法で再構築：49.46×38.95 in架台（軸高43.95 in）と20.0×14.0×11.625 in五角形セル（底面7球幅）。", "• 중앙 A-Frame 및 Hive 1:1 공식 규격 재구축: 49.46×38.95 in 프레임(축 높이 43.95 in) 및 20.0×14.0×11.625 in 오각형 셀(바닥 7구 폭)." },
            ["cl_v022_2"] = new[] { "• 齐平五边形透明背板：新增 PentagonalBackSkin 专属五边形网格与凸包碰撞体，彻底消除旧矩形背板顶角探出斜屋顶边框的问题。", "• Flush Pentagonal Back Skin: Added custom PentagonalBackSkin mesh and convex collider eliminating protruding top corners.", "• 齊平五邊形透明背板：新增 PentagonalBackSkin 專屬五邊形網格與凸包碰撞體，消除舊矩形背板頂角探出問題。", "• Panel trasero pentagonal a ras: nueva malla PentagonalBackSkin sin esquinas sobresalientes.", "• ぴったり収まる五角形背面パネル：専用メッシュで屋根枠からのはみ出しを解消。", "• 오각형 밀착 후면 패널: 전용 메시 및 콜라이더로 돌출 모서리 완전 제거." },
            ["cl_v022_3"] = new[] { "• 1:1 尺寸物理力臂重标定：重校双稳态保持力矩（0.474 N·m）与液压阻尼（0.11），实测 7P、3N+2P 及「7+1 贴背墙鞍位」稳固不翻，8P 前铺底与 3N+3P 干脆倾翻计 +20。", "• Recalibrated 1:1 Torque Balance: Tuned bistable hold torque (0.474 N·m) and damper (0.11); 7P, 3N+2P, and 7+1 back-wall stay upright while 8P and 3N+3P tip cleanly for +20.", "• 1:1 尺寸物理力臂重標定：重校雙穩態保持力矩與阻尼，7P、3N+2P 及 7+1 貼背牆穩固不翻，8P 與 3N+3P 乾脆傾翻計 +20。", "• Par físico recalibrado 1:1: 7P, 3N+2P y 7+1 trasero no vuelcan; 8P y 3N+3P vuelcan limpiamente (+20).", "• 1:1物理トルク再校正：7P・3N+2P・7+1背壁は反転せず、8Pと3N+3Pは確実に反転(+20)。", "• 1:1 물리 토크 재보정: 7P·3N+2P·7+1 후벽은 유지, 8P 및 3N+3P는 깔끔하게 플립(+20)." },
            ["cl_v022_4"] = new[] { "• 自动瞄准气动风阻补偿：改瞄 34° 倾斜五边形开口喉部，并接入线性空气阻力（linearDamping = 0.25）闭式解析补偿，正前/斜角/远距连射精准入仓。", "• Drag-Compensated Auto-Aim: Targets the 34° tilted mouth throat with closed-form linear aerodynamic drag compensation across near, angled, and far lanes.", "• 自動瞄準氣動風阻補償：改瞄 34° 傾斜五邊形開口喉部並接入線性風阻補償，近/斜/遠射道精準入倉。", "• Auto-apuntado con compensación de arrastre: apunta a la boca inclinada de 34° con corrección aerodinámica cerrada.", "• 空気抵抗解析補正付き自動照準：34°開口喉部を狙い近・斜・遠距離から安定投入。", "• 공기저항 보정 자동 조준: 34° 경사 입구 조준 및 선형 항력 보정으로 전 구간 명중." },

            ["cl_v021_1"] = new[] { "• 真车双传感器满球保护：按 VespaBallSubsystem 源码接入 disF/disB 40 ms 防抖与 0.50 s 满球确认；满 4 颗按 L2 停转、松 L2 低速反转吐出卡球，底栏同步亮绿灯。", "• Real-Robot Dual-Sensor Full Protection: Ported disF/disB 40 ms debounce & 0.50 s confirmation from VespaBallSubsystem; stops on L2 at 4 balls, reverse-ejects jammed 5th on release, and lights green HUD lock.", "• 真車雙感測器滿球保護：依實車程式碼接入 40 ms 防抖與 0.50 s 滿球確認，滿 4 顆停轉並退卡球，底欄亮綠燈鎖定。", "• Protección de doble sensor (código real): antirrebote 40 ms y confirmación 0.50 s; frena a 4 bolas y expulsa la 5.ª atascada.", "• 実車コード準拠の満倉保護：40msチャタリング除去＋0.50s確定で4球停止・詰まり排出・緑LED点灯。", "• 실차 코드 기반 듀얼 센서 만재 보호: 40ms 디바운스·0.50s 확정으로 4구 정지, 걸린 공 배출, 녹색 HUD 잠금." },
            ["cl_v021_2"] = new[] { "• 全套 44.1 kHz 机器与碰撞音效：新增 23 组程序合成音源（麦轮、滚轮、升调吸球、双飞轮、舵机、56 球碰撞）与设置页主音量滑条。", "• 44.1 kHz Procedural Audio Suite: Added 23 synthesized robot & 56-ball collision sounds plus Master Volume slider in Display settings.", "• 全套 44.1 kHz 機器與碰撞音效：新增 23 組程式合成音源與設定頁主音量滑條。", "• Audio procedural de 44.1 kHz: 23 sonidos sintetizados de robot/colisión y control de volumen maestro.", "• 44.1 kHzマシン効果音セット：23種の合成音源＋マスター音量スライダーを追加。", "• 44.1 kHz 머신·충돌 사운드: 23종 합성 음원 및 마스터 볼륨 슬라이더 추가." },
            ["cl_v021_3"] = new[] { "• PS5 L3 键位 1:1 对齐真车：单按 L3 恢复默认红方零点并重开自瞄（L3+R3 防误触），避免与真车 Pinpoint 定位重置冲突。", "• Real-Robot PS5 L3 Alignment: Single L3 resets default Red Field-Centric heading + Auto-Aim (L3+R3 guard) to match real Pinpoint muscle memory.", "• PS5 L3 鍵位 1:1 對齊真車：單按 L3 恢復預設紅方零點並重開自瞄，避免與實車定位重置衝突。", "• Alineación real de PS5 L3: restablece el rumbo rojo predeterminado y auto-apuntado con guarda L3+R3.", "• PS5 L3キーを実車Pinpoint運用に統一（L3+R3誤操作防止付き）。", "• PS5 L3 키를 실차 Pinpoint 영점 복원에 1:1 정렬 (L3+R3 오작동 방지)." },
            ["cl_v021_4"] = new[] { "• 代码审计与 6 项修复：独立 4+2 声部池防变调、暂停冻结 Time.timeScale = 0、重开自动还原无头零点与多手柄菜单统一。", "• Code Audit & 6 Fixes: Isolated audio voice pools, true Time.timeScale = 0 pause freeze, heading reset on restart, and unified multi-gamepad menu polling.", "• 程式碼審計與 6 項修復：獨立聲道池防變調、暫停凍結物理時間軸、重開還原無頭零點與多手把統一偵測。", "• Auditoría y 6 mejoras: canales de audio aislados, pausa real Time.timeScale=0 y detección multimando unificada.", "• コード監査6件修正：音声プール分離、Time.timeScale=0完全停止、再開時方位初期化。", "• 코드 감사 및 6건 수정: 독립 오디오 풀, Time.timeScale=0 완전 일시정지, 재시작 방위 복원." },

            ["cl_v02_1"] = new[] { "• 真实物理力臂 Hive 翻转：移除魔法计数开关，改用双稳态连续力矩模型，精准还原 8 球平铺 / 3N+3P 翻转、7+1 贴内壁不翻。", "• Pure Newtonian Hive Tipping: Replaced count-based triggers with continuous PhysX gravity torque & bistable damping.", "• 真實物理力臂 Hive 翻轉：移除魔法計數開關，改用雙穩態連續力矩模型。", "• Volteo Hive por física real: modelo continuo de par PhysX sin contadores mágicos.", "• 純物理トルクによるHive反転：マジックカウントを廃止し連続モーメント計算へ。", "• 순수 물리 토크 Hive 플립: 매직 카운트 제거 및 연속 중력 토크 모델 적용." },
            ["cl_v02_2"] = new[] { "• 四连杆花铲与防穿模：拆分舵机臂与连杆实现 0.000 mm 闭环联动；封死花筒后壁防漏球；新增防抱 Hive 架与防卡绿管扫掠保护。", "• 4-Bar Scoop & Anti-Clip: Closed-loop YZ kinematics (0.000 mm pin error), sealed Flower rear walls, and Hive/green-tube sweep guards.", "• 四連桿花鏟與防穿模：0.000 mm 閉環四連桿聯動、封閉花筒後壁與防卡掃掠保護。", "• Pala de 4 barras y antiatasco: cinemática exacta de 0.000 mm y paredes traseras selladas.", "• 4節リンクスクープ＆貫通防止：0.000mm誤差の閉ループ機構と引っ掛かり防止保護。", "• 4절 링크 스쿠프 및 관통 방지: 0.000mm 폐루프 연동 및 튜브 끼임 방지 보호." },
            ["cl_v02_3"] = new[] { "• 真车源码标定底盘：按 Vespa-12.0-Super 源码与 13:1 传动（461.5 RPM）标定 2.06 m/s 满载极速与四轮 L1 功分。", "• Real-Code Drivetrain Calibration: Matched 13:1 gearing (461.5 RPM, 2.06 m/s) and L1 four-wheel power normalization from Vespa-12.0-Super.", "• 真車原始碼標定底盤：依 13:1 傳動（461.5 RPM）標定 2.06 m/s 極速與四輪 L1 功分。", "• Chasis calibrado con código real: relación 13:1 (461.5 RPM, 2.06 m/s) y normalización L1.", "• 実車コード準拠の足回り校正：13:1減速 (461.5 RPM・2.06 m/s) と4輪L1正規化。", "• 실차 코드 기반 구동계 보정: 13:1 기어비 (461.5 RPM, 2.06 m/s) 및 4륜 L1 정규화." },
            ["cl_v02_4"] = new[] { "• 6 球物理超载与 G407 判罚：408.8 mm 球道支持 4 合规 / 6 物理超载，超持触发闪烁警报、Major Foul +20 与黄红牌。", "• 6-Ball Overload & G407 Referee: 408.8 mm channel (4 legal / 6 physical) with flashing alerts, +20 Major Fouls, and Yellow/Red cards.", "• 6 球物理超載與 G407 判罰：4 合規 / 6 物理超載、閃爍警報、+20 大犯規與紅黃牌。", "• Sobrecarga física de 6 bolas y árbitro G407: alertas, faltas +20 y tarjetas amarillas/rojas.", "• 6球物理過積載＆G407審判：警告点滅・重大反則+20・イエロー/レッドカード実装。", "• 6구 물리 과적 및 G407 심판: 경고 점멸, +20 중반칙 및 옐로/레드카드 구현." },
            ["cl_v02_5"] = new[] { "• 全界面 PS5 手柄导航与双栏改键：支持全菜单手柄操控、PS5 与键盘全动作交互改键（键盘默认空）与更新日志分页。", "• Full PS5 UI Navigation & Dual Rebinds: Full controller menu nav, interactive PS5 + Keyboard rebinding (keyboard empty by default), and Changelog tab.", "• 全介面 PS5 手把導航與雙欄改鍵：支援全選單手把操控、PS5 與鍵盤互動改鍵及更新日誌分頁。", "• Navegación completa con mando PS5, reasignación dual y pestaña de cambios.", "• 全UIコントローラー操作＆PS5/キーボード両対応キー設定、更新履歴タブ追加。", "• 전체 UI PS5 패드 내비게이션, PS5/키보드 이중 키 설정 및 업데이트 탭 추가." },

            ["cl_v01_1"] = new[] { "• 1:1 官方赛场与场馆构建：按组装图搭建 12×12 ft BIOBUZZ 赛场、32 孔镂空 Pollen / Nectar 实模与正版 tag36h11 AprilTag。", "• 1:1 Official Field & Venue: Built the 12×12 ft BIOBUZZ arena, 32-hole Pollen/Nectar meshes, and official tag36h11 AprilTags.", "• 1:1 官方賽場與場館建構：搭建 12×12 ft 賽場、32 孔鏤空球體實模與正版 AprilTag。", "• Campo oficial 1:1: arena 12×12 ft, bolas perforadas de 32 orificios y AprilTags tag36h11.", "• 公式1:1フィールド構築：12×12 ftアリーナ、32穴Pollen/Nectar、公式AprilTag。", "• 1:1 공식 필드 구축: 12×12 ft 경기장, 32홀 Pollen/Nectar 및 공식 AprilTag." },
            ["cl_v01_2"] = new[] { "• Team 19705 VESPA Gen-1 整车仿真：导入 Onshape 开源车体，实现麦轮驾驶、接触式吸球、Nectar 上部自动分拣与 360° 自瞄炮台。", "• VESPA Gen-1 Simulation: Imported Team 19705 Onshape CAD with mecanum drive, contact roller intake, Nectar auto-routing, and 360° auto-aim turret.", "• VESPA Gen-1 整車仿真：匯入 Onshape 開源車體，實現麥輪駕駛、接觸式吸球與 360° 自瞄砲台。", "• Simulación VESPA Gen-1: CAD Onshape de Team 19705 con mecano, rodillos y torreta 360°.", "• Team 19705 VESPA Gen-1再現：Onshape CAD導入、接触吸込、Nectar自動排出、360°タレット。", "• Team 19705 VESPA Gen-1 구현: Onshape CAD 도입, 접촉 인테이크, Nectar 자동 배출, 360° 터릿." },
            ["cl_v01_3"] = new[] { "• MoSim 风格转播界面与双模式：全屏实景主菜单、FIRST 转播计分底栏、自由练习、2:00 计时挑战与本地 Top 5 排行榜。", "• MoSim-Inspired UI & Modes: Live arena main menu, FIRST broadcast scoreboard, Free Practice, 2:00 Timed Challenge, and Top 5 leaderboard.", "• MoSim 風格轉播介面與雙模式：全螢幕實景主選單、FIRST 轉播底欄、自由練習與 2:00 計時挑戰。", "• Interfaz estilo MoSim: menú en vivo, marcador FIRST, Práctica libre y Desafío 2:00 con Top 5.", "• MoSim風UI＆2モード：実景メインメニュー、FIRST中継スコアボード、Top 5ランキング。", "• MoSim 스타일 UI 및 2가지 모드: 라이브 메인 메뉴, FIRST 중계 스코어보드, Top 5 순위표." }
        };
    }
}
