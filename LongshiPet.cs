using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using SD = System.Drawing;
using WF = System.Windows.Forms;

namespace LongshiDesktopPet
{
    internal static class NativeWin32
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct LASTINPUTINFO
        {
            public uint cbSize;
            public uint dwTime;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct SYSTEM_POWER_STATUS
        {
            public byte ACLineStatus;
            public byte BatteryFlag;
            public byte BatteryLifePercent;
            public byte SystemStatusFlag;
            public int BatteryLifeTime;
            public int BatteryFullLifeTime;
        }

        [DllImport("user32.dll")]
        public static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);

        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll")]
        public static extern bool GetCursorPos(out POINT lpPoint);

        [DllImport("user32.dll")]
        public static extern short GetAsyncKeyState(int vKey);

        [DllImport("kernel32.dll")]
        public static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS lpSystemPowerStatus);

        public static bool TryGetLastInputTick(out uint tick)
        {
            tick = 0;
            try
            {
                LASTINPUTINFO lii = new LASTINPUTINFO();
                lii.cbSize = (uint)Marshal.SizeOf(typeof(LASTINPUTINFO));
                if (GetLastInputInfo(ref lii))
                {
                    tick = lii.dwTime;
                    return true;
                }
            }
            catch
            {
            }
            return false;
        }

        public static bool IsAnyMouseButtonDown()
        {
            try
            {
                // Only inspect mouse buttons (0x01 Left, 0x02 Right, 0x04 Middle) - never read keyboard keys
                return (GetAsyncKeyState(0x01) & 0x8000) != 0 ||
                       (GetAsyncKeyState(0x02) & 0x8000) != 0 ||
                       (GetAsyncKeyState(0x04) & 0x8000) != 0;
            }
            catch
            {
                return false;
            }
        }

        public static double GetIdleSeconds()
        {
            uint tick;
            if (TryGetLastInputTick(out tick))
            {
                uint nowTick = unchecked((uint)Environment.TickCount);
                uint elapsedMs = unchecked(nowTick - tick);
                return elapsedMs / 1000.0;
            }
            return 0.0;
        }

        public static bool GetActiveWindowInfo(int selfPid, out string procName, out string title)
        {
            procName = "";
            title = "";
            try
            {
                IntPtr hwnd = GetForegroundWindow();
                if (hwnd == IntPtr.Zero) return false;
                uint pid;
                GetWindowThreadProcessId(hwnd, out pid);
                if (pid == (uint)selfPid) return false;

                StringBuilder sb = new StringBuilder(256);
                int len = GetWindowText(hwnd, sb, sb.Capacity);
                title = len > 0 ? sb.ToString() : "";

                if (pid != 0)
                {
                    try
                    {
                        using (Process p = Process.GetProcessById((int)pid))
                        {
                            procName = (p.ProcessName ?? "").ToLowerInvariant();
                        }
                    }
                    catch
                    {
                    }
                }
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static bool TryGetLowBatteryPercent(out int percent)
        {
            percent = 100;
            try
            {
                SYSTEM_POWER_STATUS sps;
                if (GetSystemPowerStatus(out sps))
                {
                    // ACLineStatus == 0 means unplugged; BatteryFlag == 128 means no system battery
                    if (sps.ACLineStatus == 0 && (sps.BatteryFlag & 128) == 0 &&
                        sps.BatteryLifePercent > 0 && sps.BatteryLifePercent <= 20)
                    {
                        percent = sps.BatteryLifePercent;
                        return true;
                    }
                }
            }
            catch
            {
            }
            return false;
        }
    }

    internal class PetConfig
    {
        public int PetSize;
        public double Opacity;
        public bool AlwaysOnTop;
        public bool ShowBubbles;
        public bool ShowParticles;
        public bool SantaHat;
        public string Mode;        // "smart", "random", "fixed"
        public string FixedState;
        public bool AllowWalk;
        public string SwitchSpeed; // "fast", "normal", "relaxed"
        public bool EnableBreakReminder;
        public int BreakMinutes;
        public bool EnableCareInterludes;
        public double PosX;
        public double PosY;

        public PetConfig()
        {
            PetSize = 168;
            Opacity = 1.0;
            AlwaysOnTop = true;
            ShowBubbles = true;
            ShowParticles = true;
            SantaHat = true;
            Mode = "smart";
            FixedState = "idle";
            AllowWalk = true;
            SwitchSpeed = "normal";
            EnableBreakReminder = true;
            BreakMinutes = 45;
            EnableCareInterludes = true;
            PosX = -1;
            PosY = -1;
        }

        public void GetSwitchRange(out double minSec, out double maxSec)
        {
            if (SwitchSpeed == "fast")
            {
                minSec = 8.0; maxSec = 16.0;
            }
            else if (SwitchSpeed == "relaxed")
            {
                minSec = 25.0; maxSec = 48.0;
            }
            else
            {
                minSec = 14.0; maxSec = 28.0;
            }
        }

        public void GetCareIntervalRange(out double minSec, out double maxSec)
        {
            if (SwitchSpeed == "fast")
            {
                minSec = 210.0; maxSec = 360.0;  // 3.5 ~ 6 min
            }
            else if (SwitchSpeed == "relaxed")
            {
                minSec = 660.0; maxSec = 1020.0; // 11 ~ 17 min
            }
            else
            {
                minSec = 360.0; maxSec = 660.0;  // 6 ~ 11 min
            }
        }

        public static PetConfig Load(string path)
        {
            PetConfig cfg = new PetConfig();
            if (!File.Exists(path)) return cfg;
            try
            {
                string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                foreach (string raw in lines)
                {
                    int eq = raw.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = raw.Substring(0, eq).Trim();
                    string v = raw.Substring(eq + 1).Trim();
                    int iv;
                    double dv;
                    bool bv;
                    if (k == "PetSize" && int.TryParse(v, out iv)) cfg.PetSize = Math.Max(96, Math.Min(300, iv));
                    else if (k == "Opacity" && double.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out dv)) cfg.Opacity = Math.Max(0.45, Math.Min(1.0, dv));
                    else if (k == "AlwaysOnTop" && bool.TryParse(v, out bv)) cfg.AlwaysOnTop = bv;
                    else if (k == "ShowBubbles" && bool.TryParse(v, out bv)) cfg.ShowBubbles = bv;
                    else if (k == "ShowParticles" && bool.TryParse(v, out bv)) cfg.ShowParticles = bv;
                    else if (k == "SantaHat" && bool.TryParse(v, out bv)) cfg.SantaHat = bv;
                    else if (k == "Mode" && (v == "smart" || v == "random" || v == "fixed")) cfg.Mode = v;
                    else if (k == "FixedState" && v.Length > 0) cfg.FixedState = v;
                    else if (k == "AllowWalk" && bool.TryParse(v, out bv)) cfg.AllowWalk = bv;
                    else if (k == "SwitchSpeed" && (v == "fast" || v == "normal" || v == "relaxed")) cfg.SwitchSpeed = v;
                    else if (k == "EnableBreakReminder" && bool.TryParse(v, out bv)) cfg.EnableBreakReminder = bv;
                    else if (k == "BreakMinutes" && int.TryParse(v, out iv)) cfg.BreakMinutes = Math.Max(10, Math.Min(180, iv));
                    else if (k == "EnableCareInterludes" && bool.TryParse(v, out bv)) cfg.EnableCareInterludes = bv;
                    else if (k == "PosX" && double.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out dv)) cfg.PosX = dv;
                    else if (k == "PosY" && double.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out dv)) cfg.PosY = dv;
                }
            }
            catch
            {
            }
            return cfg;
        }

        public void Save(string path)
        {
            try
            {
                var inv = System.Globalization.CultureInfo.InvariantCulture;
                var sb = new StringBuilder();
                sb.AppendLine("PetSize=" + PetSize.ToString(inv));
                sb.AppendLine("Opacity=" + Opacity.ToString("0.00", inv));
                sb.AppendLine("AlwaysOnTop=" + AlwaysOnTop.ToString());
                sb.AppendLine("ShowBubbles=" + ShowBubbles.ToString());
                sb.AppendLine("ShowParticles=" + ShowParticles.ToString());
                sb.AppendLine("SantaHat=" + SantaHat.ToString());
                sb.AppendLine("Mode=" + Mode);
                sb.AppendLine("FixedState=" + FixedState);
                sb.AppendLine("AllowWalk=" + AllowWalk.ToString());
                sb.AppendLine("SwitchSpeed=" + SwitchSpeed);
                sb.AppendLine("EnableBreakReminder=" + EnableBreakReminder.ToString());
                sb.AppendLine("BreakMinutes=" + BreakMinutes.ToString(inv));
                sb.AppendLine("EnableCareInterludes=" + EnableCareInterludes.ToString());
                sb.AppendLine("PosX=" + PosX.ToString("0.0", inv));
                sb.AppendLine("PosY=" + PosY.ToString("0.0", inv));
                File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
            }
            catch
            {
            }
        }
    }

    internal class ActionInfo
    {
        public string Key;
        public string Label;
        public int[] FrameDurationsMs;
        public string Motion;
        public string Particle;
        public string[] Bubbles;

        public ActionInfo(string key, string label, int f0Ms, int f1Ms, string motion, string particle, string[] bubbles)
        {
            Key = key;
            Label = label;
            FrameDurationsMs = new int[] { f0Ms, f1Ms };
            Motion = motion;
            Particle = particle;
            Bubbles = bubbles;
        }
    }

    internal class HatPose
    {
        public double CxRatio;
        public double CyRatio;
        public double Scale;
        public double AngleDeg;

        public HatPose(double cx, double cy, double sc, double ang)
        {
            CxRatio = cx;
            CyRatio = cy;
            Scale = sc;
            AngleDeg = ang;
        }
    }

    internal class ParticleItem
    {
        public UIElement Visual;
        public double X;
        public double Y;
        public double Vx;
        public double Vy;
        public double Age;
        public double Lifetime;
        public bool IsSteam;
        public bool IsZzz;
        public bool IsSnow;
        public double Phase;
        public double RotSpeed;
        public ScaleTransform ScaleTf;
        public RotateTransform RotateTf;
    }

    public class PetWindow : Window
    {
        private readonly string _baseDir;
        private readonly string _configPath;
        private readonly PetConfig _cfg;
        private readonly Random _rng = new Random();
        private readonly Stopwatch _clock = Stopwatch.StartNew();

        private readonly Dictionary<string, ActionInfo> _actions = new Dictionary<string, ActionInfo>();
        private readonly List<string> _orderedKeys = new List<string>();
        private readonly Dictionary<string, List<BitmapImage>> _sprites = new Dictionary<string, List<BitmapImage>>();

        // Visual elements
        private Canvas _rootCanvas;
        private Canvas _petContainer;
        private Image _petImage;
        private Image _hatImage;
        private RotateTransform _hatRotate;
        private BitmapImage _santaHatBitmap;
        private readonly Dictionary<string, HatPose> _hatPoses = new Dictionary<string, HatPose>();
        private ScaleTransform _scaleTransform;
        private RotateTransform _rotateTransform;
        private TranslateTransform _translateTransform;
        private Border _bubbleBorder;
        private TextBlock _bubbleTextBlock;
        private Polygon _bubbleTail;
        private Canvas _particleCanvas;
        private int _zzzCounter = 0;

        // Tray icon
        private WF.NotifyIcon _trayIcon;

        // Timers
        private DispatcherTimer _renderTimer;
        private DispatcherTimer _workTimer;
        private DispatcherTimer _inputTimer;
        private DispatcherTimer _singleClickTimer;
        private readonly int _selfPid = Process.GetCurrentProcess().Id;

        // Animation & state
        private string _stateKey = "idle";
        private int _frameIndex = 0;
        private double _frameElapsedMs = 0.0;
        private double _currentFrameDurMs = 7500.0;
        private double _animT = 0.0;
        private double _lastTickSec = 0.0;
        private double _nextSwitchAt = 14.0;

        // Procedural micro-animations (keeps pet lively without constant blinking)
        private string _microKind = "";
        private double _microStartSec = 0.0;
        private double _microDurSec = 0.0;
        private double _nextMicroAt = 6.0;
        private int _microDir = 1;
        private bool _microFlippedTemp = false;

        // Walking & physics
        private bool _facingLeft = false;
        private int _walkDir = 1;
        private double _walkSpeed = 1.65;
        private double _bounceImpulse = 0.0;
        private double _bouncePhase = 0.0;
        private double _dragTilt = 0.0;

        // Mouse dragging & clicking
        private bool _isMouseDown = false;
        private bool _dragMoved = false;
        private double _pressScreenX = 0.0;
        private double _pressScreenY = 0.0;
        private double _winStartLeft = 0.0;
        private double _winStartTop = 0.0;
        private double _lastScreenX = 0.0;
        private double _shakeScore = 0.0;
        private readonly List<double> _recentClicks = new List<double>();

        // Speech bubble & particles
        private double _bubbleUntil = 0.0;
        private double _particleAccum = 0.0;
        private readonly List<ParticleItem> _particles = new List<ParticleItem>();

        // Real-time input & activity sync state (no keyboard hook, pure timestamp/mouse delta)
        private uint _lastInputTick = 0;
        private bool _hasInputTick = false;
        private int _lastCursorX = 0;
        private int _lastCursorY = 0;
        private bool _hasCursorPos = false;
        private readonly List<double> _recentKeyTimes = new List<double>();
        private double _lastKeyEventSec = -999.0;
        private double _lastMouseEventSec = -999.0;
        private bool _isTypingActive = false;
        private int _typingIntensity = 0;
        private double _typingBurstStartSec = -1.0;
        private double _lastTypingBurstCareSec = -999.0;

        private string _currentAppCat = "general";
        private string _detectedActivityLabel = "待机陪伴中";
        private string _pendingSyncState = "";
        private double _pendingSyncSince = 0.0;
        private double _overrideUntil = 0.0;
        private bool _inCareInterlude = false;
        private double _lastSceneBubbleSec = -999.0;
        private double _lastMediaFlipSec = 0.0;
        private bool _mediaUseLounge = false;
        private double _lastBatteryAlertSec = -9999.0;
        private double _lastIdleWalkSec = 0.0;

        // Work monitor & non-repeating caring engine
        private double _workStartSec = 0.0;
        private double _lastBreakRemindSec = 0.0;
        private bool _wasDrowsyOrDeep = false;
        private double _nextCareAt = 240.0;
        private string _lastTimeBlockGreeted = "";
        private readonly Dictionary<string, List<string>> _shuffleDecks = new Dictionary<string, List<string>>();
        private readonly List<string> _recentSpokenBubbles = new List<string>();

        // Layout margins
        private const double BubbleHeadroom = 72.0;
        private const double SidePad = 56.0;

        private static readonly string[] PatBubbles = new string[]
        {
            "嘿嘿，摸头好舒服~",
            "贴贴！祝你今天顺顺利利！",
            "小石头开心值 +100！",
            "继续加油，我看好你哦！",
            "摸摸小石头，烦恼统统退散~",
            "被你顺毛一下，精神满满啦！",
            "嗯嗯，你摸头的手感打满分！",
            "小石头收到充电信号，电量满格~",
            "嘿嘿，谢谢你抽空陪我玩一秒钟！"
        };

        // Process-name classification (lowercase without .exe)
        private static readonly HashSet<string> CodingProcs = new HashSet<string>(new string[]
        {
            "code", "devenv", "pycharm64", "pycharm", "idea64", "webstorm64", "clion64",
            "goland64", "rider64", "phpstorm64", "datagrip64", "studio64", "cursor",
            "antigravity", "windsurf", "windowsterminal", "powershell", "pwsh", "cmd",
            "mintty", "sublime_text", "notepad++", "matlab", "rstudio", "zed", "hx", "nvim"
        });

        private static readonly HashSet<string> WritingProcs = new HashSet<string>(new string[]
        {
            "winword", "excel", "powerpnt", "wps", "et", "wpp", "wpspdf", "acrobat",
            "acrord32", "foxitpdfreader", "sumatrapdf", "notion", "obsidian", "typora",
            "onenote", "xmind", "cajviewer", "zotero", "mendeley", "notepad", "wordpad"
        });

        private static readonly HashSet<string> MediaProcs = new HashSet<string>(new string[]
        {
            "cloudmusic", "qqmusic", "kugou", "kuwo", "spotify", "potplayermini64",
            "potplayermini", "vlc", "mpv", "bilibili", "iqiyi", "qqlive", "youku",
            "douyin", "foobar2000", "music.ui", "wmplayer", "lx-music-desktop", "applemusic"
        });

        private static readonly HashSet<string> GameProcs = new HashSet<string>(new string[]
        {
            "steam", "steamwebhelper", "epicgameslauncher", "wegame", "yuanshen",
            "genshinimpact", "starrail", "zenlesszonezero", "leagueclient",
            "league of legends", "valorant", "cs2", "dota2", "naraka", "b1-win64-shipping"
        });

        private static readonly HashSet<string> ChatProcs = new HashSet<string>(new string[]
        {
            "wechat", "weixin", "qq", "tim", "feishu", "lark", "dingtalk",
            "wxwork", "wework", "telegram", "discord", "slack", "teams", "ms-teams"
        });

        private static readonly HashSet<string> DesignProcs = new HashSet<string>(new string[]
        {
            "photoshop", "illustrator", "figma", "blender", "adobe premiere pro",
            "afterfx", "jianyingpro", "capcut", "obs64", "sai", "sai2", "clipstudiopaint"
        });

        private static readonly HashSet<string> BrowserProcs = new HashSet<string>(new string[]
        {
            "msedge", "chrome", "firefox", "brave", "opera", "vivaldi", "360chrome", "360se", "quark", "arc"
        });

        private static readonly string[] CodingKeywords = new string[]
        {
            "visual studio", "vscode", "pycharm", "intellij", "webstorm", "cursor",
            "antigravity", "windsurf", "sublime", "powershell", "cmd.exe", "terminal",
            "git bash", "anaconda", "jupyter", "github", "gitlab", "gitee",
            "stackoverflow", "leetcode", "力扣", "matlab", "android studio", "docker", "wsl"
        };

        private static readonly string[] MediaKeywords = new string[]
        {
            "bilibili", "哔哩哔哩", "youtube", "网易云", "qq音乐", "酷狗", "spotify",
            "爱奇艺", "腾讯视频", "优酷", "抖音", "netflix", "potplayer", "vlc",
            "twitch", "斗鱼", "虎牙", "番剧", "电影", "直播", "音乐", "视频", "小红书"
        };

        private static readonly string[] GameKeywords = new string[]
        {
            "steam", "wegame", "原神", "星穹铁道", "绝区零", "英雄联盟", "黑神话", "minecraft"
        };

        private static readonly string[] WritingKeywords = new string[]
        {
            "word", "excel", "powerpoint", "wps", "notion", "obsidian", "typora",
            "onenote", "overleaf", "latex", "pdf", "acrobat", "飞书文档", "钉钉文档",
            "腾讯文档", "语雀", "论文", "文档", "表格", "知网", "arxiv", "维基百科",
            "chatgpt", "claude", "gemini", "deepseek", "kimi", "豆包"
        };

        private static readonly string[] ChatKeywords = new string[]
        {
            "微信", "企业微信", "飞书", "钉钉", "telegram", "discord", "slack"
        };

        // Rich non-repeating caring message pools (75+ unique lines across contexts)
        private static readonly string[] CareHealthBubbles = new string[]
        {
            "看屏幕久啦，抬头眺望远处 20 秒，让眼睛松一口气吧~",
            "喝两口温水润润喉吧，小石头监督你补水哦！",
            "悄悄提醒：把耸起来的肩膀往下放一放，脖子会舒服很多~",
            "顺便转转手腕、张开五指伸展一下，敲键盘更轻松！",
            "眨眨眼、深呼吸三次：吸气……呼气……节奏慢下来一点点~",
            "坐姿小巡检：背稍微靠直一点，别让腰太累啦！",
            "来杯热茶或温水续个命，大脑补充水分才转得快~",
            "闭上眼睛数 10 秒钟，给视神经放个迷你小假吧！",
            "站起来原地伸个大懒腰吧，整个人都会清醒很多哦~",
            "眉心可以松开一点点，牙关也不用咬那么紧呀~",
            "手边有水果或小坚果吗？顺手吃一点补充能量吧！",
            "眼睛干不干呀？多眨几次眼，别一直盯着光标不放哦~"
        };

        private static readonly string[] CareTypingBurstBubbles = new string[]
        {
            "刚才手速拉满呀！歇两秒甩甩手腕，给你点个大大的赞！",
            "哒哒哒听了半天，感觉你刚刚产出满满，喘口气吧~",
            "键盘都被你敲热啦，手指头申请放假 10 秒钟！",
            "专注起来的样子超酷的，不过也要记得喝口水哦~",
            "哇，刚才那波输出好猛！龙石小脑瓜都快跟不上你的节奏了~",
            "连续打了这么多字辛苦啦，把双手垂下来放松 5 秒吧！",
            "效率爆表！龙石在桌角为你疯狂鼓掌！",
            "这一段思路肯定很顺畅吧？顺便存个档更安心哦~",
            "听着你敲键盘的声音，我都觉得自己变勤快了呢！",
            "手速飞起！奖励你一个小石头牌满分好评~"
        };

        private static readonly string[] CareWarmthBubbles = new string[]
        {
            "不管今天进度怎么样，你已经在很认真面对啦，已经很棒了~",
            "悄悄看你一眼——没打扰你吧？只是想告诉你我一直都在哦。",
            "要是遇到卡壳的事，不如先去倒杯水，灵感常在离开屏幕时冒出来！",
            "今天有没有发生什么哪怕一点点让你开心的小事呀？",
            "别给自己太大压力啦，大任务拆成一小步一小步，我们慢慢推进~",
            "如果觉得累了，躺平五分钟也不算偷懒，那叫战略充电！",
            "你负责发光发热，我就负责在桌角乖乖当你的气氛组！",
            "事情一件一件来，完成一件就已经赢过昨天的自己一点点啦~",
            "偶尔放空发会儿呆也完全没关系，大脑也需要整理碎片呀。",
            "辛苦啦！等今天忙完，记得给自己安排一件喜欢的小奖励~",
            "别忘了夸夸自己，能一直坚持到现在真的很不容易呢！",
            "外面天气怎么样呀？方便的话顺便看一眼窗外换换心情吧~",
            "遇到烦心事就戳戳我，小石头随时准备听你吐槽！",
            "慢慢来，比较快——保持自己的节奏就很好哦~",
            "我刚刚在桌角认真评估了一下：你今天的表现值得五星好评！",
            "累的时候深吸一口气，告诉自己“能搞定”，龙石给你加 Buff~"
        };

        private static readonly string[] CareMealLunchBubbles = new string[]
        {
            "中午饭点到啦！先想好今天吃什么好吃的，别饿着肚子干活哦~",
            "龙石大厨敲锅提醒：午饭时间到，干饭人该补充能量啦！",
            "再忙也要按时吃午饭呀，吃饱了下午才有力气继续战斗~",
            "今天中午准备吃面、吃饭还是点份喜欢的外卖呢？"
        };

        private static readonly string[] CareMealDinnerBubbles = new string[]
        {
            "傍晚饭点到啦！忙完手头这一小段就去好好吃顿晚饭吧~",
            "龙石大厨上线：晚饭要吃热乎乎的，犒劳一下辛苦一整天的自己！",
            "天色暗下来咯，别光顾着盯屏幕忘了吃晚饭呀~",
            "辛苦一天啦，今晚给自己加个喜欢的小菜吧！"
        };

        private static readonly string[] CareTeaBreakBubbles = new string[]
        {
            "下午茶时间到啦！犯困的话喝口水或吃点小零食提提神吧~",
            "下午最容易电量不足，起来走两步给大脑充个电呀！",
            "不知不觉已经下午啦，看看今天的进度，已经完成不少了吧~"
        };

        private static readonly string[] CareLateNightBubbles = new string[]
        {
            "夜深啦，忙完手头这点就早点收工睡觉吧，明天的事明天再战~",
            "这么晚还在陪屏幕呀？记得把亮度调柔和一点，别伤眼睛哦。",
            "龙石已经钻进被窝等你下班啦，熬夜太久明天会困的哟~",
            "晚上的灵感虽然珍贵，但好好睡一觉才是最强的回血方式呀！",
            "差不多可以保存文件、准备洗漱休息啦，祝你今晚做个好梦~",
            "夜深人静，我在桌角陪着你，但也希望你早点去睡觉觉哦~",
            "眼睛开始发酸了吗？发酸就是身体在提醒你该关机休息啦！",
            "辛苦熬到这么晚啦，早点盖好被子，明天醒来又是满血状态~"
        };

        private static readonly string[] CarePlayfulBubbles = new string[]
        {
            "我出来溜达一圈巡逻桌面，顺便看看你有没有偷偷皱眉~",
            "报告老板！桌面右下角一切安全，没有发现任何摸鱼警报！",
            "趁你喘口气的功夫，龙石给你来一段迷你气氛助兴♪",
            "小石头突然想起来：你刚才认真思考的样子其实挺帅的！",
            "滴——检测到一位努力的小伙伴，已自动投喂好运 Buff！",
            "偷偷活动一下小黄脚，不然一直蹲在角落要长蘑菇啦~",
            "我数到三，你顺便眨三次眼好不好？一、二、三！",
            "桌面巡检完毕：主人很努力，建议稍后奖励自己一杯好喝的~"
        };

        private static readonly string[] CareMorningBubbles = new string[]
        {
            "早安呀！新的一天开始了，今天也一起轻松搞定它吧~",
            "早上好！喝杯温水唤醒元气，龙石已经就位陪你开工啦！",
            "清晨状态最清爽，先挑一件最想完成的小事开个好头吧~"
        };

        private static readonly string[] CareWelcomeBackBubbles = new string[]
        {
            "欢迎回来！龙石立马满血就位，继续陪你~",
            "你回来啦！刚刚休息得怎么样呀？",
            "嘿！检测到主人归来，小石头立刻清醒！",
            "回神成功！我们接着往下推进吧~",
            "刚才我还偷偷打了个盹呢，欢迎回来呀！"
        };

        private static readonly string[] SceneCodingBubbles = new string[]
        {
            "进入写代码状态，Bug 统统退散！",
            "编辑器已打开，龙石陪你一起敲键盘~",
            "开工写代码啦，祝你编译一次过！",
            "专注编码中，小石头在旁边安静加油~"
        };

        private static readonly string[] SceneWritingBubbles = new string[]
        {
            "戴上小眼镜，陪你一起看资料写文档~",
            "认真阅读模式开启，知识点稳稳拿下！",
            "查资料 / 写文档中，祝你文思泉涌~"
        };

        private static readonly string[] SceneMediaBubbles = new string[]
        {
            "发现放松时刻~ 龙石来段吉他陪你一起chill♪",
            "看视频听歌放松一下，劳逸结合真不错！",
            "摸鱼回血时间到，心情起飞♫",
            "听着节奏整块石头都跟着晃起来啦~"
        };

        private static readonly string[] SceneGameBubbles = new string[]
        {
            "开一把放松一下，祝你把把超神！",
            "游戏时间到！龙石在桌角为你加油助威！",
            "玩得开心呀，顺便记得别熬太晚哦~"
        };

        private static readonly string[] SceneDesignBubbles = new string[]
        {
            "进入创作时间，祝你灵感源源不断~",
            "认真打磨细节中，龙石陪你一起看作品！"
        };

        public PetWindow()
        {
            _baseDir = AppDomain.CurrentDomain.BaseDirectory;
            _configPath = System.IO.Path.Combine(_baseDir, "config.ini");
            _cfg = PetConfig.Load(_configPath);

            InitActions();
            LoadSprites();
            InitWindowVisuals();
            InitTrayIcon();

            _stateKey = (_cfg.Mode == "fixed" && _sprites.ContainsKey(_cfg.FixedState)) ? _cfg.FixedState : "idle";
            if (!_sprites.ContainsKey(_stateKey)) _stateKey = "idle";
            _currentFrameDurMs = ComputeFrameDurationMs(_stateKey, 0);
            ApplyCurrentFrame();
            UpdateLayoutGeometry(true);

            _lastTickSec = _clock.Elapsed.TotalSeconds;
            _workStartSec = _lastTickSec;
            _lastBreakRemindSec = _lastTickSec;
            _lastMediaFlipSec = _lastTickSec;
            _lastIdleWalkSec = _lastTickSec;
            _nextSwitchAt = _lastTickSec + 10.0 + _rng.NextDouble() * 8.0;
            _nextMicroAt = _lastTickSec + 4.5 + _rng.NextDouble() * 4.5;
            _nextCareAt = _lastTickSec + 150.0 + _rng.NextDouble() * 120.0; // First care interlude in 2.5~4.5 min

            _singleClickTimer = new DispatcherTimer();
            _singleClickTimer.Interval = TimeSpan.FromMilliseconds(220);
            _singleClickTimer.Tick += OnSingleClickTimerTick;

            _renderTimer = new DispatcherTimer(DispatcherPriority.Render);
            _renderTimer.Interval = TimeSpan.FromMilliseconds(16);
            _renderTimer.Tick += OnRenderTick;
            _renderTimer.Start();

            _inputTimer = new DispatcherTimer();
            _inputTimer.Interval = TimeSpan.FromMilliseconds(150);
            _inputTimer.Tick += OnInputSampleTick;
            _inputTimer.Start();

            _workTimer = new DispatcherTimer();
            _workTimer.Interval = TimeSpan.FromSeconds(1);
            _workTimer.Tick += OnWorkPollTick;
            _workTimer.Start();

            ShowBubble("嗨！我是龙石，我会跟着你的节奏陪你，也会不时关心你哦~", 5.5);
        }

        private void InitActions()
        {
            ActionInfo[] list = new ActionInfo[]
            {
                // Longer, natural intervals so open-eye <-> closed-eye actions never blink frantically
                new ActionInfo("idle", "发呆待机", 7500, 180, "breathe", "none", new string[] {
                    "龙石正在乖乖陪你~", "今天也要元气满满呀！", "双击我可以随时换动作哦~"
                }),
                new ActionInfo("typing", "陪你敲键盘", 5500, 850, "type_bob", "code", new string[] {
                    "哒哒哒~ 陪你一起搬砖！", "专注模式开启，Bug 统统退散！", "键盘敲起来，效率拉满！"
                }),
                new ActionInfo("reading", "认真看书", 6800, 1500, "breathe", "sparkles", new string[] {
                    "让我查查资料先~", "嗯嗯，原来如此！", "知识点 +1，小石头变聪明啦！"
                }),
                new ActionInfo("thumbs_up", "巨手点赞", 4800, 1300, "bounce", "stars", new string[] {
                    "太棒啦！给你一个大大的赞！", "你真厉害，龙石疯狂点赞！", "稳稳拿捏，优秀！"
                }),
                new ActionInfo("coffee", "喝水/咖啡提醒", 6500, 1700, "breathe", "steam", new string[] {
                    "工作辛苦啦，喝口温水润润喉~", "来杯热咖啡，续命一下！", "歇一分钟看看远方，保护眼睛哦~"
                }),
                new ActionInfo("chef", "大厨端面", 5200, 1500, "bounce", "steam", new string[] {
                    "龙石大厨上线，热腾腾的面来咯~", "今天吃点啥？香喷喷的加餐来咯~", "饭点到啦，记得按时吃饭哦~"
                }),
                new ActionInfo("guitar", "弹吉他放松", 4600, 1500, "rock", "notes", new string[] {
                    "工作累了听我来段 Solo 吧♪", "摇滚小石头上线！", "节奏跟上，心情起飞♫"
                }),
                new ActionInfo("blanket", "窝被窝摸鱼", 6800, 1800, "breathe", "none", new string[] {
                    "钻进被窝偷偷摸一会儿鱼~", "好暖和呀，不想出来啦~", "夜深啦，忙完早点休息哦~"
                }),
                new ActionInfo("full_lounge", "吃饱躺平", 6800, 1800, "breathe", "none", new string[] {
                    "嗝~ 吃饱喝足，原地躺平~", "揉揉圆滚滚的小肚皮~", "劳逸结合，躺平充充电！"
                }),
                new ActionInfo("sleeping", "打瞌睡 Zzz", 2400, 2400, "sleep_breathe", "zzz", new string[] {
                    "呼呼……Zzz……", "有点困啦，小眯五分钟……", "梦里全是好吃的……"
                }),
                new ActionInfo("walking", "桌面散步", 280, 280, "walk", "none", new string[] {
                    "溜达溜达，巡视一下桌面~", "活动活动小黄脚！", "左脚右脚，散步真开心~"
                }),
                new ActionInfo("dizzy", "晕乎乎过载", 650, 650, "wobble", "stars", new string[] {
                    "哎呀转圈圈啦，CPU 要冒烟了~", "好晕好晕，歇会儿再战！", "灵魂出窍中……请稍候……"
                }),
                new ActionInfo("crying", "委屈瀑布泪", 420, 420, "shiver", "tears", new string[] {
                    "呜呜呜……别欺负小石头嘛！", "委屈巴巴，需要摸头安慰~", "瀑布泪决堤啦呜呜呜……"
                }),
                new ActionInfo("angry", "气鼓鼓", 480, 480, "stomp", "anger", new string[] {
                    "哼！小石头生气气啦！", "再戳我就把 Bug 塞进你代码里！", "气鼓鼓！快摸摸我哄一哄！"
                }),
                new ActionInfo("decorate_tree", "装扮圣诞树", 3800, 2600, "bounce", "snow", new string[] {
                    "叮叮当~ 给圣诞树挂上大星星！", "节日气氛拉满，龙石来帮你装扮桌面~", "亮晶晶的圣诞树装饰好啦！"
                }),
                new ActionInfo("snowman", "堆雪人", 3800, 2600, "bounce", "snow", new string[] {
                    "下雪啦！一起来堆小雪人吧~", "给雪人戴上围巾和胡萝卜鼻子！", "滚雪球~ 堆出一个圆滚滚的小伙伴！"
                })
            };

            foreach (ActionInfo info in list)
            {
                _actions[info.Key] = info;
                _orderedKeys.Add(info.Key);
            }

            // Per-action Santa hat placement: (CxRatio, CyRatio, Scale, AngleDeg)
            // Every action has its own independent hat coordinates!
            // Smaller CyRatio moves the hat UP; larger CyRatio moves it DOWN.
            _hatPoses["angry"]         = new HatPose(0.48, 0.08, 0.42,   5.0);
            _hatPoses["blanket"]       = new HatPose(0.44, 0.23, 0.44,  -4.0);
            _hatPoses["chef"]          = new HatPose(0.56, 0.02, 0.28,  12.0);
            _hatPoses["coffee"]        = new HatPose(0.50, 0.03, 0.46,   4.0);
            _hatPoses["crying"]        = new HatPose(0.44, 0.09, 0.45,  -3.0);
            _hatPoses["decorate_tree"] = new HatPose(0.28, 0.31, 0.33,  -5.0);
            _hatPoses["dizzy"]         = new HatPose(0.50, 0.06, 0.46,  -5.0);
            _hatPoses["full_lounge"]   = new HatPose(0.35, 0.06, 0.42, -16.0);
            _hatPoses["guitar"]        = new HatPose(0.45, 0.03, 0.45,  -6.0);
            _hatPoses["idle"]          = new HatPose(0.50, 0.06, 0.46,   4.0);
            _hatPoses["reading"]       = new HatPose(0.50, 0.03, 0.46,   3.0);
            _hatPoses["sleeping"]      = new HatPose(0.39, 0.24, 0.40, -10.0);
            _hatPoses["snowman"]       = new HatPose(0.30, 0.33, 0.34,  -5.0);
            _hatPoses["thumbs_up"]     = new HatPose(0.36, 0.12, 0.42,  -8.0);
            _hatPoses["typing"]        = new HatPose(0.53, 0.03, 0.44,   4.0);
            _hatPoses["walking"]       = new HatPose(0.50, 0.02, 0.46,   5.0);
        }

        private static Stream OpenEmbeddedResource(string resName)
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            Stream s = asm.GetManifestResourceStream(resName);
            if (s != null) return s;
            string[] names = asm.GetManifestResourceNames();
            foreach (string n in names)
            {
                if (string.Equals(n, resName, StringComparison.OrdinalIgnoreCase))
                {
                    return asm.GetManifestResourceStream(n);
                }
            }
            return null;
        }

        private static BitmapImage LoadBitmapFromResource(string resName)
        {
            try
            {
                using (Stream s = OpenEmbeddedResource(resName))
                {
                    if (s == null) return null;
                    BitmapImage bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.StreamSource = s;
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.EndInit();
                    bmp.Freeze();
                    return bmp;
                }
            }
            catch
            {
                return null;
            }
        }

        private static SD.Icon LoadIconFromResource(string resName)
        {
            try
            {
                using (Stream s = OpenEmbeddedResource(resName))
                {
                    if (s == null) return null;
                    return new SD.Icon(s);
                }
            }
            catch
            {
                return null;
            }
        }

        private void LoadSprites()
        {
            string root = System.IO.Path.Combine(_baseDir, "assets", "sprites");
            string[] embeddedNames = Assembly.GetExecutingAssembly().GetManifestResourceNames();
            foreach (string key in _orderedKeys)
            {
                List<BitmapImage> frames = new List<BitmapImage>();
                string dir = System.IO.Path.Combine(root, key);
                if (Directory.Exists(dir))
                {
                    string[] files = Directory.GetFiles(dir, "*.png");
                    Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                    foreach (string fp in files)
                    {
                        try
                        {
                            BitmapImage bmp = new BitmapImage();
                            bmp.BeginInit();
                            bmp.UriSource = new Uri(fp, UriKind.Absolute);
                            bmp.CacheOption = BitmapCacheOption.OnLoad;
                            bmp.EndInit();
                            bmp.Freeze();
                            frames.Add(bmp);
                        }
                        catch
                        {
                        }
                    }
                }

                // Fallback to embedded resources when external sprite folder is absent (standalone EXE)
                if (frames.Count == 0 && embeddedNames.Length > 0)
                {
                    string prefix = "assets/sprites/" + key + "/";
                    List<string> matched = new List<string>();
                    foreach (string resName in embeddedNames)
                    {
                        if (resName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) &&
                            resName.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                        {
                            matched.Add(resName);
                        }
                    }
                    matched.Sort(StringComparer.OrdinalIgnoreCase);
                    foreach (string resName in matched)
                    {
                        BitmapImage bmp = LoadBitmapFromResource(resName);
                        if (bmp != null) frames.Add(bmp);
                    }
                }

                if (frames.Count > 0)
                {
                    _sprites[key] = frames;
                }
            }

            // Load optional Christmas Santa hat overlay (assets\hat_santa.png)
            string hatPath = System.IO.Path.Combine(_baseDir, "assets", "hat_santa.png");
            if (File.Exists(hatPath))
            {
                try
                {
                    BitmapImage hbmp = new BitmapImage();
                    hbmp.BeginInit();
                    hbmp.UriSource = new Uri(hatPath, UriKind.Absolute);
                    hbmp.CacheOption = BitmapCacheOption.OnLoad;
                    hbmp.EndInit();
                    hbmp.Freeze();
                    _santaHatBitmap = hbmp;
                }
                catch
                {
                }
            }
            if (_santaHatBitmap == null)
            {
                _santaHatBitmap = LoadBitmapFromResource("assets/hat_santa.png");
            }
        }

        private void InitWindowVisuals()
        {
            Title = "龙石桌面宠物";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = _cfg.AlwaysOnTop;
            Opacity = _cfg.Opacity;

            string iconPath = System.IO.Path.Combine(_baseDir, "assets", "icon.png");
            if (File.Exists(iconPath))
            {
                try
                {
                    Icon = new BitmapImage(new Uri(iconPath, UriKind.Absolute));
                }
                catch
                {
                }
            }
            if (Icon == null)
            {
                BitmapImage embeddedIcon = LoadBitmapFromResource("assets/icon.png");
                if (embeddedIcon != null) Icon = embeddedIcon;
            }

            _rootCanvas = new Canvas();
            _rootCanvas.Background = Brushes.Transparent;
            Content = _rootCanvas;

            // Shared pet + Santa hat container with bottom-center transform group
            // so the hat follows every bounce, squash, tilt, and walk-flip automatically!
            _petContainer = new Canvas();
            _petContainer.Background = Brushes.Transparent;
            _petContainer.Cursor = Cursors.Hand;

            _scaleTransform = new ScaleTransform(1.0, 1.0);
            _rotateTransform = new RotateTransform(0.0);
            _translateTransform = new TranslateTransform(0.0, 0.0);
            TransformGroup tg = new TransformGroup();
            tg.Children.Add(_scaleTransform);
            tg.Children.Add(_rotateTransform);
            tg.Children.Add(_translateTransform);
            _petContainer.RenderTransform = tg;
            _petContainer.RenderTransformOrigin = new Point(0.5, 1.0);

            _petImage = new Image();
            _petImage.Stretch = Stretch.Uniform;
            RenderOptions.SetBitmapScalingMode(_petImage, BitmapScalingMode.HighQuality);
            _petContainer.Children.Add(_petImage);

            _hatImage = new Image();
            _hatImage.Stretch = Stretch.Uniform;
            _hatImage.IsHitTestVisible = false;
            RenderOptions.SetBitmapScalingMode(_hatImage, BitmapScalingMode.HighQuality);
            _hatRotate = new RotateTransform(0.0);
            _hatImage.RenderTransform = _hatRotate;
            _hatImage.RenderTransformOrigin = new Point(0.5, 0.5);
            if (_santaHatBitmap != null)
            {
                _hatImage.Source = _santaHatBitmap;
            }
            _petContainer.Children.Add(_hatImage);

            _petContainer.MouseLeftButtonDown += OnPetMouseLeftDown;
            _petContainer.MouseMove += OnPetMouseMove;
            _petContainer.MouseLeftButtonUp += OnPetMouseLeftUp;
            _petContainer.MouseRightButtonUp += OnPetMouseRightUp;
            _petContainer.MouseWheel += OnPetMouseWheel;

            _rootCanvas.Children.Add(_petContainer);

            // Particle overlay canvas (non-hit-testable)
            _particleCanvas = new Canvas();
            _particleCanvas.IsHitTestVisible = false;
            _rootCanvas.Children.Add(_particleCanvas);

            // Speech bubble (non-hit-testable)
            _bubbleTextBlock = new TextBlock();
            _bubbleTextBlock.FontFamily = new FontFamily("Microsoft YaHei UI");
            _bubbleTextBlock.FontSize = 12;
            _bubbleTextBlock.FontWeight = FontWeights.Medium;
            _bubbleTextBlock.Foreground = new SolidColorBrush(Color.FromRgb(55, 60, 72));
            _bubbleTextBlock.TextWrapping = TextWrapping.Wrap;
            _bubbleTextBlock.TextAlignment = TextAlignment.Center;

            _bubbleBorder = new Border();
            _bubbleBorder.Background = new SolidColorBrush(Color.FromArgb(244, 255, 253, 248));
            _bubbleBorder.BorderBrush = new SolidColorBrush(Color.FromArgb(215, 118, 126, 138));
            _bubbleBorder.BorderThickness = new Thickness(1.5);
            _bubbleBorder.CornerRadius = new CornerRadius(11);
            _bubbleBorder.Padding = new Thickness(10, 6, 10, 6);
            _bubbleBorder.Child = _bubbleTextBlock;
            _bubbleBorder.IsHitTestVisible = false;
            _bubbleBorder.Visibility = Visibility.Hidden;
            _bubbleBorder.Effect = new DropShadowEffect
            {
                BlurRadius = 8,
                ShadowDepth = 2,
                Opacity = 0.16,
                Color = Colors.Black
            };

            _bubbleTail = new Polygon();
            _bubbleTail.Points = new PointCollection(new Point[] { new Point(0, 0), new Point(12, 0), new Point(6, 7) });
            _bubbleTail.Fill = new SolidColorBrush(Color.FromArgb(244, 255, 253, 248));
            _bubbleTail.Stroke = new SolidColorBrush(Color.FromArgb(215, 118, 126, 138));
            _bubbleTail.StrokeThickness = 1.3;
            _bubbleTail.IsHitTestVisible = false;
            _bubbleTail.Visibility = Visibility.Hidden;

            _rootCanvas.Children.Add(_bubbleTail);
            _rootCanvas.Children.Add(_bubbleBorder);
        }

        private void InitTrayIcon()
        {
            try
            {
                _trayIcon = new WF.NotifyIcon();
                string icoPath = System.IO.Path.Combine(_baseDir, "assets", "icon.ico");
                if (File.Exists(icoPath))
                {
                    _trayIcon.Icon = new SD.Icon(icoPath);
                }
                else
                {
                    SD.Icon embeddedIco = LoadIconFromResource("assets/icon.ico");
                    _trayIcon.Icon = embeddedIco ?? SD.SystemIcons.Application;
                }
                _trayIcon.Text = "龙石桌面宠物 - 右键切换动作";
                _trayIcon.Visible = true;
                _trayIcon.MouseClick += delegate(object sender, WF.MouseEventArgs e)
                {
                    if (e.Button == WF.MouseButtons.Left)
                    {
                        Dispatcher.BeginInvoke(new Action(delegate()
                        {
                            Show();
                            Activate();
                            TriggerBounce(1.0);
                            ShowBubble("我在这里呀！", 3.0);
                        }));
                    }
                };
                RebuildTrayMenu();
            }
            catch
            {
                _trayIcon = null;
            }
        }

        private void RebuildTrayMenu()
        {
            if (_trayIcon == null) return;
            WF.ContextMenuStrip cms = new WF.ContextMenuStrip();

            WF.ToolStripMenuItem actMenu = new WF.ToolStripMenuItem("切换龙石动作");
            foreach (string key in _orderedKeys)
            {
                if (!_sprites.ContainsKey(key)) continue;
                string capturedKey = key;
                WF.ToolStripMenuItem item = new WF.ToolStripMenuItem(_actions[key].Label);
                item.Checked = (_stateKey == key);
                item.Click += delegate(object s, EventArgs e)
                {
                    Dispatcher.BeginInvoke(new Action(delegate() { ManualSelectState(capturedKey); }));
                };
                actMenu.DropDownItems.Add(item);
            }
            cms.Items.Add(actMenu);

            WF.ToolStripMenuItem randItem = new WF.ToolStripMenuItem("随机换一个动作");
            randItem.Click += delegate(object s, EventArgs e)
            {
                Dispatcher.BeginInvoke(new Action(TriggerRandomNow));
            };
            cms.Items.Add(randItem);

            WF.ToolStripMenuItem hatItem = new WF.ToolStripMenuItem("戴上圣诞帽");
            hatItem.Checked = _cfg.SantaHat;
            hatItem.Click += delegate(object s, EventArgs e)
            {
                Dispatcher.BeginInvoke(new Action(delegate()
                {
                    _cfg.SantaHat = !_cfg.SantaHat;
                    UpdateHatLayout();
                    _cfg.Save(_configPath);
                    RebuildTrayMenu();
                }));
            };
            cms.Items.Add(hatItem);
            cms.Items.Add(new WF.ToolStripSeparator());

            WF.ToolStripMenuItem resetItem = new WF.ToolStripMenuItem("回到右下角默认位置");
            resetItem.Click += delegate(object s, EventArgs e)
            {
                Dispatcher.BeginInvoke(new Action(ResetPosition));
            };
            cms.Items.Add(resetItem);

            WF.ToolStripMenuItem quitItem = new WF.ToolStripMenuItem("退出龙石宠物");
            quitItem.Click += delegate(object s, EventArgs e)
            {
                Dispatcher.BeginInvoke(new Action(QuitApp));
            };
            cms.Items.Add(quitItem);

            _trayIcon.ContextMenuStrip = cms;
        }

        private void UpdateLayoutGeometry(bool initial)
        {
            double petS = _cfg.PetSize;
            double winW = petS + SidePad * 2;
            double winH = petS + BubbleHeadroom + 20.0;

            double oldCenterX = Left + Width * 0.5;
            double oldBottomY = Top + Height;

            Width = winW;
            Height = winH;
            _rootCanvas.Width = winW;
            _rootCanvas.Height = winH;

            _petContainer.Width = petS;
            _petContainer.Height = petS;
            Canvas.SetLeft(_petContainer, SidePad);
            Canvas.SetTop(_petContainer, BubbleHeadroom);

            _petImage.Width = petS;
            _petImage.Height = petS;
            Canvas.SetLeft(_petImage, 0);
            Canvas.SetTop(_petImage, 0);
            UpdateHatLayout();

            _bubbleBorder.MaxWidth = Math.Max(155.0, winW - 14.0);
            RepositionBubble();

            Rect work = SystemParameters.WorkArea;
            if (initial)
            {
                if (_cfg.PosX >= -SidePad && _cfg.PosY >= -20)
                {
                    Left = Clamp(work.Left - SidePad, work.Right - winW + SidePad, _cfg.PosX);
                    Top = Clamp(work.Top - 20, work.Bottom - winH + 12, _cfg.PosY);
                }
                else
                {
                    Left = work.Right - winW + SidePad - 32;
                    Top = work.Bottom - winH + 10;
                }
            }
            else
            {
                double nx = oldCenterX - winW * 0.5;
                double ny = oldBottomY - winH;
                Left = Clamp(work.Left - SidePad, work.Right - winW + SidePad, nx);
                Top = Clamp(work.Top - 20, work.Bottom - winH + 12, ny);
            }
        }

        private void RepositionBubble()
        {
            if (_bubbleBorder.Visibility != Visibility.Visible) return;
            _bubbleBorder.Measure(new Size(_bubbleBorder.MaxWidth, BubbleHeadroom - 10));
            Size sz = _bubbleBorder.DesiredSize;
            double bx = (Width - sz.Width) * 0.5;
            double by = BubbleHeadroom - sz.Height - 10;
            Canvas.SetLeft(_bubbleBorder, bx);
            Canvas.SetTop(_bubbleBorder, Math.Max(2, by));
            Canvas.SetLeft(_bubbleTail, Width * 0.5 - 6);
            Canvas.SetTop(_bubbleTail, Math.Max(2, by) + sz.Height - 2);
        }

        private void UpdateHatLayout()
        {
            if (_hatImage == null) return;
            if (!_cfg.SantaHat || _santaHatBitmap == null)
            {
                _hatImage.Visibility = Visibility.Hidden;
                return;
            }
            HatPose pose;
            if (!_hatPoses.TryGetValue(_stateKey, out pose))
            {
                pose = _hatPoses["idle"];
            }
            double petS = _cfg.PetSize;
            double hw = petS * pose.Scale;
            _hatImage.Width = hw;
            _hatImage.Height = hw;
            Canvas.SetLeft(_hatImage, petS * pose.CxRatio - hw * 0.5);
            Canvas.SetTop(_hatImage, petS * pose.CyRatio - hw * 0.5);
            _hatRotate.Angle = pose.AngleDeg;
            _hatImage.Visibility = Visibility.Visible;
        }

        private void ApplyCurrentFrame()
        {
            List<BitmapImage> frames;
            if (!_sprites.TryGetValue(_stateKey, out frames) || frames.Count == 0)
            {
                if (!_sprites.TryGetValue("idle", out frames) || frames.Count == 0) return;
            }
            _petImage.Source = frames[_frameIndex % frames.Count];
            UpdateHatLayout();
        }

        private double ComputeFrameDurationMs(string key, int frameIdx)
        {
            if (key == "idle")
            {
                // Natural infrequent blink: open eyes 6.5s ~ 13s, blink 145ms ~ 195ms
                if (frameIdx % 2 == 0) return 6500.0 + _rng.NextDouble() * 6500.0;
                return 145.0 + _rng.NextDouble() * 50.0;
            }
            if (key == "typing")
            {
                // Procedural type_bob already syncs bouncing speed with typing intensity;
                // keep open-eye <-> happy-smile transitions calm and natural (no rapid blinking).
                if (frameIdx % 2 == 0) return 4500.0 + _rng.NextDouble() * 3200.0;
                return 650.0 + _rng.NextDouble() * 550.0;
            }
            ActionInfo act = _actions.ContainsKey(key) ? _actions[key] : _actions["idle"];
            double baseMs = act.FrameDurationsMs[frameIdx % act.FrameDurationsMs.Length];
            // Add slight organic jitter (+/- 15%) so transitions never feel robotic
            return baseMs * (0.88 + _rng.NextDouble() * 0.28);
        }

        private string PickNonRepeating(string bucketKey, string[] pool)
        {
            if (pool == null || pool.Length == 0) return "";
            if (pool.Length == 1) return pool[0];

            List<string> deck;
            if (!_shuffleDecks.TryGetValue(bucketKey, out deck) || deck.Count == 0)
            {
                deck = new List<string>(pool);
                // Fisher-Yates shuffle
                for (int i = deck.Count - 1; i > 0; i--)
                {
                    int j = _rng.Next(i + 1);
                    string tmp = deck[i];
                    deck[i] = deck[j];
                    deck[j] = tmp;
                }
                _shuffleDecks[bucketKey] = deck;
            }

            // Prefer a line not in global recent history
            int pickIdx = deck.Count - 1;
            for (int i = deck.Count - 1; i >= 0; i--)
            {
                if (!_recentSpokenBubbles.Contains(deck[i]))
                {
                    pickIdx = i;
                    break;
                }
            }
            string chosen = deck[pickIdx];
            deck.RemoveAt(pickIdx);

            _recentSpokenBubbles.Add(chosen);
            if (_recentSpokenBubbles.Count > 14) _recentSpokenBubbles.RemoveAt(0);
            return chosen;
        }

        private void SetState(string key, bool sayBubble, string customBubble, double durationOverride)
        {
            if (!_sprites.ContainsKey(key)) key = "idle";
            _stateKey = key;
            _frameIndex = 0;
            _frameElapsedMs = 0.0;
            _currentFrameDurMs = ComputeFrameDurationMs(key, 0);

            // Reset temporary procedural micro-animation
            _microKind = "";
            _microFlippedTemp = false;

            ApplyCurrentFrame();

            double now = _clock.Elapsed.TotalSeconds;
            if (key == "walking")
            {
                _walkDir = _rng.Next(2) == 0 ? -1 : 1;
                _facingLeft = (_walkDir < 0);
                double walkDur = durationOverride > 0 ? durationOverride : (5.0 + _rng.NextDouble() * 5.5);
                _nextSwitchAt = now + walkDur;
            }
            else
            {
                _facingLeft = false;
                double lo, hi;
                _cfg.GetSwitchRange(out lo, out hi);
                double hold = durationOverride > 0 ? durationOverride : (lo + _rng.NextDouble() * (hi - lo));
                _nextSwitchAt = now + hold;
            }

            TriggerBounce(0.48);
            RebuildTrayMenu();

            // Immediate particles when entering sleeping or snowy festive states!
            if (key == "sleeping" && _cfg.ShowParticles)
            {
                SpawnParticle("zzz", 1);
            }
            else if ((key == "decorate_tree" || key == "snowman") && _cfg.ShowParticles)
            {
                SpawnParticle("snow", 4);
            }

            if (!string.IsNullOrEmpty(customBubble))
            {
                ShowBubble(customBubble, 5.2);
            }
            else if (sayBubble && _cfg.ShowBubbles && _actions.ContainsKey(key))
            {
                string[] pool = _actions[key].Bubbles;
                if (pool != null && pool.Length > 0)
                {
                    ShowBubble(PickNonRepeating("act_" + key, pool), 4.2);
                }
            }
        }

        private void ShowBubble(string text, double durationSec)
        {
            if (!_cfg.ShowBubbles || string.IsNullOrEmpty(text)) return;
            _bubbleTextBlock.Text = text;
            _bubbleBorder.Visibility = Visibility.Visible;
            _bubbleTail.Visibility = Visibility.Visible;
            _bubbleBorder.Opacity = 1.0;
            _bubbleTail.Opacity = 1.0;
            _bubbleUntil = _clock.Elapsed.TotalSeconds + durationSec;
            RepositionBubble();
        }

        private void TriggerBounce(double strength)
        {
            if (strength > _bounceImpulse) _bounceImpulse = strength;
            _bouncePhase = 0.0;
        }

        private void SpawnParticle(string kind, int burst)
        {
            if (!_cfg.ShowParticles) return;
            double cx = Width * 0.5;
            double topY = BubbleHeadroom + _cfg.PetSize * 0.16;

            for (int i = 0; i < burst; i++)
            {
                ParticleItem p = new ParticleItem();
                p.Age = 0.0;

                if (kind == "steam")
                {
                    p.IsSteam = true;
                    double r = 6 + _rng.NextDouble() * 7;
                    Ellipse ell = new Ellipse();
                    ell.Width = r * 2;
                    ell.Height = r * 1.5;
                    ell.Fill = new SolidColorBrush(Color.FromArgb(200, 245, 248, 255));
                    p.Visual = ell;
                    p.X = cx + (_rng.NextDouble() * 40 - 20);
                    p.Y = topY + (_rng.NextDouble() * 20 + 6);
                    p.Vx = _rng.NextDouble() * 14 - 7;
                    p.Vy = -20 - _rng.NextDouble() * 16;
                    p.Lifetime = 1.1 + _rng.NextDouble() * 0.5;
                }
                else
                {
                    string txt = "★";
                    Color col = Color.FromRgb(255, 210, 74);
                    double fsize = 15;
                    if (kind == "heart")
                    {
                        txt = "♥";
                        col = Color.FromRgb(255, 114, 152);
                        fsize = 14 + _rng.NextDouble() * 5;
                        p.Vy = -36 - _rng.NextDouble() * 22;
                    }
                    else if (kind == "stars")
                    {
                        txt = "★";
                        Color[] cols = new Color[] { Color.FromRgb(255, 212, 74), Color.FromRgb(255, 145, 175), Color.FromRgb(122, 206, 255) };
                        col = cols[_rng.Next(cols.Length)];
                        fsize = 13 + _rng.NextDouble() * 5;
                        p.Vy = -18 - _rng.NextDouble() * 18;
                    }
                    else if (kind == "notes")
                    {
                        txt = _rng.Next(2) == 0 ? "♪" : "♫";
                        Color[] cols = new Color[] { Color.FromRgb(156, 118, 240), Color.FromRgb(255, 146, 182), Color.FromRgb(98, 190, 255) };
                        col = cols[_rng.Next(cols.Length)];
                        fsize = 15 + _rng.NextDouble() * 5;
                        p.Vy = -26 - _rng.NextDouble() * 20;
                    }
                    else if (kind == "snow")
                    {
                        p.IsSnow = true;
                        p.Phase = _rng.NextDouble() * Math.PI * 2.0;
                        p.RotSpeed = (_rng.NextDouble() * 70.0) - 35.0;
                        string[] flakes = new string[] { "❄", "❅", "❆", "✦" };
                        txt = flakes[_rng.Next(flakes.Length)];
                        Color[] sCols = new Color[] { Colors.White, Color.FromRgb(210, 238, 255), Color.FromRgb(185, 226, 255) };
                        col = sCols[_rng.Next(sCols.Length)];
                        fsize = 11 + _rng.NextDouble() * 8;
                        p.Vx = _rng.NextDouble() * 14 - 7;
                        p.Vy = 26 + _rng.NextDouble() * 20;
                    }
                    else if (kind == "zzz")
                    {
                        p.IsZzz = true;
                        p.Phase = _rng.NextDouble() * Math.PI * 2.0;
                        string[] zSeq = new string[] { "Z", "z", "Z" };
                        txt = zSeq[_zzzCounter % zSeq.Length];
                        _zzzCounter++;
                        Color[] zCols = new Color[] { Color.FromRgb(74, 140, 255), Color.FromRgb(106, 166, 255), Color.FromRgb(132, 134, 255) };
                        col = zCols[_zzzCounter % zCols.Length];
                        fsize = (txt == "Z") ? 19 : 15;
                        p.Vx = 16 + _rng.NextDouble() * 8;
                        p.Vy = -32 - _rng.NextDouble() * 8;
                    }
                    else if (kind == "code")
                    {
                        string[] syms = new string[] { "✦", "</>", "✓", "⚡" };
                        txt = syms[_rng.Next(syms.Length)];
                        col = Color.FromRgb(105, 192, 255);
                        fsize = 12 + _rng.NextDouble() * 4;
                        p.Vy = -22 - _rng.NextDouble() * 18;
                    }
                    else if (kind == "tears")
                    {
                        txt = "💧";
                        col = Color.FromRgb(102, 204, 255);
                        fsize = 12 + _rng.NextDouble() * 3;
                        p.Vy = -8 + _rng.NextDouble() * 26;
                    }
                    else if (kind == "anger")
                    {
                        txt = "💢";
                        col = Color.FromRgb(255, 92, 92);
                        fsize = 14 + _rng.NextDouble() * 4;
                        p.Vy = -22 - _rng.NextDouble() * 16;
                    }
                    else
                    {
                        txt = "✦";
                        col = Color.FromRgb(255, 210, 96);
                        fsize = 13 + _rng.NextDouble() * 4;
                        p.Vy = -16 - _rng.NextDouble() * 14;
                    }

                    TextBlock tb = new TextBlock();
                    tb.Text = txt;
                    tb.FontFamily = new FontFamily(kind == "zzz" ? "Comic Sans MS, Microsoft YaHei UI" : "Segoe UI Emoji");
                    tb.FontSize = fsize;
                    tb.FontWeight = FontWeights.ExtraBold;
                    tb.Foreground = new SolidColorBrush(col);
                    if (kind == "zzz")
                    {
                        tb.Effect = new DropShadowEffect
                        {
                            BlurRadius = 5,
                            ShadowDepth = 0,
                            Opacity = 0.95,
                            Color = Colors.White
                        };
                        ScaleTransform zScale = new ScaleTransform(0.65, 0.65);
                        RotateTransform zRot = new RotateTransform(-8.0);
                        TransformGroup ztg = new TransformGroup();
                        ztg.Children.Add(zScale);
                        ztg.Children.Add(zRot);
                        tb.RenderTransform = ztg;
                        tb.RenderTransformOrigin = new Point(0.5, 0.5);
                        p.ScaleTf = zScale;
                        p.RotateTf = zRot;
                    }
                    else if (kind == "snow")
                    {
                        tb.Effect = new DropShadowEffect
                        {
                            BlurRadius = 4,
                            ShadowDepth = 0,
                            Opacity = 0.75,
                            Color = Color.FromRgb(90, 145, 205)
                        };
                        RotateTransform sRot = new RotateTransform(_rng.NextDouble() * 360.0);
                        tb.RenderTransform = sRot;
                        tb.RenderTransformOrigin = new Point(0.5, 0.5);
                        p.RotateTf = sRot;
                    }
                    p.Visual = tb;

                    if (kind == "zzz")
                    {
                        p.X = cx + _cfg.PetSize * 0.06 + _rng.NextDouble() * 14;
                        p.Y = BubbleHeadroom + _cfg.PetSize * 0.36 + _rng.NextDouble() * 8;
                        p.Lifetime = 2.0 + _rng.NextDouble() * 0.4;
                    }
                    else if (kind == "snow")
                    {
                        p.X = cx + (_rng.NextDouble() * (_cfg.PetSize * 1.05) - _cfg.PetSize * 0.52);
                        p.Y = BubbleHeadroom - 14 + _rng.NextDouble() * 30;
                        p.Lifetime = 2.4 + _rng.NextDouble() * 1.1;
                    }
                    else
                    {
                        p.X = cx + (_rng.NextDouble() * (_cfg.PetSize * 0.72) - _cfg.PetSize * 0.36);
                        p.Y = topY + (_rng.NextDouble() * 34 - 6);
                        p.Vx = _rng.NextDouble() * 28 - 14;
                        p.Lifetime = 0.95 + _rng.NextDouble() * 0.65;
                    }
                }

                Canvas.SetLeft(p.Visual, p.X);
                Canvas.SetTop(p.Visual, p.Y);
                _particleCanvas.Children.Add(p.Visual);
                _particles.Add(p);
            }
        }

        private void OnRenderTick(object sender, EventArgs e)
        {
            double now = _clock.Elapsed.TotalSeconds;
            double dt = Math.Min(0.05, Math.Max(0.001, now - _lastTickSec));
            _lastTickSec = now;
            _animT += dt;

            ActionInfo act = _actions.ContainsKey(_stateKey) ? _actions[_stateKey] : _actions["idle"];

            // 1. Sprite frame animation (organic non-robotic cadence & infrequent blinking)
            List<BitmapImage> frames;
            if (_sprites.TryGetValue(_stateKey, out frames) && frames.Count > 1)
            {
                _frameElapsedMs += dt * 1000.0;
                if (_frameElapsedMs >= _currentFrameDurMs)
                {
                    _frameElapsedMs = 0.0;
                    _frameIndex = (_frameIndex + 1) % frames.Count;
                    _currentFrameDurMs = ComputeFrameDurationMs(_stateKey, _frameIndex);
                    ApplyCurrentFrame();
                }
            }

            // 2. Bounce & drag tilt damping
            if (_bounceImpulse > 0.01)
            {
                _bouncePhase += dt * 16.0;
                _bounceImpulse *= Math.Exp(-dt * 6.0);
            }
            else
            {
                _bounceImpulse = 0.0;
            }

            if (!_isMouseDown)
            {
                _dragTilt *= Math.Exp(-dt * 10.0);
                _shakeScore = Math.Max(0.0, _shakeScore - dt * 120.0);
            }

            // 3. Procedural squash, stretch, sway & tilt
            double sx = 1.0, sy = 1.0, dx = 0.0, dy = 0.0, rot = _dragTilt;
            if (act.Motion == "breathe")
            {
                double b = Math.Sin(_animT * 2.1);
                sx = 1.0 + 0.020 * b;
                sy = 1.0 - 0.022 * b;
                rot += Math.Sin(_animT * 0.95) * 1.4;
            }
            else if (act.Motion == "sleep_breathe")
            {
                double b = Math.Sin(_animT * 1.35);
                sx = 1.0 + 0.034 * b;
                sy = 1.0 - 0.034 * b;
            }
            else if (act.Motion == "bounce")
            {
                double b = Math.Abs(Math.Sin(_animT * 4.8));
                dy = -6.0 * b;
                sx = 1.0 - 0.032 * b;
                sy = 1.0 + 0.038 * b;
            }
            else if (act.Motion == "type_bob")
            {
                double speed = _isTypingActive ? (_typingIntensity >= 6 ? 16.5 : 13.0) : 7.5;
                double amp = _isTypingActive ? 2.5 : 1.3;
                double b = Math.Sin(_animT * speed);
                dy = -amp * Math.Abs(b);
                sx = 1.0 + 0.020 * b;
                sy = 1.0 - 0.020 * b;
                rot += Math.Sin(_animT * (speed * 0.5)) * (_isTypingActive ? 2.2 : 1.0);
            }
            else if (act.Motion == "rock")
            {
                rot += Math.Sin(_animT * 5.6) * 5.8;
                dy = -3.0 * Math.Abs(Math.Sin(_animT * 5.6));
            }
            else if (act.Motion == "wobble")
            {
                rot += Math.Sin(_animT * 5.5) * 9.0;
            }
            else if (act.Motion == "shiver")
            {
                rot += Math.Sin(_animT * 28.0) * 2.2;
                sy = 1.0 - 0.02 * Math.Abs(Math.Sin(_animT * 9.0));
            }
            else if (act.Motion == "stomp")
            {
                double b = Math.Abs(Math.Sin(_animT * 9.5));
                dy = -4.5 * b;
                sx = 1.0 + 0.035 * (1.0 - b);
                sy = 1.0 - 0.035 * (1.0 - b);
            }
            else if (act.Motion == "walk")
            {
                double b = Math.Abs(Math.Sin(_animT * 9.0));
                dy = -4.0 * b;
                rot += Math.Sin(_animT * 9.0) * 4.5;
            }

            // 3b. Procedural micro-animations for calm states (head tilt, stretch, mini-hop, gentle sway, curious peek)
            bool supportsMicro = !_isMouseDown && (_stateKey == "idle" || _stateKey == "reading" ||
                _stateKey == "coffee" || _stateKey == "blanket" || _stateKey == "full_lounge" || _stateKey == "thumbs_up");
            if (supportsMicro)
            {
                if (_microKind.Length == 0 && now >= _nextMicroAt)
                {
                    string[] microChoices = (_stateKey == "blanket" || _stateKey == "full_lounge")
                        ? new string[] { "head_tilt", "stretch", "gentle_sway" }
                        : new string[] { "head_tilt", "stretch", "mini_hop", "gentle_sway", "peek_turn" };
                    _microKind = microChoices[_rng.Next(microChoices.Length)];
                    _microStartSec = now;
                    _microDir = _rng.Next(2) == 0 ? -1 : 1;
                    if (_microKind == "head_tilt") _microDurSec = 2.4;
                    else if (_microKind == "stretch") _microDurSec = 1.9;
                    else if (_microKind == "mini_hop") _microDurSec = 0.9;
                    else if (_microKind == "gentle_sway") _microDurSec = 3.4;
                    else if (_microKind == "peek_turn")
                    {
                        _microDurSec = 2.6;
                        _facingLeft = !_facingLeft;
                        _microFlippedTemp = true;
                        TriggerBounce(0.32);
                    }
                    _nextMicroAt = now + _microDurSec + 4.5 + _rng.NextDouble() * 5.5;
                }

                if (_microKind.Length > 0)
                {
                    double mp = (now - _microStartSec) / Math.Max(0.1, _microDurSec);
                    if (mp >= 1.0)
                    {
                        if (_microFlippedTemp)
                        {
                            _facingLeft = false;
                            _microFlippedTemp = false;
                            TriggerBounce(0.25);
                        }
                        _microKind = "";
                    }
                    else
                    {
                        double env = Math.Sin(mp * Math.PI); // Smooth 0 -> 1 -> 0 envelope
                        if (_microKind == "head_tilt")
                        {
                            rot += _microDir * 8.5 * env;
                            dy += 1.2 * env;
                        }
                        else if (_microKind == "stretch")
                        {
                            sy += 0.065 * env;
                            sx -= 0.045 * env;
                            dy -= 4.8 * env;
                        }
                        else if (_microKind == "mini_hop")
                        {
                            double hop = Math.Abs(Math.Sin(mp * Math.PI * 2.0));
                            dy -= 7.5 * hop;
                            sy += 0.045 * hop;
                            sx -= 0.035 * hop;
                        }
                        else if (_microKind == "gentle_sway")
                        {
                            double sway = Math.Sin(mp * Math.PI * 2.0) * env;
                            rot += _microDir * 5.0 * sway;
                            dx += _microDir * 4.0 * sway;
                        }
                        else if (_microKind == "peek_turn")
                        {
                            rot += _microDir * 3.5 * env;
                        }
                    }
                }

                // Subtle curious lean toward mouse cursor when hovering nearby
                try
                {
                    Point cur = GetCursorDips();
                    double petCx = Left + Width * 0.5;
                    double petCy = Top + BubbleHeadroom + _cfg.PetSize * 0.5;
                    double distX = cur.X - petCx;
                    double distY = cur.Y - petCy;
                    double dist = Math.Sqrt(distX * distX + distY * distY);
                    if (dist > 15.0 && dist < 170.0)
                    {
                        double prox = 1.0 - (dist / 170.0);
                        rot += Clamp(-4.5, 4.5, (distX / 120.0) * 4.5 * prox);
                    }
                }
                catch
                {
                }
            }

            if (_bounceImpulse > 0.01)
            {
                double imp = _bounceImpulse * Math.Sin(_bouncePhase);
                sx += 0.11 * imp;
                sy -= 0.11 * imp;
                dy -= Math.Max(0.0, -imp) * 8.0;
            }

            _scaleTransform.ScaleX = _facingLeft ? -sx : sx;
            _scaleTransform.ScaleY = sy;
            _rotateTransform.Angle = rot;
            _translateTransform.X = dx;
            _translateTransform.Y = dy;

            // 4. Walking movement along screen
            if (_stateKey == "walking" && !_isMouseDown && _cfg.AllowWalk)
            {
                Rect work = SystemParameters.WorkArea;
                double nx = Left + _walkDir * _walkSpeed;
                double minX = work.Left - SidePad + 12;
                double maxX = work.Right - Width + SidePad - 12;
                if (nx <= minX)
                {
                    nx = minX;
                    _walkDir = 1;
                    _facingLeft = false;
                }
                else if (nx >= maxX)
                {
                    nx = maxX;
                    _walkDir = -1;
                    _facingLeft = true;
                }
                Left = nx;
            }

            // 5. State particles
            if (act.Particle != "none" && _cfg.ShowParticles)
            {
                double rate = 0.72;
                if (act.Particle == "snow") rate = 0.28;
                else if (act.Particle == "zzz") rate = 0.50;
                else if (act.Particle == "steam" || act.Particle == "sparkles") rate = 1.05;
                _particleAccum += dt;
                if (_particleAccum >= rate)
                {
                    _particleAccum = 0.0;
                    SpawnParticle(act.Particle, 1);
                }
            }

            for (int i = _particles.Count - 1; i >= 0; i--)
            {
                ParticleItem p = _particles[i];
                p.Age += dt;
                if (p.Age >= p.Lifetime)
                {
                    _particleCanvas.Children.Remove(p.Visual);
                    _particles.RemoveAt(i);
                }
                else
                {
                    p.X += p.Vx * dt;
                    p.Y += p.Vy * dt;
                    double prog = p.Age / p.Lifetime;
                    if (p.IsSteam) p.X += Math.Sin(p.Age * 5.0) * 12.0 * dt;
                    if (p.IsSnow)
                    {
                        p.X += Math.Sin(p.Age * 3.0 + p.Phase) * 22.0 * dt;
                        if (p.RotateTf != null) p.RotateTf.Angle += p.RotSpeed * dt;
                    }
                    if (p.IsZzz)
                    {
                        p.X += Math.Sin(p.Age * 3.8 + p.Phase) * 16.0 * dt;
                        double sc = 0.62 + 0.78 * prog;
                        if (p.ScaleTf != null) { p.ScaleTf.ScaleX = sc; p.ScaleTf.ScaleY = sc; }
                        if (p.RotateTf != null) { p.RotateTf.Angle = Math.Sin(p.Age * 3.2 + p.Phase) * 14.0; }
                    }
                    double alpha = ((p.IsZzz || p.IsSnow) && prog < 0.15)
                        ? (prog / 0.15)
                        : (1.0 - Math.Max(0.0, (prog - 0.62) / 0.38));
                    p.Visual.Opacity = Clamp(0.0, 1.0, alpha);
                    Canvas.SetLeft(p.Visual, p.X);
                    Canvas.SetTop(p.Visual, p.Y);
                }
            }

            // 6. Bubble fade-out
            if (_bubbleBorder.Visibility == Visibility.Visible)
            {
                double rem = _bubbleUntil - now;
                if (rem <= 0)
                {
                    _bubbleBorder.Visibility = Visibility.Hidden;
                    _bubbleTail.Visibility = Visibility.Hidden;
                }
                else if (rem < 0.6)
                {
                    double a = Clamp(0.0, 1.0, rem / 0.6);
                    _bubbleBorder.Opacity = a;
                    _bubbleTail.Opacity = a;
                }
            }
        }

        // Lightweight 150ms sampler: distinguishes keyboard typing vs mouse movement without any keyboard hook
        private void OnInputSampleTick(object sender, EventArgs e)
        {
            double now = _clock.Elapsed.TotalSeconds;
            uint curTick;
            if (!NativeWin32.TryGetLastInputTick(out curTick)) return;

            NativeWin32.POINT pt;
            bool gotPt = NativeWin32.GetCursorPos(out pt);
            bool mouseMoved = false;
            if (gotPt)
            {
                if (_hasCursorPos)
                {
                    mouseMoved = (Math.Abs(pt.X - _lastCursorX) + Math.Abs(pt.Y - _lastCursorY)) > 2;
                }
                _lastCursorX = pt.X;
                _lastCursorY = pt.Y;
                _hasCursorPos = true;
            }

            bool mouseClicked = NativeWin32.IsAnyMouseButtonDown();
            if (_hasInputTick && curTick != _lastInputTick)
            {
                if (!mouseMoved && !mouseClicked)
                {
                    // Input timestamp changed while cursor stayed still and mouse buttons weren't pressed => typing!
                    _recentKeyTimes.Add(now);
                    _lastKeyEventSec = now;
                }
                else
                {
                    _lastMouseEventSec = now;
                }
            }
            _lastInputTick = curTick;
            _hasInputTick = true;

            // Prune typing timestamps older than 3.5s
            for (int i = _recentKeyTimes.Count - 1; i >= 0; i--)
            {
                if (now - _recentKeyTimes[i] > 3.5) _recentKeyTimes.RemoveAt(i);
            }
            _typingIntensity = _recentKeyTimes.Count;

            // Hysteresis: start typing on >= 2 key ticks in 3.5s; keep typing active for 4.5s after last keystroke
            bool wasTyping = _isTypingActive;
            if (_typingIntensity >= 2)
            {
                _isTypingActive = true;
            }
            else if (_isTypingActive && (now - _lastKeyEventSec) > 4.5)
            {
                _isTypingActive = false;
            }

            if (_isTypingActive && !wasTyping)
            {
                _typingBurstStartSec = now;
            }
            else if (!_isTypingActive && wasTyping)
            {
                // If user just finished a long typing burst (>= 70s), queue an imminent praise/wrist-rest care interlude
                if (_typingBurstStartSec > 0 && (now - _typingBurstStartSec) >= 70.0 &&
                    (now - _lastTypingBurstCareSec) >= 300.0 && _cfg.Mode == "smart" && _cfg.EnableCareInterludes)
                {
                    _lastTypingBurstCareSec = now;
                    _nextCareAt = Math.Min(_nextCareAt, now + 2.0);
                }
                _typingBurstStartSec = -1.0;
            }
        }

        private void OnWorkPollTick(object sender, EventArgs e)
        {
            if (_isMouseDown || _cfg.Mode == "fixed") return;

            double now = _clock.Elapsed.TotalSeconds;
            double idleSec = NativeWin32.GetIdleSeconds();

            // 1. Random mode behaves freely as before
            if (_cfg.Mode == "random")
            {
                _detectedActivityLabel = "自由随机模式";
                if (now >= _nextSwitchAt)
                {
                    SetState(ChooseRandomState(), _rng.NextDouble() < 0.35, null, -1);
                }
                return;
            }

            // 2. Real-time sync mode ("smart")
            bool isDrowsy = (idleSec >= 110.0 && idleSec < 240.0);
            bool isDeepIdle = (idleSec >= 240.0);
            bool isShortIdle = (idleSec >= 38.0 && idleSec < 110.0);
            bool isActive = (idleSec < 38.0);

            bool justReturned = false;
            if (isDeepIdle || isDrowsy)
            {
                _wasDrowsyOrDeep = true;
                if (isDeepIdle) _workStartSec = now;
            }
            else if (isActive)
            {
                if (_wasDrowsyOrDeep)
                {
                    justReturned = true;
                    _wasDrowsyOrDeep = false;
                    _workStartSec = now;
                }
            }

            double activeStreak = isActive ? Math.Max(0.0, now - _workStartSec) : 0.0;

            // Instant welcome back when returning from drowsy/sleeping
            if (justReturned)
            {
                _inCareInterlude = true;
                _overrideUntil = now + 9.0;
                _pendingSyncState = "";
                SetState("thumbs_up", false, PickNonRepeating("care_welcome", CareWelcomeBackBubbles), 9.0);
                TriggerBounce(1.0);
                return;
            }

            // Respect active override (caring interlude or user-triggered egg/manual action)
            if (now < _overrideUntil)
            {
                return;
            }
            if (_inCareInterlude)
            {
                _inCareInterlude = false;
                _pendingSyncState = "";
            }

            // Break / hydration reminder (strong health reminder every BreakMinutes)
            if (_cfg.EnableBreakReminder && isActive)
            {
                double thresh = _cfg.BreakMinutes * 60.0;
                if (activeStreak >= thresh && (now - _lastBreakRemindSec) >= thresh)
                {
                    _lastBreakRemindSec = now;
                    _inCareInterlude = true;
                    _overrideUntil = now + 14.0;
                    string msg = "已经连续专注 " + _cfg.BreakMinutes + " 分钟啦！" + PickNonRepeating("care_health", CareHealthBubbles);
                    SetState("coffee", false, msg, 14.0);
                    ScheduleNextCare(now);
                    return;
                }
            }

            // Low battery alert for laptops (unplugged & <= 20%, max once every 30 min)
            int batPct;
            if (_cfg.EnableCareInterludes && isActive && (now - _lastBatteryAlertSec) >= 1800.0 &&
                NativeWin32.TryGetLowBatteryPercent(out batPct))
            {
                _lastBatteryAlertSec = now;
                _inCareInterlude = true;
                _overrideUntil = now + 11.0;
                SetState("dizzy", false, "电量只剩 " + batPct + "% 啦，快插上充电器别让电脑饿晕哦~", 11.0);
                return;
            }

            // Read active foreground app (ignore our own pet window)
            string procName, title;
            string prevCat = _currentAppCat;
            if (NativeWin32.GetActiveWindowInfo(_selfPid, out procName, out title))
            {
                _currentAppCat = ClassifyContext(procName, title);
            }

            // Periodic rich non-repeating caring interlude while user is active
            if (_cfg.EnableCareInterludes && isActive && now >= _nextCareAt)
            {
                TriggerCareInterlude(now, false);
                return;
            }

            // Also trigger a typing-burst praise if user has been continuously typing for > 110s
            if (_cfg.EnableCareInterludes && _isTypingActive && _typingBurstStartSec > 0 &&
                (now - _typingBurstStartSec) >= 110.0 && (now - _lastTypingBurstCareSec) >= 360.0)
            {
                _lastTypingBurstCareSec = now;
                _typingBurstStartSec = now;
                TriggerCareInterlude(now, true);
                return;
            }

            // Compute desired real-time synced state
            string desiredState;
            string statusText;
            double debounceSec = 1.2;

            if (isDeepIdle)
            {
                desiredState = "sleeping";
                statusText = "长时间未操作 · 打瞌睡中";
                debounceSec = 0.0;
            }
            else if (isDrowsy)
            {
                desiredState = "blanket";
                statusText = "暂时离开 · 钻被窝等你";
                debounceSec = 0.0;
            }
            else if (isShortIdle)
            {
                // Briefly stroll once in a while when idle if walking is enabled
                if (_cfg.AllowWalk && _stateKey != "walking" && (now - _lastIdleWalkSec) >= 55.0 && _rng.NextDouble() < 0.25)
                {
                    _lastIdleWalkSec = now;
                    _overrideUntil = now + 7.5;
                    SetState("walking", false, null, 7.5);
                    _detectedActivityLabel = "稍作停歇 · 桌面散步中";
                    return;
                }
                desiredState = "idle";
                statusText = "稍作停歇 · 乖乖待机";
                debounceSec = 1.5;
            }
            else if (_isTypingActive)
            {
                desiredState = "typing";
                statusText = "正在敲键盘 · " + GetCategoryDisplayName(_currentAppCat);
                debounceSec = 0.45;
            }
            else if (_currentAppCat == "media")
            {
                if ((now - _lastMediaFlipSec) >= 210.0)
                {
                    _lastMediaFlipSec = now;
                    _mediaUseLounge = !_mediaUseLounge;
                }
                desiredState = _mediaUseLounge ? "full_lounge" : "guitar";
                statusText = "影音放松 · 陪你听歌看视频";
                debounceSec = 1.3;
            }
            else if (_currentAppCat == "game")
            {
                desiredState = "guitar";
                statusText = "游戏娱乐 · 气氛组助威";
                debounceSec = 1.5;
            }
            else if (_currentAppCat == "coding")
            {
                desiredState = "reading";
                statusText = "写代码 / 读代码";
                debounceSec = 1.4;
            }
            else if (_currentAppCat == "writing")
            {
                desiredState = "reading";
                statusText = "看文档 / 查资料";
                debounceSec = 1.4;
            }
            else if (_currentAppCat == "design")
            {
                desiredState = "reading";
                statusText = "设计创作中";
                debounceSec = 1.4;
            }
            else if (_currentAppCat == "chat")
            {
                desiredState = "idle";
                statusText = "聊天沟通中";
                debounceSec = 1.5;
            }
            else
            {
                bool browsing = (now - _lastMouseEventSec) < 9.0;
                desiredState = browsing ? "reading" : "idle";
                statusText = browsing ? "鼠标浏览桌面" : "乖乖陪伴中";
                debounceSec = 1.6;
            }

            _detectedActivityLabel = statusText;

            if (desiredState == _stateKey)
            {
                _pendingSyncState = "";
                return;
            }

            if (_pendingSyncState != desiredState)
            {
                _pendingSyncState = desiredState;
                _pendingSyncSince = now;
                if (debounceSec > 0.0) return;
            }

            if ((now - _pendingSyncSince) >= debounceSec)
            {
                _pendingSyncState = "";
                string sceneBubble = null;
                bool catChanged = (_currentAppCat != prevCat);
                if (isActive && (now - _lastSceneBubbleSec) >= 50.0 &&
                    (catChanged || desiredState == "guitar" || desiredState == "full_lounge"))
                {
                    if (_currentAppCat == "media" && (desiredState == "guitar" || desiredState == "full_lounge"))
                        sceneBubble = PickNonRepeating("scene_media", SceneMediaBubbles);
                    else if (_currentAppCat == "game")
                        sceneBubble = PickNonRepeating("scene_game", SceneGameBubbles);
                    else if (_currentAppCat == "coding" && catChanged)
                        sceneBubble = PickNonRepeating("scene_coding", SceneCodingBubbles);
                    else if (_currentAppCat == "writing" && catChanged)
                        sceneBubble = PickNonRepeating("scene_writing", SceneWritingBubbles);
                    else if (_currentAppCat == "design" && catChanged)
                        sceneBubble = PickNonRepeating("scene_design", SceneDesignBubbles);

                    if (!string.IsNullOrEmpty(sceneBubble))
                    {
                        _lastSceneBubbleSec = now;
                    }
                }
                SetState(desiredState, false, sceneBubble, 60.0);
            }
        }

        private void ScheduleNextCare(double now)
        {
            double lo, hi;
            _cfg.GetCareIntervalRange(out lo, out hi);
            _nextCareAt = now + lo + _rng.NextDouble() * (hi - lo);
        }

        private void TriggerCareInterlude(double now, bool forceTypingPraise)
        {
            ScheduleNextCare(now);
            _inCareInterlude = true;
            _pendingSyncState = "";

            DateTime dt = DateTime.Now;
            int hhmm = dt.Hour * 60 + dt.Minute;
            string dateKey = dt.ToString("yyyyMMdd");

            string careState = "thumbs_up";
            string msg = "";
            double dur = 10.5;

            if (forceTypingPraise)
            {
                careState = (_rng.NextDouble() < 0.72) ? "thumbs_up" : "coffee";
                msg = PickNonRepeating("care_typing", CareTypingBurstBubbles);
            }
            else if (hhmm >= 6 * 60 && hhmm <= 10 * 60 && _lastTimeBlockGreeted != dateKey + "_morning")
            {
                _lastTimeBlockGreeted = dateKey + "_morning";
                careState = "thumbs_up";
                msg = PickNonRepeating("care_morning", CareMorningBubbles);
            }
            else if (hhmm >= 22 * 60 + 45 || hhmm < 5 * 60)
            {
                careState = (_rng.Next(2) == 0) ? "blanket" : "sleeping";
                msg = PickNonRepeating("care_night", CareLateNightBubbles);
                dur = 11.5;
            }
            else if ((hhmm >= 11 * 60 + 30 && hhmm <= 13 * 60 + 15) && _rng.NextDouble() < 0.55)
            {
                careState = "chef";
                msg = PickNonRepeating("care_lunch", CareMealLunchBubbles);
                dur = 11.0;
            }
            else if ((hhmm >= 17 * 60 + 30 && hhmm <= 19 * 60 + 30) && _rng.NextDouble() < 0.55)
            {
                careState = "chef";
                msg = PickNonRepeating("care_dinner", CareMealDinnerBubbles);
                dur = 11.0;
            }
            else if ((hhmm >= 15 * 60 && hhmm <= 16 * 60 + 20) && _rng.NextDouble() < 0.40)
            {
                careState = "coffee";
                msg = PickNonRepeating("care_tea", CareTeaBreakBubbles);
            }
            else
            {
                // Rotate richly across health, warmth, typing praise, and playful mini-breaks
                double roll = _rng.NextDouble();
                if (roll < 0.34)
                {
                    careState = "coffee";
                    msg = PickNonRepeating("care_health", CareHealthBubbles);
                }
                else if (roll < 0.72)
                {
                    string[] warmStates = new string[] { "thumbs_up", "full_lounge", "idle" };
                    careState = warmStates[_rng.Next(warmStates.Length)];
                    msg = PickNonRepeating("care_warmth", CareWarmthBubbles);
                }
                else if (roll < 0.86 && (now - _lastKeyEventSec) < 45.0)
                {
                    careState = "thumbs_up";
                    msg = PickNonRepeating("care_typing", CareTypingBurstBubbles);
                }
                else
                {
                    List<string> playStates = new List<string>();
                    if (_cfg.AllowWalk) playStates.Add("walking");
                    playStates.Add("guitar");
                    playStates.Add("snowman");
                    playStates.Add("decorate_tree");
                    careState = playStates[_rng.Next(playStates.Count)];
                    msg = PickNonRepeating("care_playful", CarePlayfulBubbles);
                    dur = (careState == "walking") ? 8.0 : 10.0;
                }
            }

            _overrideUntil = now + dur;
            SetState(careState, false, msg, dur);
            if (_cfg.ShowParticles && careState == "thumbs_up")
            {
                SpawnParticle("heart", 2);
            }
        }

        private string GetCategoryDisplayName(string cat)
        {
            if (cat == "coding") return "写代码";
            if (cat == "writing") return "办公/文档";
            if (cat == "media") return "看视频/听歌";
            if (cat == "game") return "游戏娱乐";
            if (cat == "chat") return "聊天沟通";
            if (cat == "design") return "设计创作";
            return "日常使用";
        }

        private string ClassifyContext(string procName, string title)
        {
            string lowProc = (procName ?? "").ToLowerInvariant();
            string lowTitle = (title ?? "").ToLowerInvariant();

            // 1. Direct process-name match (fastest & most accurate)
            if (CodingProcs.Contains(lowProc)) return "coding";
            if (MediaProcs.Contains(lowProc)) return "media";
            if (GameProcs.Contains(lowProc)) return "game";
            if (ChatProcs.Contains(lowProc)) return "chat";
            if (DesignProcs.Contains(lowProc)) return "design";
            if (WritingProcs.Contains(lowProc)) return "writing";

            // 2. For browsers or generic apps, inspect window title carefully
            foreach (string kw in MediaKeywords) if (lowTitle.Contains(kw)) return "media";
            foreach (string kw in GameKeywords) if (lowTitle.Contains(kw)) return "game";
            foreach (string kw in CodingKeywords) if (lowTitle.Contains(kw)) return "coding";
            foreach (string kw in ChatKeywords) if (lowTitle.Contains(kw)) return "chat";
            foreach (string kw in WritingKeywords) if (lowTitle.Contains(kw)) return "writing";

            if (BrowserProcs.Contains(lowProc)) return "writing";
            return "general";
        }

        private string ChooseRandomState()
        {
            List<string> pool = new List<string>();
            foreach (string k in _orderedKeys)
            {
                if (!_sprites.ContainsKey(k)) continue;
                if (!_cfg.AllowWalk && k == "walking") continue;
                if (k != _stateKey) pool.Add(k);
            }
            if (pool.Count == 0) return "idle";
            return pool[_rng.Next(pool.Count)];
        }

        // ------------------------------------------------------------------
        // Mouse & Wheel Interactions (DPI-aware Win32 cursor tracking)
        // ------------------------------------------------------------------
        private Point GetCursorDips()
        {
            NativeWin32.POINT pt;
            NativeWin32.GetCursorPos(out pt);
            PresentationSource src = PresentationSource.FromVisual(this);
            if (src != null && src.CompositionTarget != null)
            {
                Matrix m = src.CompositionTarget.TransformFromDevice;
                return m.Transform(new Point(pt.X, pt.Y));
            }
            return new Point(pt.X, pt.Y);
        }

        private void OnPetMouseLeftDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount == 2)
            {
                _singleClickTimer.Stop();
                _isMouseDown = false;
                TriggerRandomNow();
                TriggerBounce(1.1);
                e.Handled = true;
                return;
            }

            _isMouseDown = true;
            _dragMoved = false;
            Point cur = GetCursorDips();
            _pressScreenX = cur.X;
            _pressScreenY = cur.Y;
            _lastScreenX = cur.X;
            _winStartLeft = Left;
            _winStartTop = Top;
            _shakeScore = 0.0;
            _petContainer.CaptureMouse();
            e.Handled = true;
        }

        private void OnPetMouseMove(object sender, MouseEventArgs e)
        {
            if (!_isMouseDown || e.LeftButton != MouseButtonState.Pressed) return;
            Point cur = GetCursorDips();
            double totalDx = cur.X - _pressScreenX;
            double totalDy = cur.Y - _pressScreenY;
            double stepDx = cur.X - _lastScreenX;
            _lastScreenX = cur.X;

            if (Math.Abs(totalDx) + Math.Abs(totalDy) > 6.0) _dragMoved = true;
            if (_dragMoved)
            {
                Left = _winStartLeft + totalDx;
                Top = _winStartTop + totalDy;

                double targetTilt = Clamp(-18.0, 18.0, -stepDx * 0.9);
                _dragTilt = _dragTilt * 0.7 + targetTilt * 0.3;

                _shakeScore += Math.Abs(stepDx);
                if (_shakeScore > 420.0 && _stateKey != "dizzy")
                {
                    _shakeScore = 0.0;
                    _overrideUntil = _clock.Elapsed.TotalSeconds + 9.0;
                    SetState("dizzy", false, "别晃啦好晕好晕~转圈圈啦！", 9.0);
                }
            }
        }

        private void OnPetMouseLeftUp(object sender, MouseButtonEventArgs e)
        {
            if (!_isMouseDown) return;
            _isMouseDown = false;
            if (_petContainer.IsMouseCaptured) _petContainer.ReleaseMouseCapture();

            if (_dragMoved)
            {
                TriggerBounce(0.9);
                _cfg.PosX = Left;
                _cfg.PosY = Top;
                _cfg.Save(_configPath);
            }
            else
            {
                _singleClickTimer.Stop();
                _singleClickTimer.Start();
            }
            e.Handled = true;
        }

        private void OnSingleClickTimerTick(object sender, EventArgs e)
        {
            _singleClickTimer.Stop();
            double now = _clock.Elapsed.TotalSeconds;
            for (int i = _recentClicks.Count - 1; i >= 0; i--)
            {
                if (now - _recentClicks[i] > 3.2) _recentClicks.RemoveAt(i);
            }
            _recentClicks.Add(now);

            if (_recentClicks.Count >= 5)
            {
                _recentClicks.Clear();
                string react = _rng.Next(2) == 0 ? "angry" : "crying";
                _overrideUntil = now + 9.0;
                SetState(react, true, null, 9.0);
                TriggerBounce(1.2);
                return;
            }

            TriggerBounce(0.95);
            SpawnParticle("heart", 3);
            if (_stateKey == "sleeping" || _stateKey == "dizzy" || _stateKey == "crying" || _stateKey == "angry")
            {
                _overrideUntil = now + 8.0;
                SetState("idle", false, "被你摸摸头就满血复活啦~", 8.0);
            }
            else
            {
                ShowBubble(PickNonRepeating("pat_bubbles", PatBubbles), 3.6);
            }
        }

        private void OnPetMouseWheel(object sender, MouseWheelEventArgs e)
        {
            int step = e.Delta > 0 ? 12 : -12;
            int ns = Math.Max(96, Math.Min(300, _cfg.PetSize + step));
            if (ns != _cfg.PetSize)
            {
                _cfg.PetSize = ns;
                UpdateLayoutGeometry(false);
                _cfg.Save(_configPath);
            }
        }

        private void OnPetMouseRightUp(object sender, MouseButtonEventArgs e)
        {
            ContextMenu menu = BuildWpfMenu();
            menu.PlacementTarget = _petContainer;
            menu.IsOpen = true;
            e.Handled = true;
        }

        private ContextMenu BuildWpfMenu()
        {
            ContextMenu menu = new ContextMenu();
            menu.FontFamily = new FontFamily("Microsoft YaHei UI");
            menu.FontSize = 12.5;

            // Live sync status indicator
            MenuItem statusItem = new MenuItem();
            statusItem.Header = "当前联动：" + _detectedActivityLabel;
            statusItem.IsEnabled = false;
            menu.Items.Add(statusItem);
            menu.Items.Add(new Separator());

            // 1. Switch Action
            MenuItem actMenu = new MenuItem();
            actMenu.Header = "切换龙石动作";
            foreach (string key in _orderedKeys)
            {
                if (!_sprites.ContainsKey(key)) continue;
                string capturedKey = key;
                MenuItem item = new MenuItem();
                item.Header = _actions[key].Label;
                item.IsCheckable = true;
                item.IsChecked = (_stateKey == key);
                item.Click += delegate(object s, RoutedEventArgs ev) { ManualSelectState(capturedKey); };
                actMenu.Items.Add(item);
            }
            menu.Items.Add(actMenu);

            MenuItem careNowItem = new MenuItem();
            careNowItem.Header = "来一句暖心关怀";
            careNowItem.Click += delegate(object s, RoutedEventArgs ev) { TriggerCareInterlude(_clock.Elapsed.TotalSeconds, false); };
            menu.Items.Add(careNowItem);

            MenuItem randItem = new MenuItem();
            randItem.Header = "随机换一个动作";
            randItem.Click += delegate(object s, RoutedEventArgs ev) { TriggerRandomNow(); };
            menu.Items.Add(randItem);
            menu.Items.Add(new Separator());

            // 2. Behavior Mode
            MenuItem modeMenu = new MenuItem();
            modeMenu.Header = "切换模式";
            AddChoiceItem(modeMenu, "实时动作同步模式（推荐）", _cfg.Mode == "smart", delegate() { SetMode("smart"); });
            AddChoiceItem(modeMenu, "自由随机切换模式", _cfg.Mode == "random", delegate() { SetMode("random"); });
            AddChoiceItem(modeMenu, "固定当前动作不切换", _cfg.Mode == "fixed", delegate() { SetMode("fixed"); });
            menu.Items.Add(modeMenu);

            // 3. Switch / Care Frequency
            MenuItem spdMenu = new MenuItem();
            spdMenu.Header = "关怀穿插与切换频率";
            AddChoiceItem(spdMenu, "活泼（约 4~6 分钟关怀一次）", _cfg.SwitchSpeed == "fast", delegate() { _cfg.SwitchSpeed = "fast"; ScheduleNextCare(_clock.Elapsed.TotalSeconds); _cfg.Save(_configPath); });
            AddChoiceItem(spdMenu, "正常（约 6~11 分钟关怀一次）", _cfg.SwitchSpeed == "normal", delegate() { _cfg.SwitchSpeed = "normal"; ScheduleNextCare(_clock.Elapsed.TotalSeconds); _cfg.Save(_configPath); });
            AddChoiceItem(spdMenu, "悠闲（约 11~17 分钟关怀一次）", _cfg.SwitchSpeed == "relaxed", delegate() { _cfg.SwitchSpeed = "relaxed"; ScheduleNextCare(_clock.Elapsed.TotalSeconds); _cfg.Save(_configPath); });
            menu.Items.Add(spdMenu);

            // 4. Size
            MenuItem szMenu = new MenuItem();
            szMenu.Header = "宠物大小（也可滚轮缩放）";
            AddChoiceItem(szMenu, "小巧 (120px)", Math.Abs(_cfg.PetSize - 120) < 12, delegate() { SetSize(120); });
            AddChoiceItem(szMenu, "标准 (168px)", Math.Abs(_cfg.PetSize - 168) < 12, delegate() { SetSize(168); });
            AddChoiceItem(szMenu, "偏大 (216px)", Math.Abs(_cfg.PetSize - 216) < 12, delegate() { SetSize(216); });
            AddChoiceItem(szMenu, "超大 (264px)", Math.Abs(_cfg.PetSize - 264) < 12, delegate() { SetSize(264); });
            menu.Items.Add(szMenu);

            // 5. Opacity
            MenuItem opMenu = new MenuItem();
            opMenu.Header = "透明度";
            AddChoiceItem(opMenu, "100% 不透明", Math.Abs(_cfg.Opacity - 1.0) < 0.05, delegate() { SetOpacity(1.0); });
            AddChoiceItem(opMenu, "85% 轻透", Math.Abs(_cfg.Opacity - 0.85) < 0.05, delegate() { SetOpacity(0.85); });
            AddChoiceItem(opMenu, "70% 半透明", Math.Abs(_cfg.Opacity - 0.70) < 0.05, delegate() { SetOpacity(0.70); });
            menu.Items.Add(opMenu);
            menu.Items.Add(new Separator());

            // 6. Toggles
            AddToggleItem(menu, "戴上圣诞帽", _cfg.SantaHat, delegate(bool c)
            {
                _cfg.SantaHat = c;
                UpdateHatLayout();
                _cfg.Save(_configPath);
                RebuildTrayMenu();
                ShowBubble(c ? "圣诞快乐！龙石戴上圣诞帽啦~" : "先摘下圣诞帽凉快一下~", 3.5);
            });
            AddToggleItem(menu, "允许桌面自动散步", _cfg.AllowWalk, delegate(bool c)
            {
                _cfg.AllowWalk = c;
                if (!c && _stateKey == "walking") SetState("idle", false, null, -1);
                _cfg.Save(_configPath);
            });
            AddToggleItem(menu, "显示对话气泡", _cfg.ShowBubbles, delegate(bool c)
            {
                _cfg.ShowBubbles = c;
                if (!c) { _bubbleBorder.Visibility = Visibility.Hidden; _bubbleTail.Visibility = Visibility.Hidden; }
                _cfg.Save(_configPath);
            });
            AddToggleItem(menu, "显示特效粒子", _cfg.ShowParticles, delegate(bool c)
            {
                _cfg.ShowParticles = c;
                if (!c) { _particleCanvas.Children.Clear(); _particles.Clear(); }
                _cfg.Save(_configPath);
            });
            AddToggleItem(menu, "穿插暖心关怀互动", _cfg.EnableCareInterludes, delegate(bool c)
            {
                _cfg.EnableCareInterludes = c;
                if (c) ScheduleNextCare(_clock.Elapsed.TotalSeconds);
                _cfg.Save(_configPath);
                ShowBubble(c ? "好哒，我会在陪你的间隙不时关心你哦~" : "已关闭定时暖心关怀，我会安静同步陪伴~", 3.6);
            });
            AddToggleItem(menu, "久坐喝水提醒（每" + _cfg.BreakMinutes + "分钟）", _cfg.EnableBreakReminder, delegate(bool c)
            {
                _cfg.EnableBreakReminder = c;
                _cfg.Save(_configPath);
            });
            AddToggleItem(menu, "窗口置顶显示", _cfg.AlwaysOnTop, delegate(bool c)
            {
                _cfg.AlwaysOnTop = c;
                Topmost = c;
                _cfg.Save(_configPath);
            });

            menu.Items.Add(new Separator());

            MenuItem resetItem = new MenuItem();
            resetItem.Header = "回到右下角默认位置";
            resetItem.Click += delegate(object s, RoutedEventArgs ev) { ResetPosition(); };
            menu.Items.Add(resetItem);

            MenuItem quitItem = new MenuItem();
            quitItem.Header = "退出龙石宠物";
            quitItem.Click += delegate(object s, RoutedEventArgs ev) { QuitApp(); };
            menu.Items.Add(quitItem);

            return menu;
        }

        private void AddChoiceItem(MenuItem parent, string label, bool isChecked, Action onClick)
        {
            MenuItem mi = new MenuItem();
            mi.Header = label;
            mi.IsCheckable = true;
            mi.IsChecked = isChecked;
            mi.Click += delegate(object s, RoutedEventArgs ev) { onClick(); };
            parent.Items.Add(mi);
        }

        private void AddToggleItem(ContextMenu parent, string label, bool isChecked, Action<bool> onToggle)
        {
            MenuItem mi = new MenuItem();
            mi.Header = label;
            mi.IsCheckable = true;
            mi.IsChecked = isChecked;
            mi.Click += delegate(object s, RoutedEventArgs ev) { onToggle(mi.IsChecked); };
            parent.Items.Add(mi);
        }

        private void ManualSelectState(string key)
        {
            _cfg.FixedState = key;
            _cfg.Save(_configPath);
            _overrideUntil = _clock.Elapsed.TotalSeconds + 15.0;
            SetState(key, true, null, 15.0);
        }

        private void TriggerRandomNow()
        {
            _overrideUntil = _clock.Elapsed.TotalSeconds + 12.0;
            SetState(ChooseRandomState(), true, null, 12.0);
        }

        private void SetMode(string mode)
        {
            _cfg.Mode = mode;
            if (mode == "fixed")
            {
                _cfg.FixedState = _stateKey;
                ShowBubble("好哒，我就保持这个姿势不动啦~", 3.2);
            }
            else if (mode == "smart")
            {
                ShowBubble("实时动作同步开启！我会跟着你的操作变身并穿插关心你~", 4.0);
                _overrideUntil = 0.0;
                _inCareInterlude = false;
                _pendingSyncState = "";
                ScheduleNextCare(_clock.Elapsed.TotalSeconds);
            }
            else
            {
                ShowBubble("自由随机模式开启！", 3.0);
                _overrideUntil = 0.0;
                _nextSwitchAt = _clock.Elapsed.TotalSeconds + 5.0;
            }
            _cfg.Save(_configPath);
        }

        private void SetSize(int sz)
        {
            _cfg.PetSize = sz;
            UpdateLayoutGeometry(false);
            _cfg.Save(_configPath);
        }

        private void SetOpacity(double op)
        {
            _cfg.Opacity = op;
            Opacity = op;
            _cfg.Save(_configPath);
        }

        private void ResetPosition()
        {
            _cfg.PosX = -1;
            _cfg.PosY = -1;
            UpdateLayoutGeometry(true);
            _cfg.Save(_configPath);
            TriggerBounce(0.9);
        }

        private void QuitApp()
        {
            _cfg.PosX = Left;
            _cfg.PosY = Top;
            _cfg.Save(_configPath);
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
                _trayIcon = null;
            }
            Application.Current.Shutdown();
        }

        protected override void OnClosed(EventArgs e)
        {
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
                _trayIcon = null;
            }
            base.OnClosed(e);
        }

        private static double Clamp(double lo, double hi, double val)
        {
            if (val < lo) return lo;
            if (val > hi) return hi;
            return val;
        }
    }

    public static class Program
    {
        [STAThread]
        public static void Main()
        {
            try
            {
                Application app = new Application();
                app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                PetWindow win = new PetWindow();
                win.Show();
                app.Run();
            }
            catch (Exception ex)
            {
                try
                {
                    string logPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "error.log");
                    File.WriteAllText(logPath, ex.ToString(), Encoding.UTF8);
                }
                catch
                {
                }
                MessageBox.Show("龙石桌面宠物启动失败：\n\n" + ex.Message, "龙石桌面宠物", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
