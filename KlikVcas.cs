using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Klik včas")]
[assembly: AssemblyDescription("Plánovač kliknutí myší")]
[assembly: AssemblyCompany("Domek")]
[assembly: AssemblyProduct("Klik včas")]
[assembly: AssemblyVersion("2.0.0.0")]
[assembly: AssemblyFileVersion("2.0.0.0")]

namespace KlikVcas
{
    static class AppInfo
    {
        public const string Name = "Klik včas";
        public const string Version = "2.0.0";

        public static Icon CreateIcon()
        {
            using (Stream st = Assembly.GetExecutingAssembly().GetManifestResourceStream("KlikVcas.ico"))
            {
                return st != null ? new Icon(st) : (Icon)SystemIcons.Application.Clone();
            }
        }
    }

    // ===================================================================
    //  Windows API
    // ===================================================================
    static class NativeMethods
    {
        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool SetCursorPos(int X, int Y);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

        [DllImport("user32.dll")]
        public static extern bool SetProcessDPIAware();

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool LockWorkStation();

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint crKey, byte bAlpha, uint dwFlags);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern uint SetThreadExecutionState(uint esFlags);

        [DllImport("dwmapi.dll")]
        public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        public const uint SWP_NOACTIVATE = 0x0010;
        public const uint SWP_SHOWWINDOW = 0x0040;
        public const uint LWA_ALPHA = 0x00000002;

        public const uint ES_CONTINUOUS = 0x80000000;
        public const uint ES_SYSTEM_REQUIRED = 0x00000001;
        public const uint ES_DISPLAY_REQUIRED = 0x00000002;

        public const int WM_HOTKEY = 0x0312;

        public const int WS_EX_LAYERED = 0x80000;
        public const int WS_EX_TRANSPARENT = 0x20;
        public const int WS_EX_TOOLWINDOW = 0x80;
        public const int WS_EX_NOACTIVATE = 0x08000000;

        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private const int DWMWA_CAPTION_COLOR = 35;
        private const int DWMWA_TEXT_COLOR = 36;

        private const int INPUT_MOUSE = 0;
        private const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
        private const uint MOUSEEVENTF_LEFTUP = 0x0004;

        [StructLayout(LayoutKind.Sequential)]
        public struct INPUT
        {
            public int type;
            public MOUSEINPUT mi;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct MOUSEINPUT
        {
            public int dx;
            public int dy;
            public uint mouseData;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        public static bool ClickAt(int x, int y)
        {
            // Re-position right before the click so a moved mouse cannot redirect it
            if (!SetCursorPos(x, y)) return false;

            INPUT[] inputs = new INPUT[2];
            inputs[0].type = INPUT_MOUSE;
            inputs[0].mi.dwFlags = MOUSEEVENTF_LEFTDOWN;
            inputs[1].type = INPUT_MOUSE;
            inputs[1].mi.dwFlags = MOUSEEVENTF_LEFTUP;
            return SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(INPUT))) == inputs.Length;
        }

        // Title bar in the colours of the theme. Unsupported attributes just return an error code.
        public static void StyleCaption(IntPtr handle, bool dark, Color back, Color text)
        {
            try
            {
                int d = dark ? 1 : 0;
                DwmSetWindowAttribute(handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref d, 4);
                int b = ColorTranslator.ToWin32(back);
                DwmSetWindowAttribute(handle, DWMWA_CAPTION_COLOR, ref b, 4);
                int t = ColorTranslator.ToWin32(text);
                DwmSetWindowAttribute(handle, DWMWA_TEXT_COLOR, ref t, 4);
            }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
        }
    }

    // ===================================================================
    //  Dates, texts, Czech public holidays
    // ===================================================================
    static class Cz
    {
        public static readonly string[] DayShort = { "Po", "Út", "St", "Čt", "Pá", "So", "Ne" };
        private static readonly string[] DayLong = { "pondělí", "úterý", "středa", "čtvrtek", "pátek", "sobota", "neděle" };
        private static readonly string[] MonthNom = { "Leden", "Únor", "Březen", "Duben", "Květen", "Červen", "Červenec", "Srpen", "Září", "Říjen", "Listopad", "Prosinec" };
        private static readonly string[] MonthGen = { "ledna", "února", "března", "dubna", "května", "června", "července", "srpna", "září", "října", "listopadu", "prosince" };

        private static readonly Regex TimeRegex =
            new Regex(@"^(\d{1,2})(?::?(\d{2}))?(?::(\d{2})(?:[.,](\d{1,3}))?)?$", RegexOptions.Compiled);

        // 0 = Monday
        public static int DayIndex(DateTime d) { return ((int)d.DayOfWeek + 6) % 7; }

        public static string Month(DateTime d) { return MonthNom[d.Month - 1] + " " + d.Year; }

        public static string LongDate(DateTime d)
        {
            return DayLong[DayIndex(d)] + " " + d.Day + ". " + MonthGen[d.Month - 1];
        }

        public static string RelDay(DateTime d)
        {
            int diff = (d.Date - DateTime.Today).Days;
            if (diff == 0) return "dnes";
            if (diff == 1) return "zítra";
            if (diff == -1) return "včera";
            string s = DayShort[DayIndex(d)].ToLowerInvariant() + " " + d.Day + ". " + d.Month + ".";
            return d.Year == DateTime.Today.Year ? s : s + " " + d.Year;
        }

        public static string Cap(string s)
        {
            return string.IsNullOrEmpty(s) ? s : char.ToUpper(s[0]) + s.Substring(1);
        }

        public static string Count(int n, string one, string few, string many)
        {
            return n + " " + (n == 1 ? one : (n >= 2 && n <= 4 ? few : many));
        }

        public static string Time(TimeSpan t)
        {
            string s = string.Format("{0:D2}:{1:D2}", t.Hours, t.Minutes);
            if (t.Milliseconds != 0) return s + string.Format(":{0:D2}.{1:D3}", t.Seconds, t.Milliseconds);
            return t.Seconds != 0 ? s + string.Format(":{0:D2}", t.Seconds) : s;
        }

        // Accepts 15:00, 7:30, 730, 15, 15:00:05 and 15:00:05.250
        public static bool TryTime(string input, out TimeSpan time)
        {
            time = TimeSpan.Zero;
            Match m = TimeRegex.Match((input ?? "").Trim());
            if (!m.Success) return false;
            int h = int.Parse(m.Groups[1].Value);
            int mi = m.Groups[2].Success ? int.Parse(m.Groups[2].Value) : 0;
            int s = m.Groups[3].Success ? int.Parse(m.Groups[3].Value) : 0;
            int ms = m.Groups[4].Success ? int.Parse(m.Groups[4].Value.PadRight(3, '0')) : 0;
            if (h > 23 || mi > 59 || s > 59) return false;
            time = new TimeSpan(0, h, mi, s, ms);
            return true;
        }

        public static string Countdown(TimeSpan t)
        {
            if (t < TimeSpan.Zero) t = TimeSpan.Zero;
            string s = string.Format("{0:D2}:{1:D2}:{2:D2}", t.Hours, t.Minutes, t.Seconds);
            return t.Days > 0 ? t.Days + " d  " + s : s;
        }

        // Name of the Czech public holiday, or null
        public static string Holiday(DateTime d)
        {
            switch (d.Month * 100 + d.Day)
            {
                case 101: return "Nový rok";
                case 501: return "Svátek práce";
                case 508: return "Den vítězství";
                case 705: return "Cyril a Metoděj";
                case 706: return "Mistr Jan Hus";
                case 928: return "Den české státnosti";
                case 1028: return "Vznik ČSR";
                case 1117: return "Den boje za svobodu";
                case 1224: return "Štědrý den";
                case 1225: return "1. svátek vánoční";
                case 1226: return "2. svátek vánoční";
            }
            if (d.Month == 3 || d.Month == 4)
            {
                DateTime easter = EasterSunday(d.Year);
                if (d.Date == easter.AddDays(-2)) return "Velký pátek";
                if (d.Date == easter.AddDays(1)) return "Velikonoční pondělí";
            }
            return null;
        }

        private static DateTime EasterSunday(int y)
        {
            int a = y % 19, b = y / 100, c = y % 100;
            int d = b / 4, e = b % 4, f = (b + 8) / 25, g = (b - f + 1) / 3;
            int h = (19 * a + b - d - g + 15) % 30;
            int i = c / 4, k = c % 4;
            int l = (32 + 2 * e + 2 * i - h - k) % 7;
            int m = (a + 11 * h + 22 * l) / 451;
            int n = h + l - 7 * m + 114;
            return new DateTime(y, n / 31, n % 31 + 1);
        }
    }

    // ===================================================================
    //  Planned click
    // ===================================================================
    public enum RepeatKind { Dates = 0, Daily = 1, Workdays = 2, Weekly = 3 }

    public class ClickPlan
    {
        public string Id = Guid.NewGuid().ToString("N").Substring(0, 12);
        public string Name = "";
        public TimeSpan Time;
        public int X;
        public int Y;
        public int Count = 1;
        public int IntervalMs = 100;
        public int JitterSec;
        public bool JitterBefore;
        public RepeatKind Repeat = RepeatKind.Dates;
        public int DayMask;                       // Weekly: bit 0 = Monday
        public SortedSet<DateTime> Dates = new SortedSet<DateTime>();
        public SortedSet<DateTime> Skip = new SortedSet<DateTime>();
        public bool Enabled = true;
        public bool Quick;                        // created by a quick action, removed when finished
        public DateTime LastRun = DateTime.MinValue;    // last day already handled
        public DateTime ActiveFrom = DateTime.MinValue; // not stored: ignore anything planned before this moment

        public string Title
        {
            get { return string.IsNullOrEmpty(Name) ? "Klik " + Cz.Time(Time) : Name; }
        }

        public ClickPlan Clone()
        {
            ClickPlan p = (ClickPlan)MemberwiseClone();
            p.Dates = new SortedSet<DateTime>(Dates);
            p.Skip = new SortedSet<DateTime>(Skip);
            return p;
        }

        // Does the pattern hit this day? (regardless of Enabled and Skip)
        public bool Matches(DateTime day, AppSettings s)
        {
            if (Repeat == RepeatKind.Dates) return Dates.Contains(day);
            if (s.DaysOff.Contains(day)) return false;
            if (Repeat == RepeatKind.Daily) return true;
            if (s.SkipHolidays && Cz.Holiday(day) != null) return false;
            int idx = Cz.DayIndex(day);
            return Repeat == RepeatKind.Workdays ? idx < 5 : (DayMask & (1 << idx)) != 0;
        }

        public bool RunsOn(DateTime day, AppSettings s)
        {
            return Enabled && !Skip.Contains(day) && Matches(day, s);
        }

        // First planned day whose time is later than "from" and which was not handled yet
        public DateTime? NextDay(DateTime from, AppSettings s)
        {
            if (!Enabled) return null;
            if (Repeat == RepeatKind.Dates)
            {
                foreach (DateTime d in Dates)
                    if (d + Time > from && d > LastRun && !Skip.Contains(d)) return d;
                return null;
            }
            DateTime day = from.Date;
            for (int i = 0; i < 400; i++, day = day.AddDays(1))
                if (day + Time > from && day > LastRun && RunsOn(day, s)) return day;
            return null;
        }

        public bool IsFinished
        {
            get
            {
                if (Repeat != RepeatKind.Dates) return false;
                if (Dates.Count == 0 || Dates.Max <= LastRun) return true;
                return (Dates.Max + Time).AddSeconds((JitterBefore ? 0 : JitterSec) + 5) < DateTime.Now;
            }
        }

        public string RepeatText
        {
            get
            {
                if (Repeat == RepeatKind.Daily) return "denně";
                if (Repeat == RepeatKind.Workdays) return "Po–Pá";
                if (Repeat == RepeatKind.Weekly)
                {
                    List<string> l = new List<string>();
                    for (int i = 0; i < 7; i++) if ((DayMask & (1 << i)) != 0) l.Add(Cz.DayShort[i]);
                    return string.Join(", ", l.ToArray());
                }
                if (Dates.Count == 1) return Cz.RelDay(Dates.Min);
                return Cz.Count(Dates.Count, "den", "dny", "dnů");
            }
        }

        public string Details
        {
            get
            {
                string s = "X " + X + ", Y " + Y;
                if (Count > 1) s += "  ·  " + Count + "× po " + IntervalMs + " ms";
                if (JitterSec > 0) s += "  ·  náhodně až o " + JitterSec + " s " + (JitterBefore ? "dřív" : "později");
                return s;
            }
        }

        private static string DatesToText(SortedSet<DateTime> set)
        {
            List<string> l = new List<string>();
            foreach (DateTime d in set) l.Add(d.ToString("yyyyMMdd", CultureInfo.InvariantCulture));
            return string.Join(",", l.ToArray());
        }

        public static void TextToDates(string text, SortedSet<DateTime> set)
        {
            foreach (string part in text.Split(','))
            {
                DateTime d;
                if (DateTime.TryParseExact(part, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) set.Add(d);
            }
        }

        public static string SetToText(SortedSet<DateTime> set) { return DatesToText(set); }

        public string Serialize()
        {
            CultureInfo ci = CultureInfo.InvariantCulture;
            return string.Join("|", new string[]
            {
                Id, Uri.EscapeDataString(Name), ((long)Time.TotalMilliseconds).ToString(ci),
                X.ToString(ci), Y.ToString(ci), Count.ToString(ci), IntervalMs.ToString(ci),
                JitterSec.ToString(ci), JitterBefore ? "1" : "0", ((int)Repeat).ToString(ci), DayMask.ToString(ci),
                Enabled ? "1" : "0", Quick ? "1" : "0", LastRun.ToString("yyyyMMdd", ci),
                DatesToText(Dates), DatesToText(Skip)
            });
        }

        public static ClickPlan Parse(string text)
        {
            string[] f = text.Split('|');
            if (f.Length < 16) return null;
            CultureInfo ci = CultureInfo.InvariantCulture;
            try
            {
                ClickPlan p = new ClickPlan();
                p.Id = f[0];
                p.Name = Uri.UnescapeDataString(f[1]);
                p.Time = TimeSpan.FromMilliseconds(Math.Max(0, Math.Min(86399999, long.Parse(f[2], ci))));
                p.X = int.Parse(f[3], ci);
                p.Y = int.Parse(f[4], ci);
                p.Count = Math.Max(1, Math.Min(1000, int.Parse(f[5], ci)));
                p.IntervalMs = Math.Max(10, Math.Min(60000, int.Parse(f[6], ci)));
                p.JitterSec = Math.Max(0, Math.Min(86400, int.Parse(f[7], ci)));
                p.JitterBefore = f[8] == "1";
                p.Repeat = (RepeatKind)Math.Max(0, Math.Min(3, int.Parse(f[9], ci)));
                p.DayMask = int.Parse(f[10], ci) & 127;
                p.Enabled = f[11] == "1";
                p.Quick = f[12] == "1";
                p.LastRun = DateTime.ParseExact(f[13], "yyyyMMdd", ci);
                TextToDates(f[14], p.Dates);
                TextToDates(f[15], p.Skip);
                return p;
            }
            catch (FormatException) { return null; }
            catch (OverflowException) { return null; }
        }
    }

    // ===================================================================
    //  Settings (%AppData%\KlikVcas\config.ini)
    // ===================================================================
    public class AppSettings
    {
        public int ThemeIndex = -1;       // -1 = follow Windows
        public string FooterQuote = "Kliká přesně, když má";
        public bool ShowFooterQuote = true;
        public int MiniTimerCorner = 0;   // 0=bottom-right, 1=top-right, 2=bottom-left, 3=top-left, 4=top-center
        public bool ShowMiniTimer = true;

        public string HotkeyName = "F8";
        public int PreMoveMs = 20;
        public int JitterMaxSec = 0;      // default for new clicks
        public int PostPlanAction = 0;    // 0=none, 1=tray, 2=sound, 3=lock, 4=exit

        public bool TopMost = false;
        public bool KeepAwake = false;
        public bool KeepAwakeWithPlanner = true;
        public bool SkipHolidays = true;
        public bool HideAfterQuick = true;
        public bool Notify = true;
        public bool AutoStartPlanner = false;

        public string LastTime = "15:00";
        public int LastX = 352;
        public int LastY = 334;

        public bool QuickReady = false;
        public int LeaveX = 352;
        public int LeaveY = 334;
        public string LeaveTime = "15:00";
        public int LeaveJitter = 20;
        public int ArriveX = 352;
        public int ArriveY = 334;
        public string ArriveTime = "07:30";
        public int ArriveJitter = 20;

        public readonly SortedSet<DateTime> DaysOff = new SortedSet<DateTime>();
        public readonly List<ClickPlan> Plans = new List<ClickPlan>();

        public static readonly string[] MiniTimerCornerNames = { "Vpravo dole", "Vpravo nahoře", "Vlevo dole", "Vlevo nahoře", "Uprostřed nahoře" };
        public static readonly string[] PostPlanActionNames = { "Nic", "Schovat okno do traye", "Zvukový signál", "Zamknout počítač", "Ukončit aplikaci" };
        public static readonly string[] HotkeyOptions = { "F6", "F7", "F8", "F9", "F10" };
        private static readonly string Root = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        public static readonly string Dir = Path.Combine(Root, "KlikVcas");
        private static readonly string FilePath = Path.Combine(Dir, "config.ini");

        public string SaveError;

        public Keys HotkeyKey
        {
            get { return (Keys)Enum.Parse(typeof(Keys), HotkeyName); }
        }

        public bool IsWorkday(DateTime d)
        {
            return Cz.DayIndex(d) < 5 && !DaysOff.Contains(d.Date) && !(SkipHolidays && Cz.Holiday(d) != null);
        }

        public static AppSettings Load()
        {
            AppSettings s = new AppSettings();
            try
            {
                if (!File.Exists(FilePath)) return s;

                Dictionary<string, string> map = new Dictionary<string, string>();
                foreach (string raw in File.ReadAllLines(FilePath))
                {
                    int eq = raw.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = raw.Substring(0, eq).Trim();
                    string v = raw.Substring(eq + 1).Trim();
                    if (k == "Plan")
                    {
                        ClickPlan p = ClickPlan.Parse(v);
                        if (p != null) s.Plans.Add(p);
                    }
                    else map[k] = v;
                }
                s.Apply(map);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return s;
        }

        private void Apply(Dictionary<string, string> m)
        {
            Int(m, "ThemeIndex", ref ThemeIndex, -1, ThemePalette.All.Length - 1);
            Str(m, "FooterQuote", ref FooterQuote);
            Bool(m, "ShowFooterQuote", ref ShowFooterQuote);
            Int(m, "MiniTimerCorner", ref MiniTimerCorner, 0, MiniTimerCornerNames.Length - 1);
            Bool(m, "ShowMiniTimer", ref ShowMiniTimer);
            Str(m, "HotkeyName", ref HotkeyName);
            if (Array.IndexOf(HotkeyOptions, HotkeyName) < 0) HotkeyName = "F8";
            Int(m, "PreMoveMs", ref PreMoveMs, 0, 100);
            Int(m, "JitterMaxSec", ref JitterMaxSec, 0, 86400);
            Int(m, "PostPlanAction", ref PostPlanAction, 0, PostPlanActionNames.Length - 1);
            Bool(m, "TopMost", ref TopMost);
            Bool(m, "KeepAwake", ref KeepAwake);
            // v1.x stored both switches even when they were not meant to be restored
            if (Is(m, "RememberTopMost", "False")) TopMost = false;
            if (Is(m, "RememberKeepAwake", "False")) KeepAwake = false;
            Bool(m, "KeepAwakeWithPlanner", ref KeepAwakeWithPlanner);
            Bool(m, "SkipHolidays", ref SkipHolidays);
            Bool(m, "HideAfterQuick", ref HideAfterQuick);
            Bool(m, "Notify", ref Notify);
            Bool(m, "AutoStartPlanner", ref AutoStartPlanner);
            Time(m, "Time", ref LastTime);
            Int(m, "X", ref LastX, -20000, 20000);
            Int(m, "Y", ref LastY, -20000, 20000);
            Bool(m, "SimpleWizardDone", ref QuickReady);
            Int(m, "SimpleLeaveX", ref LeaveX, -20000, 20000);
            Int(m, "SimpleLeaveY", ref LeaveY, -20000, 20000);
            Time(m, "SimpleLeaveTime", ref LeaveTime);
            Int(m, "SimpleJitterSec", ref LeaveJitter, 0, 86400);
            Int(m, "SimpleArriveX", ref ArriveX, -20000, 20000);
            Int(m, "SimpleArriveY", ref ArriveY, -20000, 20000);
            Time(m, "SimpleArriveTime", ref ArriveTime);
            Int(m, "SimpleArriveJitterSec", ref ArriveJitter, 0, 86400);
            string off;
            if (m.TryGetValue("DaysOff", out off)) ClickPlan.TextToDates(off, DaysOff);
        }

        private static bool Is(Dictionary<string, string> m, string k, string value)
        {
            string v;
            return m.TryGetValue(k, out v) && v == value;
        }

        private static void Str(Dictionary<string, string> m, string k, ref string f)
        {
            string v;
            if (m.TryGetValue(k, out v)) f = v;
        }

        private static void Int(Dictionary<string, string> m, string k, ref int f, int min, int max)
        {
            string v;
            int i;
            if (m.TryGetValue(k, out v) && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out i))
                f = Math.Max(min, Math.Min(max, i));
        }

        private static void Bool(Dictionary<string, string> m, string k, ref bool f)
        {
            string v;
            bool b;
            if (m.TryGetValue(k, out v) && bool.TryParse(v, out b)) f = b;
        }

        private static void Time(Dictionary<string, string> m, string k, ref string f)
        {
            string v;
            TimeSpan t;
            if (m.TryGetValue(k, out v) && Cz.TryTime(v, out t)) f = Cz.Time(t);
        }

        public bool Save()
        {
            CultureInfo ci = CultureInfo.InvariantCulture;
            List<string> l = new List<string>();
            l.Add("ThemeIndex=" + ThemeIndex.ToString(ci));
            l.Add("FooterQuote=" + (FooterQuote ?? "").Replace("\r", " ").Replace("\n", " "));
            l.Add("ShowFooterQuote=" + ShowFooterQuote);
            l.Add("MiniTimerCorner=" + MiniTimerCorner.ToString(ci));
            l.Add("ShowMiniTimer=" + ShowMiniTimer);
            l.Add("HotkeyName=" + HotkeyName);
            l.Add("PreMoveMs=" + PreMoveMs.ToString(ci));
            l.Add("JitterMaxSec=" + JitterMaxSec.ToString(ci));
            l.Add("PostPlanAction=" + PostPlanAction.ToString(ci));
            l.Add("TopMost=" + TopMost);
            l.Add("KeepAwake=" + KeepAwake);
            l.Add("KeepAwakeWithPlanner=" + KeepAwakeWithPlanner);
            l.Add("SkipHolidays=" + SkipHolidays);
            l.Add("HideAfterQuick=" + HideAfterQuick);
            l.Add("Notify=" + Notify);
            l.Add("AutoStartPlanner=" + AutoStartPlanner);
            l.Add("Time=" + LastTime);
            l.Add("X=" + LastX.ToString(ci));
            l.Add("Y=" + LastY.ToString(ci));
            l.Add("SimpleWizardDone=" + QuickReady);
            l.Add("SimpleLeaveX=" + LeaveX.ToString(ci));
            l.Add("SimpleLeaveY=" + LeaveY.ToString(ci));
            l.Add("SimpleLeaveTime=" + LeaveTime);
            l.Add("SimpleJitterSec=" + LeaveJitter.ToString(ci));
            l.Add("SimpleArriveX=" + ArriveX.ToString(ci));
            l.Add("SimpleArriveY=" + ArriveY.ToString(ci));
            l.Add("SimpleArriveTime=" + ArriveTime);
            l.Add("SimpleArriveJitterSec=" + ArriveJitter.ToString(ci));
            l.Add("DaysOff=" + ClickPlan.SetToText(DaysOff));
            foreach (ClickPlan p in Plans) l.Add("Plan=" + p.Serialize());

            try
            {
                // Write aside first so a crash cannot leave a half-written plan list
                Directory.CreateDirectory(Dir);
                string tmp = FilePath + ".tmp";
                File.WriteAllLines(tmp, l.ToArray());
                if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null);
                else File.Move(tmp, FilePath);
                SaveError = null;
                return true;
            }
            catch (IOException ex) { SaveError = ex.Message; }
            catch (UnauthorizedAccessException ex) { SaveError = ex.Message; }
            return false;
        }
    }

    // ===================================================================
    //  History (%AppData%\KlikVcas\history.txt)
    // ===================================================================
    public enum RunState { Done, Missed, Failed, Cancelled }

    public class HistoryItem
    {
        public DateTime When;
        public RunState State;
        public string Name;
        public string Text;
    }

    public class History
    {
        private const int Max = 200;
        private static readonly string FilePath = Path.Combine(AppSettings.Dir, "history.txt");
        public readonly List<HistoryItem> Items = new List<HistoryItem>(); // newest first

        public static History Load()
        {
            History h = new History();
            try
            {
                if (!File.Exists(FilePath)) return h;
                foreach (string line in File.ReadAllLines(FilePath))
                {
                    string[] f = line.Split('\t');
                    DateTime when;
                    int state;
                    if (f.Length < 4 || !DateTime.TryParseExact(f[0], "s", CultureInfo.InvariantCulture, DateTimeStyles.None, out when)) continue;
                    if (!int.TryParse(f[1], out state) || state < 0 || state > 3) continue;
                    h.Items.Add(new HistoryItem { When = when, State = (RunState)state, Name = f[2], Text = f[3] });
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return h;
        }

        public void Add(HistoryItem item)
        {
            Items.Insert(0, item);
            if (Items.Count > Max) Items.RemoveRange(Max, Items.Count - Max);
            Save();
        }

        public void Clear()
        {
            Items.Clear();
            Save();
        }

        private void Save()
        {
            List<string> l = new List<string>();
            foreach (HistoryItem i in Items)
                l.Add(i.When.ToString("s", CultureInfo.InvariantCulture) + "\t" + (int)i.State + "\t" + i.Name.Replace('\t', ' ') + "\t" + i.Text.Replace('\t', ' '));
            try
            {
                Directory.CreateDirectory(AppSettings.Dir);
                File.WriteAllLines(FilePath, l.ToArray());
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    // ===================================================================
    //  Planner: picks the nearest click, waits for it on its own thread
    // ===================================================================
    public class Occurrence
    {
        public ClickPlan Plan;
        public DateTime Day;
        public DateTime At;     // including the random offset
    }

    public class Planner
    {
        private const double MaxLateMs = 5000;   // a click later than this is skipped, not caught up
        private const double BatchGapMs = 5000;  // clicks this close run without a round trip to the UI

        private class Worker
        {
            public volatile bool Cancel;
            public volatile bool Clicking;
            public readonly ManualResetEvent Wake = new ManualResetEvent(false);
            public Thread Thread;
        }

        private readonly Control ui;
        private readonly AppSettings settings;
        private readonly Random rng = new Random();
        private readonly Dictionary<string, DateTime> rolled = new Dictionary<string, DateTime>();
        private Worker worker;
        private static volatile bool sessionLocked;

        public bool Armed { get; private set; }
        public Occurrence Next { get; private set; }
        public DateTime WaitingSince { get; private set; }

        public event Action Changed;
        public event Action<ClickPlan, HistoryItem> Ran;
        public event Action Finished;    // nothing left to click

        public Planner(Control owner, AppSettings s)
        {
            ui = owner;
            settings = s;
            SystemEvents.SessionSwitch += OnSessionSwitch;
        }

        private static void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
        {
            if (e.Reason == SessionSwitchReason.SessionLock) sessionLocked = true;
            else if (e.Reason == SessionSwitchReason.SessionUnlock) sessionLocked = false;
        }

        // Nearest planned time without the random offset, for display
        public DateTime? NextPlanned(ClickPlan p)
        {
            DateTime? day = p.NextDay(Armed ? p.ActiveFrom : DateTime.Now, settings);
            return day == null ? (DateTime?)null : day.Value + p.Time;
        }

        public bool HasFuture()
        {
            foreach (ClickPlan p in settings.Plans)
                if (p.NextDay(DateTime.Now, settings) != null) return true;
            return false;
        }

        public bool Arm()
        {
            if (Armed) return true;
            if (!HasFuture()) return false;
            DateTime now = DateTime.Now;
            foreach (ClickPlan p in settings.Plans) p.ActiveFrom = now;
            rolled.Clear();
            Armed = true;
            Next = null;
            Schedule();
            return Armed;
        }

        public void Disarm()
        {
            if (!Armed) return;
            Armed = false;
            Next = null;
            StopWorker();
            RaiseChanged();
        }

        // Call after any change of plans, days off or settings that affect planning
        public void Rebuild()
        {
            if (!Armed) { RaiseChanged(); return; }
            if (worker != null && worker.Clicking) { RaiseChanged(); return; } // re-planned when the running click ends
            StopWorker();
            // Results already posted by the stopped worker must be processed first
            Post(delegate { if (Armed && worker == null) Schedule(); });
        }

        public void Shutdown()
        {
            SystemEvents.SessionSwitch -= OnSessionSwitch;
            Armed = false;
            StopWorker();
        }

        private void StopWorker()
        {
            Worker w = worker;
            worker = null;
            if (w == null) return;
            w.Cancel = true;
            w.Wake.Set();
            w.Thread.Join(1000);
        }

        private void RaiseChanged()
        {
            if (Changed != null) Changed();
        }

        private void Post(Action a)
        {
            try { if (ui.IsHandleCreated && !ui.IsDisposed) ui.BeginInvoke(a); }
            catch (ObjectDisposedException) { }
            catch (InvalidOperationException) { }
        }

        private Occurrence FindNext(ClickPlan p)
        {
            DateTime? day = p.NextDay(p.ActiveFrom, settings);
            if (day == null) return null;
            string key = p.Id + day.Value.ToString("yyyyMMdd") + p.Time + p.JitterSec + p.JitterBefore;
            DateTime at;
            if (!rolled.TryGetValue(key, out at))
            {
                at = Roll(day.Value + p.Time, p.JitterSec, p.JitterBefore);
                rolled[key] = at;
            }
            return new Occurrence { Plan = p, Day = day.Value, At = at };
        }

        private DateTime Roll(DateTime planned, int jitterSec, bool before)
        {
            if (jitterSec <= 0) return planned;
            if (!before) return planned.AddMilliseconds(rng.NextDouble() * jitterSec * 1000.0);
            DateTime lo = planned.AddSeconds(-jitterSec);
            DateTime soon = DateTime.Now.AddMilliseconds(500);
            if (lo < soon) lo = soon;
            return lo >= planned ? planned : lo.AddMilliseconds(rng.NextDouble() * (planned - lo).TotalMilliseconds);
        }

        private void Schedule()
        {
            List<Occurrence> all = new List<Occurrence>();
            foreach (ClickPlan p in settings.Plans.ToArray()) // Ran may remove plans
            {
                Occurrence o = FindNext(p);
                // PC slept through the target time: record it, do not click hours later
                while (o != null && IsTooLate(o.At))
                {
                    Record(o, RunState.Missed, "Zmeškáno – počítač v tu chvíli neběžel nebo spal", o.At);
                    o = FindNext(p);
                }
                if (o != null) all.Add(o);
            }
            all.Sort(delegate(Occurrence a, Occurrence b) { return a.At.CompareTo(b.At); });

            if (all.Count == 0)
            {
                Armed = false;
                Next = null;
                RaiseChanged();
                if (Finished != null) Finished();
                return;
            }

            List<Occurrence> batch = new List<Occurrence>();
            foreach (Occurrence o in all)
            {
                if (batch.Count > 0 && (o.At - batch[batch.Count - 1].At).TotalMilliseconds > BatchGapMs) break;
                batch.Add(o);
            }

            if (Next == null || Next.At != batch[0].At) WaitingSince = DateTime.Now;
            Next = batch[0];

            Worker w = new Worker();
            int preMove = settings.PreMoveMs;
            w.Thread = new Thread(delegate() { Run(w, batch, preMove); });
            w.Thread.IsBackground = true;
            w.Thread.Priority = ThreadPriority.Highest;
            worker = w;
            w.Thread.Start();
            RaiseChanged();
        }

        private void Record(Occurrence o, RunState state, string text, DateTime when)
        {
            o.Plan.LastRun = o.Day;
            foreach (ClickPlan p in settings.Plans)
                if (p.Id == o.Plan.Id) p.LastRun = o.Day; // the plan may have been edited meanwhile
            if (Ran != null) Ran(o.Plan, new HistoryItem { When = when, State = state, Name = o.Plan.Title, Text = text });
        }

        // ---- worker thread ----

        private static bool IsTooLate(DateTime target)
        {
            return (DateTime.Now - target).TotalMilliseconds > MaxLateMs;
        }

        private static void WaitUntil(Worker w, DateTime target)
        {
            while (!w.Cancel)
            {
                double ms = (target - DateTime.Now).TotalMilliseconds;
                if (ms > 2000) w.Wake.WaitOne(250);
                else if (ms > 60) w.Wake.WaitOne(10);
                else if (ms > 0) Thread.SpinWait(50);
                else break;
            }
        }

        private void Run(Worker w, List<Occurrence> batch, int preMoveMs)
        {
            foreach (Occurrence item in batch)
            {
                Occurrence o = item;
                Post(delegate { if (worker == w) Next = o; });
                RunOne(w, o, preMoveMs);
                if (w.Cancel) break;
            }
            w.Clicking = false;
            Post(delegate
            {
                if (worker != w) return;
                worker = null;
                if (Armed) Schedule();
            });
        }

        private void RunOne(Worker w, Occurrence o, int preMoveMs)
        {
            ClickPlan p = o.Plan;
            int done = 0;
            double offset = 0;
            RunState state = RunState.Done;

            for (int i = 0; i < p.Count; i++)
            {
                DateTime target = o.At.AddMilliseconds((double)i * p.IntervalMs);

                // Move the cursor slightly ahead so the target can react to hover
                int lead = (i == 0) ? preMoveMs : (p.IntervalMs >= 40 ? Math.Min(10, preMoveMs) : 0);
                WaitUntil(w, target.AddMilliseconds(-lead));
                if (w.Cancel) break;
                w.Clicking = true;
                if (lead > 0 && !IsTooLate(target)) NativeMethods.SetCursorPos(p.X, p.Y);
                WaitUntil(w, target);
                if (w.Cancel) break;

                if (IsTooLate(target)) { state = RunState.Missed; break; }
                if (sessionLocked || !NativeMethods.ClickAt(p.X, p.Y)) { state = RunState.Failed; break; }
                if (i == 0) offset = (DateTime.Now - target).TotalMilliseconds;
                done++;
            }

            if (w.Cancel && done < p.Count && state == RunState.Done)
            {
                if (done == 0) return; // nothing happened yet, it may be planned again
                state = RunState.Cancelled;
            }

            string part = p.Count > 1 ? "  ·  " + done + "/" + p.Count + " kliků" : "";
            string text;
            if (state == RunState.Done) text = string.Format("Klik odeslán  ·  odchylka {0:F1} ms{1}", offset, part);
            else if (state == RunState.Missed) text = "Zmeškáno – počítač v tu chvíli neběžel nebo spal" + part;
            else if (state == RunState.Failed) text = (sessionLocked ? "Neprošlo – obrazovka byla zamčená" : "Neprošlo – Windows klik odmítly") + part;
            else text = "Přerušeno" + part;
            DateTime when = DateTime.Now;
            Post(delegate { Record(o, state, text, when); });
        }
    }

    // ===================================================================
    //  Themes
    // ===================================================================
    public class ThemePalette
    {
        public string Name;
        public bool Dark;
        public Color BgApp, BgSide, BgCard, BgInput, BgHover, Border, Text, Muted, Accent, Danger, Success, Warning;

        private static Color C(int rgb) { return Color.FromArgb(unchecked((int)0xFF000000) | rgb); }

        public static readonly ThemePalette[] All =
        {
            new ThemePalette
            {
                Name = "Světlé", BgApp = C(0xF5F6F8), BgSide = C(0xECEEF2), BgCard = C(0xFFFFFF), BgInput = C(0xF7F8FA), BgHover = C(0xE4E8EE),
                Border = C(0xDDE1E8), Text = C(0x18202C), Muted = C(0x5B6778), Accent = C(0x0F6CBD), Danger = C(0xBC2F32), Success = C(0x107C41), Warning = C(0x9A5B00)
            },
            new ThemePalette
            {
                Name = "Tmavé", Dark = true, BgApp = C(0x16181D), BgSide = C(0x111317), BgCard = C(0x1F2228), BgInput = C(0x282C34), BgHover = C(0x2F343D),
                Border = C(0x343A44), Text = C(0xE8EBF0), Muted = C(0xA0A9B8), Accent = C(0x4CA6F0), Danger = C(0xF07178), Success = C(0x57C785), Warning = C(0xE5B454)
            },
            new ThemePalette
            {
                Name = "Nord", Dark = true, BgApp = C(0x2E3440), BgSide = C(0x292E39), BgCard = C(0x3B4252), BgInput = C(0x434C5E), BgHover = C(0x4C566A),
                Border = C(0x4F5A6F), Text = C(0xECEFF4), Muted = C(0xBCC5D4), Accent = C(0x88C0D0), Danger = C(0xE58A93), Success = C(0xA3BE8C), Warning = C(0xEBCB8B)
            },
            new ThemePalette
            {
                Name = "Zelené", BgApp = C(0xF1F5F2), BgSide = C(0xE6EDE8), BgCard = C(0xFFFFFF), BgInput = C(0xF6F9F7), BgHover = C(0xDCE7E0),
                Border = C(0xD3DED7), Text = C(0x1A2C24), Muted = C(0x53695E), Accent = C(0x187A58), Danger = C(0xB83A3A), Success = C(0x187A48), Warning = C(0x94590A)
            },
            new ThemePalette
            {
                Name = "Sépie", BgApp = C(0xF3ECE0), BgSide = C(0xEAE0D0), BgCard = C(0xFDFAF4), BgInput = C(0xF7F1E6), BgHover = C(0xE4D8C4),
                Border = C(0xDBCFBB), Text = C(0x362C22), Muted = C(0x6F5F4E), Accent = C(0x94531F), Danger = C(0xAE3A32), Success = C(0x33723F), Warning = C(0x8E5A0C)
            }
        };

        public static ThemePalette Resolve(int index)
        {
            if (index >= 0 && index < All.Length) return All[index];
            return All[SystemPrefersDark() ? 1 : 0];
        }

        private static bool SystemPrefersDark()
        {
            try
            {
                object v = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1);
                return v is int && (int)v == 0;
            }
            catch (System.Security.SecurityException) { return false; }
            catch (IOException) { return false; }
        }
    }

    interface IThemed { void ApplyTheme(); }

    // ===================================================================
    //  Shared look: colours, fonts, DPI scaling, drawing helpers
    // ===================================================================
    static class Ui
    {
        public static ThemePalette T = ThemePalette.All[0];
        public static float Scale = 1f;
        public static Font Body, Small, Strong, SmallStrong, H1, H2, Clock;
        public static ToolTip Tip;

        public static void Init()
        {
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) Scale = g.DpiX / 96f;
            Body = new Font("Segoe UI", 9.75f);
            Small = new Font("Segoe UI", 8.75f);
            Strong = Semi(9.75f);
            SmallStrong = Semi(8.75f);
            H2 = Semi(11.5f);
            H1 = Semi(18f);
            Clock = Semi(34f);
            Tip = new ToolTip { InitialDelay = 500, ReshowDelay = 100, AutoPopDelay = 9000 };
        }

        private static Font Semi(float size)
        {
            Font f = new Font("Segoe UI Semibold", size);
            if (f.Name == "Segoe UI Semibold") return f;
            f.Dispose();
            return new Font("Segoe UI", size, FontStyle.Bold);
        }

        // Logical (96 DPI) pixels to device pixels
        public static int D(int px) { return (int)Math.Round(px * Scale); }

        public static Color Mix(Color a, Color b, double part)
        {
            return Color.FromArgb(
                (int)(a.R * part + b.R * (1 - part)),
                (int)(a.G * part + b.G * (1 - part)),
                (int)(a.B * part + b.B * (1 - part)));
        }

        private static double Lum(Color c)
        {
            return 0.2126 * Lin(c.R) + 0.7152 * Lin(c.G) + 0.0722 * Lin(c.B);
        }

        private static double Lin(int v)
        {
            double x = v / 255.0;
            return x <= 0.03928 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4);
        }

        // Readable text colour on a filled background
        public static Color On(Color back)
        {
            double l = Lum(back);
            return (1.05 / (l + 0.05)) >= ((l + 0.05) / 0.055) ? Color.White : Color.FromArgb(16, 20, 26);
        }

        public static Color BackOf(Control c) { return c.Parent != null ? c.Parent.BackColor : T.BgApp; }

        public static GraphicsPath Round(RectangleF r, float radius)
        {
            GraphicsPath p = new GraphicsPath();
            float d = Math.Min(radius * 2f, Math.Min(r.Width, r.Height));
            if (d < 1f) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void Fill(Graphics g, Rectangle r, float radius, Color fill, Color border)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF f = new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1f, r.Height - 1f);
            using (GraphicsPath p = Round(f, radius))
            {
                using (Brush b = new SolidBrush(fill)) g.FillPath(b, p);
                if (border != Color.Empty) using (Pen pen = new Pen(border, 1f)) g.DrawPath(pen, p);
            }
        }

        public static void FocusRing(Graphics g, Rectangle r, float radius)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF f = new RectangleF(r.X + 1.5f, r.Y + 1.5f, r.Width - 3f, r.Height - 3f);
            using (GraphicsPath p = Round(f, radius))
            using (Pen pen = new Pen(T.Text, 2f)) g.DrawPath(pen, p);
        }

        public const TextFormatFlags Left = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
        public const TextFormatFlags Center = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
        public const TextFormatFlags Right = TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;

        public static void Text(Graphics g, string s, Font f, Rectangle r, Color c, TextFormatFlags flags)
        {
            TextRenderer.DrawText(g, s, f, r, c, flags);
        }

        public static int Width(string s, Font f)
        {
            return TextRenderer.MeasureText(s, f, new Size(int.MaxValue, 100), TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
        }

        public static void ApplyTheme(Control root)
        {
            IThemed t = root as IThemed;
            if (t != null) t.ApplyTheme();
            foreach (Control c in root.Controls) ApplyTheme(c);
            root.Invalidate();
        }
    }

    // Line icons on a 24 × 24 grid, no icon font needed
    static class Icons
    {
        public static void Draw(Graphics g, string name, Rectangle box, Color color)
        {
            if (string.IsNullOrEmpty(name)) return;
            GraphicsState st = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TranslateTransform(box.X, box.Y);
            g.ScaleTransform(box.Width / 24f, box.Height / 24f);
            using (Pen p = new Pen(color, 1.8f))
            using (Brush b = new SolidBrush(color))
            {
                p.StartCap = p.EndCap = LineCap.Round;
                p.LineJoin = LineJoin.Round;
                switch (name)
                {
                    case "home":
                        g.DrawLines(p, Pts(3, 11, 12, 3.5f, 21, 11));
                        g.DrawLines(p, Pts(5.5f, 9.5f, 5.5f, 20, 18.5f, 20, 18.5f, 9.5f));
                        g.DrawLines(p, Pts(10, 20, 10, 14, 14, 14, 14, 20));
                        break;
                    case "calendar":
                        Box(g, p, 3.5f, 5, 17, 15.5f, 2.5f);
                        g.DrawLine(p, 3.5f, 10, 20.5f, 10);
                        g.DrawLine(p, 8, 3, 8, 6.5f);
                        g.DrawLine(p, 16, 3, 16, 6.5f);
                        g.FillEllipse(b, 7, 13, 2.6f, 2.6f);
                        g.FillEllipse(b, 10.9f, 13, 2.6f, 2.6f);
                        break;
                    case "list":
                        for (int i = 0; i < 3; i++)
                        {
                            g.FillEllipse(b, 3.4f, 4.9f + i * 6, 2.6f, 2.6f);
                            g.DrawLine(p, 9.5f, 6.2f + i * 6, 20.5f, 6.2f + i * 6);
                        }
                        break;
                    case "clock":
                        g.DrawEllipse(p, 3.5f, 3.5f, 17, 17);
                        g.DrawLines(p, Pts(12, 7.5f, 12, 12, 15.5f, 14));
                        break;
                    case "gear":
                        for (int i = 0; i < 3; i++)
                        {
                            float y = 6 + i * 6, x = i == 1 ? 15.5f : 8.5f;
                            g.DrawLine(p, 3.5f, y, x - 2.6f, y);
                            g.DrawLine(p, x + 2.6f, y, 20.5f, y);
                            g.DrawEllipse(p, x - 2.3f, y - 2.3f, 4.6f, 4.6f);
                        }
                        break;
                    case "help":
                        g.DrawEllipse(p, 3.5f, 3.5f, 17, 17);
                        g.DrawArc(p, 9.2f, 7.2f, 5.6f, 5.6f, 180, 220);
                        g.DrawLine(p, 12, 12.6f, 12, 14);
                        g.FillEllipse(b, 10.9f, 16, 2.3f, 2.3f);
                        break;
                    case "plus": g.DrawLine(p, 12, 5, 12, 19); g.DrawLine(p, 5, 12, 19, 12); break;
                    case "edit":
                        g.DrawPolygon(p, Pts(4.5f, 19.5f, 5.5f, 15, 15.5f, 5, 19, 8.5f, 9, 18.5f));
                        g.DrawLine(p, 13, 7.5f, 16.5f, 11);
                        break;
                    case "trash":
                        g.DrawLine(p, 4.5f, 7, 19.5f, 7);
                        g.DrawLines(p, Pts(9, 7, 9.5f, 4, 14.5f, 4, 15, 7));
                        g.DrawLines(p, Pts(6.5f, 7, 7.5f, 20, 16.5f, 20, 17.5f, 7));
                        break;
                    case "left": g.DrawLines(p, Pts(14.5f, 6, 8.5f, 12, 14.5f, 18)); break;
                    case "right": g.DrawLines(p, Pts(9.5f, 6, 15.5f, 12, 9.5f, 18)); break;
                    case "down": g.DrawLines(p, Pts(6, 9.5f, 12, 15.5f, 18, 9.5f)); break;
                    case "play": g.FillPolygon(b, Pts(7.5f, 4.5f, 19.5f, 12, 7.5f, 19.5f)); break;
                    case "stop": g.FillRectangle(b, 6.5f, 6.5f, 11, 11); break;
                    case "check": g.DrawLines(p, Pts(5, 12.5f, 10, 17.5f, 19.5f, 7)); break;
                    case "cross": g.DrawLine(p, 6.5f, 6.5f, 17.5f, 17.5f); g.DrawLine(p, 17.5f, 6.5f, 6.5f, 17.5f); break;
                    case "warn":
                        g.DrawPolygon(p, Pts(12, 4, 21, 19.5f, 3, 19.5f));
                        g.DrawLine(p, 12, 10, 12, 14);
                        g.FillEllipse(b, 10.9f, 15.6f, 2.2f, 2.2f);
                        break;
                    case "target":
                        g.DrawEllipse(p, 5, 5, 14, 14);
                        g.FillEllipse(b, 10.4f, 10.4f, 3.2f, 3.2f);
                        g.DrawLine(p, 12, 2.5f, 12, 6.5f); g.DrawLine(p, 12, 17.5f, 12, 21.5f);
                        g.DrawLine(p, 2.5f, 12, 6.5f, 12); g.DrawLine(p, 17.5f, 12, 21.5f, 12);
                        break;
                    case "out":
                        g.DrawLines(p, Pts(10, 4, 4.5f, 4, 4.5f, 20, 10, 20));
                        g.DrawLine(p, 10, 12, 20, 12);
                        g.DrawLines(p, Pts(16, 8, 20, 12, 16, 16));
                        break;
                    case "swap":
                        g.DrawLine(p, 4, 8, 19.5f, 8); g.DrawLines(p, Pts(15.5f, 4, 19.5f, 8, 15.5f, 12));
                        g.DrawLine(p, 4.5f, 16.5f, 20, 16.5f); g.DrawLines(p, Pts(8.5f, 12.5f, 4.5f, 16.5f, 8.5f, 20.5f));
                        break;
                }
            }
            g.Restore(st);
        }

        private static PointF[] Pts(params float[] v)
        {
            PointF[] r = new PointF[v.Length / 2];
            for (int i = 0; i < r.Length; i++) r[i] = new PointF(v[i * 2], v[i * 2 + 1]);
            return r;
        }

        private static void Box(Graphics g, Pen p, float x, float y, float w, float h, float r)
        {
            using (GraphicsPath gp = Ui.Round(new RectangleF(x, y, w, h), r)) g.DrawPath(p, gp);
        }
    }

    // ===================================================================
    //  Controls
    // ===================================================================
    class UiControl : Control
    {
        protected bool Hover;
        protected bool Down;

        public UiControl()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            SetStyle(ControlStyles.StandardDoubleClick, false);
            Font = Ui.Body;
            TabStop = true;
        }

        protected bool ShowRing { get { return Focused && ShowFocusCues; } }

        protected override void OnMouseEnter(EventArgs e) { Hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { Hover = false; Down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { Down = true; if (CanSelect) Focus(); Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { Down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }

        protected override bool IsInputKey(Keys keyData)
        {
            return keyData == Keys.Enter || base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
            {
                e.Handled = true;
                OnClick(EventArgs.Empty);
            }
            base.OnKeyDown(e);
        }
    }

    enum BtnKind { Primary, Soft, Ghost, Danger }

    class Btn : UiControl
    {
        public BtnKind Kind;
        public string Icon;
        public Font TextFont = Ui.Strong;

        public Btn(string text, string icon, BtnKind kind, Action onClick)
        {
            Text = text;
            Icon = icon;
            Kind = kind;
            Cursor = Cursors.Hand;
            AccessibleRole = AccessibleRole.PushButton;
            AccessibleName = text;
            Height = Ui.D(36);
            if (onClick != null) Click += delegate { onClick(); };
        }

        public void Press() { if (Enabled) OnClick(EventArgs.Empty); }

        public Btn Hint(string text)
        {
            if (string.IsNullOrEmpty(Text)) AccessibleName = text;
            Ui.Tip.SetToolTip(this, text);
            return this;
        }

        public int Preferred
        {
            get
            {
                int w = Ui.Width(Text, TextFont) + Ui.D(30);
                return Icon != null ? w + Ui.D(24) : w;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            ThemePalette t = Ui.T;
            Color bg = Ui.BackOf(this);
            g.Clear(bg);
            Color fill, fore, border = Color.Empty;
            if (Kind == BtnKind.Primary || Kind == BtnKind.Danger)
            {
                fill = Kind == BtnKind.Primary ? t.Accent : t.Danger;
                fore = Ui.On(fill);
                if (Down) fill = Ui.Mix(Color.Black, fill, 0.18);
                else if (Hover) fill = Ui.Mix(t.Dark ? Color.White : Color.Black, fill, 0.10);
            }
            else if (Kind == BtnKind.Soft)
            {
                fill = Down ? Ui.Mix(t.Border, t.BgHover, 0.6) : (Hover ? t.BgHover : t.BgInput);
                fore = t.Text;
                border = t.Border;
            }
            else
            {
                fill = Down || Hover ? t.BgHover : bg;
                fore = t.Accent;
            }
            if (!Enabled)
            {
                fill = Kind == BtnKind.Ghost ? bg : Ui.Mix(t.Border, bg, 0.5);
                fore = Ui.Mix(t.Muted, bg, 0.7);
                border = Color.Empty;
            }
            Ui.Fill(g, ClientRectangle, Ui.D(7), fill, border);
            if (ShowRing) Ui.FocusRing(g, ClientRectangle, Ui.D(7));

            int ic = Icon != null ? Ui.D(18) : 0;
            int gap = Icon != null && Text.Length > 0 ? Ui.D(8) : 0;
            int tw = Text.Length > 0 ? Math.Min(Ui.Width(Text, TextFont), Width - ic - gap - Ui.D(12)) : 0;
            int x = (Width - ic - gap - tw) / 2;
            if (ic > 0) Icons.Draw(g, Icon, new Rectangle(x, (Height - ic) / 2, ic, ic), fore);
            if (tw > 0) Ui.Text(g, Text, TextFont, new Rectangle(x + ic + gap, 0, tw + Ui.D(4), Height), fore, Ui.Left);
        }
    }

    class NavItem : UiControl
    {
        private readonly string icon;
        private bool selected;

        public NavItem(string text, string iconName)
        {
            Text = text;
            icon = iconName;
            Height = Ui.D(40);
            Cursor = Cursors.Hand;
            AccessibleRole = AccessibleRole.PageTab;
            AccessibleName = text;
        }

        public bool Selected
        {
            get { return selected; }
            set { selected = value; Invalidate(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            ThemePalette t = Ui.T;
            Graphics g = e.Graphics;
            g.Clear(Ui.BackOf(this));
            if (selected || Hover) Ui.Fill(g, ClientRectangle, Ui.D(7), selected ? Ui.Mix(t.Accent, t.BgSide, t.Dark ? 0.20 : 0.13) : t.BgHover, Color.Empty);
            if (selected) Ui.Fill(g, new Rectangle(0, Height / 2 - Ui.D(9), Ui.D(4), Ui.D(18)), Ui.D(2), t.Accent, Color.Empty);
            if (ShowRing) Ui.FocusRing(g, ClientRectangle, Ui.D(7));
            int ic = Ui.D(20);
            Icons.Draw(g, icon, new Rectangle(Ui.D(14), (Height - ic) / 2, ic, ic), selected ? t.Accent : t.Muted);
            Ui.Text(g, Text, selected ? Ui.Strong : Ui.Body, new Rectangle(Ui.D(46), 0, Width - Ui.D(50), Height), t.Text, Ui.Left);
        }
    }

    // Rounded surface; children sit on BgCard
    class Card : Panel, IThemed
    {
        public Card()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            ApplyTheme();
        }

        public virtual void ApplyTheme() { BackColor = Ui.T.BgCard; }

        protected override void OnPaintBackground(PaintEventArgs e) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Ui.BackOf(this));
            Ui.Fill(e.Graphics, ClientRectangle, Ui.D(10), Ui.T.BgCard, Ui.T.Border);
        }
    }

    class Lbl : Label, IThemed
    {
        private readonly bool muted;
        public Color? Tint;

        public Lbl(string text, Font font, bool isMuted)
        {
            Text = text;
            Font = font;
            muted = isMuted;
            UseMnemonic = false;
            AutoEllipsis = true;
            TextAlign = ContentAlignment.MiddleLeft;
            Height = Ui.D(20);
            ApplyTheme();
        }

        public void ApplyTheme() { ForeColor = Tint ?? (muted ? Ui.T.Muted : Ui.T.Text); }

        public void SetTint(Color? c) { Tint = c; ApplyTheme(); }
    }

    // Switch with a title and an optional second line
    class Toggle : UiControl
    {
        private bool on;
        public string Sub;
        public event EventHandler Toggled;

        public Toggle(string text, string sub, bool value)
        {
            Text = text;
            Sub = sub;
            on = value;
            Cursor = Cursors.Hand;
            Height = Ui.D(sub == null ? 32 : 46);
            AccessibleRole = AccessibleRole.CheckButton;
            AccessibleName = text;
        }

        public bool On
        {
            get { return on; }
            set
            {
                if (on == value) return;
                on = value;
                Invalidate();
                AccessibilityNotifyClients(AccessibleEvents.StateChange, -1);
                if (Toggled != null) Toggled(this, EventArgs.Empty);
            }
        }

        // Change without raising Toggled
        public void SetSilent(bool value) { on = value; Invalidate(); }

        protected override AccessibleObject CreateAccessibilityInstance() { return new ToggleAccessible(this); }

        private class ToggleAccessible : ControlAccessibleObject
        {
            private readonly Toggle owner;
            public ToggleAccessible(Toggle t) : base(t) { owner = t; }
            public override AccessibleStates State { get { return owner.on ? base.State | AccessibleStates.Checked : base.State; } }
        }

        protected override void OnClick(EventArgs e) { On = !On; base.OnClick(e); }

        public static void DrawSwitch(Graphics g, Rectangle r, bool isOn, bool hover, Color back)
        {
            ThemePalette t = Ui.T;
            if (isOn)
            {
                Ui.Fill(g, r, r.Height / 2f, hover ? Ui.Mix(t.Text, t.Accent, 0.12) : t.Accent, Color.Empty);
            }
            else
            {
                Ui.Fill(g, r, r.Height / 2f, hover ? t.BgHover : back, t.Muted);
            }
            int d = r.Height - Ui.D(8);
            int x = isOn ? r.Right - d - Ui.D(4) : r.X + Ui.D(4);
            using (Brush b = new SolidBrush(isOn ? Ui.On(t.Accent) : t.Muted)) g.FillEllipse(b, x, r.Y + (r.Height - d) / 2f, d, d);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Color back = Ui.BackOf(this);
            g.Clear(back);
            int sw = Ui.D(38), sh = Ui.D(20);
            Rectangle s = new Rectangle(Width - sw - Ui.D(2), (Height - sh) / 2, sw, sh);
            DrawSwitch(g, s, on, Hover, back);
            int tw = s.X - Ui.D(10);
            if (Sub == null)
            {
                Ui.Text(g, Text, Ui.Body, new Rectangle(Ui.D(3), 0, tw, Height), Ui.T.Text, Ui.Left);
            }
            else
            {
                Ui.Text(g, Text, Ui.Body, new Rectangle(Ui.D(3), Ui.D(3), tw, Ui.D(20)), Ui.T.Text, Ui.Left);
                Ui.Text(g, Sub, Ui.Small, new Rectangle(Ui.D(3), Ui.D(23), tw, Ui.D(18)), Ui.T.Muted, Ui.Left);
            }
            if (ShowRing) Ui.FocusRing(g, Rectangle.Inflate(s, Ui.D(2), Ui.D(2)), Ui.D(12));
        }
    }

    // Rounded text box
    class Field : UserControl, IThemed
    {
        public readonly TextBox Box = new TextBox();
        private readonly string unit;
        private bool error;

        public Field(string text, string unitText)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            unit = unitText;
            Box.BorderStyle = BorderStyle.None;
            Box.Font = Ui.Body;
            Box.Text = text;
            Box.GotFocus += delegate { Invalidate(); };
            Box.LostFocus += delegate { Invalidate(); };
            Box.TextChanged += delegate { if (error) Error = false; };
            Controls.Add(Box);
            Cursor = Cursors.IBeam;
            Height = Ui.D(36);
            ApplyTheme();
        }

        public string Value
        {
            get { return Box.Text; }
            set { Box.Text = value; }
        }

        public bool Error
        {
            get { return error; }
            set { error = value; Invalidate(); }
        }

        protected virtual int RightSpace { get { return unit == null ? Ui.D(12) : Ui.Width(unit, Ui.Small) + Ui.D(18); } }

        public virtual void ApplyTheme()
        {
            BackColor = Ui.T.BgInput;
            Box.BackColor = Ui.T.BgInput;
            Box.ForeColor = Ui.T.Text;
        }

        protected override void OnMouseDown(MouseEventArgs e) { Box.Focus(); base.OnMouseDown(e); }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            Box.SetBounds(Ui.D(12), (Height - Box.Height) / 2, Math.Max(10, Width - Ui.D(12) - RightSpace), Box.Height);
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Ui.BackOf(this));
            Color border = error ? Ui.T.Danger : (Box.Focused ? Ui.T.Accent : Ui.T.Border);
            Ui.Fill(g, ClientRectangle, Ui.D(7), Ui.T.BgInput, border);
            if (Box.Focused || error)
            {
                using (GraphicsPath p = Ui.Round(new RectangleF(1f, 1f, Width - 2f, Height - 2f), Ui.D(7)))
                using (Pen pen = new Pen(border, 2f)) g.DrawPath(pen, p);
            }
            if (unit != null) Ui.Text(g, unit, Ui.Small, new Rectangle(Width - RightSpace, 0, RightSpace - Ui.D(10), Height), Ui.T.Muted, Ui.Right);
        }
    }

    // Whole number with limits; arrows and mouse wheel change it
    class NumField : Field
    {
        private readonly int min;
        private readonly int max;
        public event EventHandler Changed;
        private int last;

        public NumField(int value, int minimum, int maximum, string unitText)
            : base(value.ToString(CultureInfo.InvariantCulture), unitText)
        {
            min = minimum;
            max = maximum;
            last = value;
            Box.MaxLength = 7;
            Box.KeyDown += delegate(object s, KeyEventArgs e)
            {
                int step = e.Shift ? 10 : 1;
                if (e.KeyCode == Keys.Up) { Number += step; e.Handled = true; }
                else if (e.KeyCode == Keys.Down) { Number -= step; e.Handled = true; }
            };
            Box.MouseWheel += delegate(object s, MouseEventArgs e) { if (Box.Focused) Number += e.Delta > 0 ? 1 : -1; };
            Box.LostFocus += delegate { Number = Number; };
        }

        public int Number
        {
            get
            {
                int v;
                if (!int.TryParse(Box.Text.Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out v)) return last;
                return Math.Max(min, Math.Min(max, v));
            }
            set
            {
                int v = Math.Max(min, Math.Min(max, value));
                string s = v.ToString(CultureInfo.InvariantCulture);
                if (Box.Text != s) Box.Text = s;
                if (v == last) return;
                last = v;
                if (Changed != null) Changed(this, EventArgs.Empty);
            }
        }
    }

    class MenuColors : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return Ui.T.BgCard; } }
        public override Color ImageMarginGradientBegin { get { return Ui.T.BgCard; } }
        public override Color ImageMarginGradientMiddle { get { return Ui.T.BgCard; } }
        public override Color ImageMarginGradientEnd { get { return Ui.T.BgCard; } }
        public override Color MenuBorder { get { return Ui.T.Border; } }
        public override Color MenuItemBorder { get { return Ui.T.BgHover; } }
        public override Color MenuItemSelected { get { return Ui.T.BgHover; } }
        public override Color SeparatorDark { get { return Ui.T.Border; } }
        public override Color SeparatorLight { get { return Ui.T.Border; } }
        public override Color CheckBackground { get { return Ui.T.BgCard; } }
        public override Color CheckSelectedBackground { get { return Ui.T.BgHover; } }
        public override Color ButtonSelectedBorder { get { return Ui.T.BgHover; } }
    }

    class MenuRenderer : ToolStripProfessionalRenderer
    {
        public MenuRenderer() : base(new MenuColors()) { RoundedEdges = false; }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? Ui.T.Text : Ui.T.Muted;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            Icons.Draw(e.Graphics, "check", Rectangle.Inflate(e.ImageRectangle, 1, 1), Ui.T.Accent);
        }
    }

    // Drop-down list
    class Select : UiControl
    {
        private readonly string[] items;
        private int index;
        public event EventHandler Changed;

        public Select(string[] options, int selected)
        {
            items = options;
            index = selected;
            Cursor = Cursors.Hand;
            Height = Ui.D(36);
            AccessibleRole = AccessibleRole.ComboBox;
        }

        public int Index
        {
            get { return index; }
            set
            {
                if (index == value || value < 0 || value >= items.Length) return;
                index = value;
                Invalidate();
                if (Changed != null) Changed(this, EventArgs.Empty);
            }
        }

        protected override bool IsInputKey(Keys k) { return k == Keys.Up || k == Keys.Down || base.IsInputKey(k); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Up) { Index = index - 1; e.Handled = true; }
            else if (e.KeyCode == Keys.Down && !e.Alt) { Index = index + 1; e.Handled = true; }
            else base.OnKeyDown(e);
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            ContextMenuStrip menu = new ContextMenuStrip { Renderer = new MenuRenderer(), Font = Ui.Body, ShowCheckMargin = false };
            for (int i = 0; i < items.Length; i++)
            {
                int n = i;
                ToolStripMenuItem it = new ToolStripMenuItem(items[i]);
                it.Checked = i == index;
                it.AutoSize = false;
                it.Size = new Size(Math.Max(Width - 2, Ui.D(150)), Ui.D(30));
                it.Click += delegate { Index = n; };
                menu.Items.Add(it);
            }
            menu.Closed += delegate { BeginInvoke(new Action(menu.Dispose)); };
            menu.Show(this, 0, Height + Ui.D(3));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Ui.BackOf(this));
            Ui.Fill(g, ClientRectangle, Ui.D(7), Hover ? Ui.T.BgHover : Ui.T.BgInput, Ui.T.Border);
            if (ShowRing) Ui.FocusRing(g, ClientRectangle, Ui.D(7));
            string s = index >= 0 && index < items.Length ? items[index] : "";
            Ui.Text(g, s, Ui.Body, new Rectangle(Ui.D(12), 0, Width - Ui.D(42), Height), Ui.T.Text, Ui.Left);
            int ic = Ui.D(16);
            Icons.Draw(g, "down", new Rectangle(Width - Ui.D(28), (Height - ic) / 2, ic, ic), Ui.T.Muted);
        }
    }

    // Row of mutually exclusive options, or independent ones when Multi (then Mask is used)
    class Segment : UiControl
    {
        private readonly string[] items;
        private readonly bool multi;
        private int index;
        private int mask;
        private int hot = -1;
        public event EventHandler Changed;

        public Segment(string[] options, int selected, bool multiSelect)
        {
            items = options;
            multi = multiSelect;
            if (multi) mask = selected; else index = selected;
            Cursor = Cursors.Hand;
            Height = Ui.D(36);
            AccessibleRole = AccessibleRole.PageTabList;
        }

        public int Index
        {
            get { return index; }
            set { if (value < 0 || value >= items.Length || value == index) return; index = value; Raise(); }
        }

        public int Mask { get { return mask; } }

        private void Raise()
        {
            Invalidate();
            if (Changed != null) Changed(this, EventArgs.Empty);
        }

        private Rectangle Cell(int i)
        {
            int pad = Ui.D(3), w = Width - pad * 2;
            int x0 = pad + w * i / items.Length, x1 = pad + w * (i + 1) / items.Length;
            return new Rectangle(x0, pad, x1 - x0, Height - pad * 2);
        }

        private int Hit(int x)
        {
            for (int i = 0; i < items.Length; i++) if (x < Cell(i).Right) return i;
            return items.Length - 1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int h = Hit(e.X);
            if (h != hot) { hot = h; Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e) { hot = -1; base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            int i = Hit(e.X);
            if (multi) { index = i; mask ^= 1 << i; Raise(); }
            else Index = i;
        }

        protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || base.IsInputKey(k); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            int d = e.KeyCode == Keys.Left ? -1 : (e.KeyCode == Keys.Right ? 1 : 0);
            if (d != 0)
            {
                e.Handled = true;
                if (multi) { index = Math.Max(0, Math.Min(items.Length - 1, index + d)); Invalidate(); }
                else Index = index + d;
                return;
            }
            if (multi && (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)) { mask ^= 1 << index; e.Handled = true; Raise(); return; }
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            ThemePalette t = Ui.T;
            Graphics g = e.Graphics;
            g.Clear(Ui.BackOf(this));
            Ui.Fill(g, ClientRectangle, Ui.D(8), t.BgInput, t.Border);
            for (int i = 0; i < items.Length; i++)
            {
                Rectangle c = Cell(i);
                bool sel = multi ? (mask & (1 << i)) != 0 : i == index;
                if (sel) Ui.Fill(g, Rectangle.Inflate(c, multi ? -Ui.D(1) : 0, 0), Ui.D(6), t.Accent, Color.Empty);
                else if (i == hot && Hover) Ui.Fill(g, c, Ui.D(6), t.BgHover, Color.Empty);
                Ui.Text(g, items[i], sel ? Ui.SmallStrong : Ui.Small, c, sel ? Ui.On(t.Accent) : t.Text, Ui.Center);
                if (multi && ShowRing && i == index) Ui.FocusRing(g, c, Ui.D(6));
            }
            if (!multi && ShowRing) Ui.FocusRing(g, ClientRectangle, Ui.D(8));
        }
    }

    class DayInfo
    {
        public readonly List<string> Chips = new List<string>();
        public bool Off;
        public string Holiday;
    }

    // Month calendar. Full: shows planned clicks, selects days (drag, Ctrl, Shift). Compact: toggles days on and off.
    class MonthView : UiControl
    {
        private readonly bool compact;
        private readonly Btn btnPrev, btnNext, btnToday;
        private DateTime month;
        private DateTime cursor;
        private DateTime anchor;
        private DateTime hot;
        private bool dragging;
        private bool dragAdds;
        public readonly SortedSet<DateTime> Selected = new SortedSet<DateTime>();
        public Func<DateTime, DayInfo> Info;
        public event Action SelectionChanged;
        public event Action DayActivated;

        public MonthView(bool isCompact)
        {
            compact = isCompact;
            cursor = anchor = DateTime.Today;
            month = new DateTime(cursor.Year, cursor.Month, 1);
            AccessibleRole = AccessibleRole.Table;
            AccessibleName = "Kalendář";
            btnPrev = new Btn("", "left", BtnKind.Ghost, delegate { Go(-1); }).Hint("Předchozí měsíc");
            btnNext = new Btn("", "right", BtnKind.Ghost, delegate { Go(1); }).Hint("Další měsíc");
            btnToday = new Btn("Dnes", null, BtnKind.Ghost, GoToday);
            foreach (Btn b in new Btn[] { btnPrev, btnToday, btnNext })
            {
                b.TabStop = !compact;
                b.Height = Ui.D(compact ? 28 : 34);
                Controls.Add(b);
            }
            btnToday.Visible = !compact;
        }

        public void ShowDay(DateTime d)
        {
            cursor = anchor = d.Date;
            month = new DateTime(d.Year, d.Month, 1);
            if (!compact) { Selected.Clear(); Selected.Add(d.Date); Raise(); }
            Invalidate();
        }

        private void GoToday() { ShowDay(DateTime.Today); }

        private void Go(int delta)
        {
            DateTime m = month.AddMonths(delta);
            if (m.Year < 2000 || m.Year > 2200) return;
            month = m;
            Invalidate();
        }

        private void Raise()
        {
            Invalidate();
            if (SelectionChanged != null) SelectionChanged();
        }

        private int Head { get { return Ui.D(compact ? 32 : 46); } }
        private int WeekRow { get { return Ui.D(compact ? 20 : 26); } }
        private DateTime First { get { return month.AddDays(-Cz.DayIndex(month)); } }

        private Rectangle Cell(int i)
        {
            int c = i % 7, r = i / 7, top = Head + WeekRow, h = Height - top;
            int x0 = Width * c / 7, x1 = Width * (c + 1) / 7, y0 = top + h * r / 6, y1 = top + h * (r + 1) / 6;
            return new Rectangle(x0, y0, x1 - x0, y1 - y0);
        }

        private bool HitDay(Point p, out DateTime day)
        {
            day = DateTime.MinValue;
            for (int i = 0; i < 42; i++)
            {
                if (!Cell(i).Contains(p)) continue;
                day = First.AddDays(i);
                return !compact || (day.Month == month.Month && day >= DateTime.Today);
            }
            return false;
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (btnNext == null) return;
            int s = btnNext.Height;
            btnNext.SetBounds(Width - s, 0, s, s);
            btnPrev.SetBounds(Width - s * 2 - Ui.D(2), 0, s, s);
            btnToday.SetBounds(btnPrev.Left - Ui.D(72), 0, Ui.D(68), s);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            Go(e.Delta > 0 ? -1 : 1);
            base.OnMouseWheel(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            DateTime d;
            if (e.Button != MouseButtons.Left || !HitDay(e.Location, out d)) return;
            bool twice = !compact && e.Clicks == 2;
            cursor = d;
            dragging = true;
            if (compact)
            {
                dragAdds = !Selected.Contains(d);
                SetDay(d, dragAdds);
            }
            else if ((ModifierKeys & Keys.Control) != 0)
            {
                anchor = d;
                dragging = false;
                if (!Selected.Remove(d)) Selected.Add(d);
                if (Selected.Count == 0) Selected.Add(d);
            }
            else
            {
                if ((ModifierKeys & Keys.Shift) == 0) anchor = d;
                SelectRange(anchor, d);
            }
            Raise();
            if (twice) { dragging = false; if (DayActivated != null) DayActivated(); }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            DateTime d;
            if (!HitDay(e.Location, out d)) d = DateTime.MinValue;
            if (d != hot) { hot = d; Invalidate(); }
            if (!dragging || d == DateTime.MinValue || d == cursor) return;
            cursor = d;
            if (compact) SetDay(d, dragAdds); else SelectRange(anchor, d);
            Raise();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (dragging && !compact && cursor.Month != month.Month) { month = new DateTime(cursor.Year, cursor.Month, 1); Invalidate(); }
            dragging = false;
        }

        protected override void OnMouseLeave(EventArgs e) { hot = DateTime.MinValue; base.OnMouseLeave(e); }

        private void SetDay(DateTime d, bool add) { if (add) Selected.Add(d); else Selected.Remove(d); }

        private void SelectRange(DateTime a, DateTime b)
        {
            if (a > b) { DateTime t = a; a = b; b = t; }
            Selected.Clear();
            for (DateTime d = a; d <= b; d = d.AddDays(1)) Selected.Add(d);
        }

        protected override bool IsInputKey(Keys k)
        {
            Keys c = k & Keys.KeyCode;
            return c == Keys.Left || c == Keys.Right || c == Keys.Up || c == Keys.Down || base.IsInputKey(k);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            int days = e.KeyCode == Keys.Left ? -1 : e.KeyCode == Keys.Right ? 1 : e.KeyCode == Keys.Up ? -7 : e.KeyCode == Keys.Down ? 7 : 0;
            DateTime d = cursor;
            if (days != 0) d = cursor.AddDays(days);
            else if (e.KeyCode == Keys.PageUp) d = cursor.AddMonths(-1);
            else if (e.KeyCode == Keys.PageDown) d = cursor.AddMonths(1);
            else if (e.KeyCode == Keys.Home) d = DateTime.Today;
            else if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
            {
                e.Handled = true;
                if (compact) { if (cursor >= DateTime.Today) { SetDay(cursor, !Selected.Contains(cursor)); Raise(); } }
                else if (DayActivated != null) DayActivated();
                return;
            }
            else return;

            e.Handled = true;
            cursor = d;
            month = new DateTime(d.Year, d.Month, 1);
            if (!compact)
            {
                if (!e.Shift) anchor = d;
                SelectRange(anchor, d);
            }
            Raise();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            ThemePalette t = Ui.T;
            Graphics g = e.Graphics;
            Color back = Ui.BackOf(this);
            g.Clear(back);
            Ui.Text(g, Cz.Month(month), compact ? Ui.Strong : Ui.H2, new Rectangle(Ui.D(4), 0, Width - Ui.D(compact ? 70 : 150), btnNext.Height), t.Text, Ui.Left);
            for (int i = 0; i < 7; i++)
            {
                Rectangle c = Cell(i);
                Ui.Text(g, Cz.DayShort[i], Ui.Small, new Rectangle(c.X, Head, c.Width, WeekRow), t.Muted, Ui.Center);
            }
            for (int i = 0; i < 42; i++)
            {
                DateTime d = First.AddDays(i);
                if (compact) DrawCompact(g, Cell(i), d, back);
                else DrawFull(g, Cell(i), d, back);
            }
        }

        private void DrawCompact(Graphics g, Rectangle c, DateTime d, Color back)
        {
            if (d.Month != month.Month) return;
            ThemePalette t = Ui.T;
            int s = Math.Min(c.Width, c.Height) - Ui.D(2);
            Rectangle r = new Rectangle(c.X + (c.Width - s) / 2, c.Y + (c.Height - s) / 2, s, s);
            bool sel = Selected.Contains(d);
            bool past = d < DateTime.Today;
            Color fore = past ? Ui.Mix(t.Muted, back, 0.55) : (Cz.Holiday(d) != null ? t.Danger : t.Text);
            if (sel) { Ui.Fill(g, r, s / 2f, t.Accent, Color.Empty); fore = Ui.On(t.Accent); }
            else if (d == hot) Ui.Fill(g, r, s / 2f, t.BgHover, Color.Empty);
            if (d == DateTime.Today && !sel) Ui.Fill(g, r, s / 2f, d == hot ? t.BgHover : back, t.Accent);
            Ui.Text(g, d.Day.ToString(), sel ? Ui.SmallStrong : Ui.Small, r, fore, Ui.Center);
            if (ShowRing && d == cursor) Ui.FocusRing(g, r, s / 2f);
        }

        private void DrawFull(Graphics g, Rectangle c, DateTime d, Color back)
        {
            ThemePalette t = Ui.T;
            Rectangle r = Rectangle.Inflate(c, -Ui.D(2), -Ui.D(2));
            bool other = d.Month != month.Month;
            bool sel = Selected.Contains(d);
            bool past = d < DateTime.Today;
            DayInfo info = Info != null ? Info(d) : new DayInfo();

            Color fill = sel ? Ui.Mix(t.Accent, back, t.Dark ? 0.18 : 0.10) : (d == hot ? t.BgHover : (info.Off ? t.BgInput : back));
            Ui.Fill(g, r, Ui.D(7), fill, sel ? t.Accent : (other ? Color.Empty : t.Border));

            Color fore = info.Holiday != null ? t.Danger : (Cz.DayIndex(d) >= 5 ? t.Muted : t.Text);
            if (other || past) fore = Ui.Mix(fore, fill, 0.55);
            int n = Ui.D(24);
            Rectangle num = new Rectangle(r.X + Ui.D(3), r.Y + Ui.D(3), n, n);
            if (d == DateTime.Today)
            {
                Ui.Fill(g, num, n / 2f, t.Accent, Color.Empty);
                fore = Ui.On(t.Accent);
            }
            Ui.Text(g, d.Day.ToString(), d == DateTime.Today ? Ui.SmallStrong : Ui.Small, num, fore, Ui.Center);
            if (info.Off) Ui.Text(g, "volno", Ui.Small, new Rectangle(num.Right, num.Y, r.Right - num.Right - Ui.D(6), n), t.Muted, Ui.Right);

            int ch = Ui.D(19), y = num.Bottom + Ui.D(2);
            int fit = Math.Max(0, (r.Bottom - Ui.D(3) - y) / (ch + Ui.D(2)));
            int show = info.Chips.Count <= fit ? info.Chips.Count : Math.Max(0, fit - 1);
            Color chip = Ui.Mix(t.Accent, back, t.Dark ? 0.30 : 0.16);
            if (past || other) chip = Ui.Mix(chip, back, 0.5);
            for (int i = 0; i < show; i++, y += ch + Ui.D(2))
            {
                Rectangle cr = new Rectangle(r.X + Ui.D(4), y, r.Width - Ui.D(8), ch);
                Ui.Fill(g, cr, Ui.D(4), chip, Color.Empty);
                string text = info.Chips[i];
                if (Ui.Width(text, Ui.Small) > cr.Width - Ui.D(10)) text = text.Substring(0, 5); // just the time
                Ui.Text(g, text, Ui.Small, Rectangle.Inflate(cr, -Ui.D(5), 0), past ? t.Muted : t.Text, Ui.Left);
            }
            if (show < info.Chips.Count)
            {
                string more = (show == 0 ? "" : "+") + Cz.Count(info.Chips.Count - show, "klik", "kliky", "kliků");
                if (fit > 0) Ui.Text(g, more, Ui.Small, new Rectangle(r.X + Ui.D(8), y, r.Width - Ui.D(10), ch), t.Muted, Ui.Left);
            }
            if (ShowRing && d == cursor) Ui.FocusRing(g, r, Ui.D(7));
        }
    }

    class Row
    {
        public object Tag;
        public string Title;
        public string Sub;
        public string Right;
        public string Icon;
        public Color? Tint;
        public bool HasToggle;
        public bool On;
        public bool Editable;
        public bool Muted;
    }

    // Scrollable list with a switch and edit / delete buttons in each row
    class RowList : UiControl
    {
        private readonly List<Row> rows = new List<Row>();
        private int scroll;
        private int current = -1;
        private int hotRow = -1;
        private int hotPart;            // 0 = row, 1 = switch, 2 = edit, 3 = delete
        private int dragFrom = -1;
        private int dragScroll;
        public string EmptyIcon = "calendar";
        public string EmptyText = "";
        public string EmptySub = "";
        public event Action<Row> Toggled;
        public event Action<Row> Edit;
        public event Action<Row> Delete;

        public RowList() { AccessibleRole = AccessibleRole.List; }

        private int RowH { get { return Ui.D(58); } }
        private int MaxScroll { get { return Math.Max(0, rows.Count * RowH - Height); } }

        public void SetRows(List<Row> list)
        {
            rows.Clear();
            rows.AddRange(list);
            if (current >= rows.Count) current = rows.Count - 1;
            scroll = Math.Min(scroll, MaxScroll);
            Invalidate();
        }

        protected override void OnResize(EventArgs e) { scroll = Math.Min(scroll, MaxScroll); base.OnResize(e); }

        private Rectangle RowRect(int i)
        {
            return new Rectangle(0, i * RowH - scroll, Width - (MaxScroll > 0 ? Ui.D(12) : 0), RowH);
        }

        private Rectangle Part(int i, int part)
        {
            Rectangle r = RowRect(i);
            int b = Ui.D(32), x = r.Right - Ui.D(4);
            bool ed = rows[i].Editable;
            if (part == 3) return ed ? new Rectangle(x - b, r.Y + (RowH - b) / 2, b, b) : Rectangle.Empty;
            if (part == 2) return ed ? new Rectangle(x - b * 2, r.Y + (RowH - b) / 2, b, b) : Rectangle.Empty;
            if (part == 1 && rows[i].HasToggle)
                return new Rectangle(x - (ed ? b * 2 + Ui.D(8) : 0) - Ui.D(38), r.Y + (RowH - Ui.D(20)) / 2, Ui.D(38), Ui.D(20));
            return Rectangle.Empty;
        }

        private int HitRow(Point p)
        {
            int i = (p.Y + scroll) / RowH;
            return p.X < RowRect(0).Right && i >= 0 && i < rows.Count ? i : -1;
        }

        private int HitPart(int i, Point p)
        {
            for (int k = 1; k <= 3; k++)
            {
                Rectangle r = Part(i, k);
                if (r != Rectangle.Empty && Rectangle.Inflate(r, Ui.D(2), Ui.D(6)).Contains(p)) return k;
            }
            return 0;
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            ScrollTo(scroll - Math.Sign(e.Delta) * RowH);
            base.OnMouseWheel(e);
        }

        private void ScrollTo(int v)
        {
            scroll = Math.Max(0, Math.Min(MaxScroll, v));
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (dragFrom >= 0)
            {
                ScrollTo(dragScroll + (e.Y - dragFrom) * rows.Count * RowH / Math.Max(1, Height));
                return;
            }
            int r = HitRow(e.Location), p = r >= 0 ? HitPart(r, e.Location) : 0;
            if (r == hotRow && p == hotPart) return;
            hotRow = r;
            hotPart = p;
            Cursor = p > 0 ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e) { hotRow = -1; base.OnMouseLeave(e); }

        protected override void OnMouseUp(MouseEventArgs e) { dragFrom = -1; base.OnMouseUp(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (MaxScroll > 0 && e.X > Width - Ui.D(12)) { dragFrom = e.Y; dragScroll = scroll; return; }
            int i = HitRow(e.Location);
            if (i < 0) return;
            current = i;
            Invalidate();
            Act(rows[i], e.Clicks == 2 && HitPart(i, e.Location) == 0 ? 2 : HitPart(i, e.Location));
        }

        private void Act(Row r, int part)
        {
            if (part == 1 && r.HasToggle) { r.On = !r.On; Invalidate(); if (Toggled != null) Toggled(r); }
            else if (part == 2 && r.Editable && Edit != null) Edit(r);
            else if (part == 3 && r.Editable && Delete != null) Delete(r);
        }

        protected override bool IsInputKey(Keys k) { return k == Keys.Up || k == Keys.Down || base.IsInputKey(k); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (rows.Count == 0) return;
            if (e.KeyCode == Keys.Up || e.KeyCode == Keys.Down)
            {
                current = Math.Max(0, Math.Min(rows.Count - 1, current + (e.KeyCode == Keys.Up ? -1 : 1)));
                if (current * RowH < scroll) scroll = current * RowH;
                if ((current + 1) * RowH > scroll + Height) scroll = (current + 1) * RowH - Height;
                AccessibleDescription = rows[current].Title + ", " + rows[current].Sub;
                Invalidate();
            }
            else if (current < 0) return;
            else if (e.KeyCode == Keys.Space) Act(rows[current], 1);
            else if (e.KeyCode == Keys.Enter) Act(rows[current], 2);
            else if (e.KeyCode == Keys.Delete) Act(rows[current], 3);
            else return;
            e.Handled = true;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            ThemePalette t = Ui.T;
            Graphics g = e.Graphics;
            Color back = Ui.BackOf(this);
            g.Clear(back);
            if (rows.Count == 0)
            {
                int ic = Ui.D(32), y = Math.Max(0, (Height - Ui.D(96)) / 2);
                Icons.Draw(g, EmptyIcon, new Rectangle((Width - ic) / 2, y, ic, ic), Ui.Mix(t.Muted, back, 0.6));
                Ui.Text(g, EmptyText, Ui.Strong, new Rectangle(0, y + ic + Ui.D(8), Width, Ui.D(22)), t.Text, Ui.Center);
                TextRenderer.DrawText(g, EmptySub, Ui.Small, new Rectangle(Ui.D(8), y + ic + Ui.D(32), Width - Ui.D(16), Ui.D(40)), t.Muted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                return;
            }
            for (int i = 0; i < rows.Count; i++)
            {
                Rectangle r = RowRect(i);
                if (r.Bottom < 0 || r.Y > Height) continue;
                Row w = rows[i];
                Color bg = i == hotRow ? Ui.Mix(t.BgHover, back, 0.5) : back;
                if (bg != back) Ui.Fill(g, Rectangle.Inflate(r, 0, -Ui.D(2)), Ui.D(7), bg, Color.Empty);
                else if (i > 0 && i - 1 != hotRow) using (Pen p = new Pen(Ui.Mix(t.Border, back, 0.7))) g.DrawLine(p, Ui.D(8), r.Y, r.Right - Ui.D(8), r.Y);

                bool dim = w.Muted || (w.HasToggle && !w.On);
                int x = Ui.D(10);
                if (w.Icon != null)
                {
                    int ic = Ui.D(20);
                    Icons.Draw(g, w.Icon, new Rectangle(x, r.Y + (RowH - ic) / 2, ic, ic), dim ? Ui.Mix(t.Muted, bg, 0.6) : (w.Tint ?? t.Accent));
                    x += Ui.D(32);
                }
                int right = r.Right - Ui.D(8);
                for (int k = 1; k <= 3; k++)
                {
                    Rectangle pr = Part(i, k);
                    if (pr == Rectangle.Empty) continue;
                    right = Math.Min(right, pr.X - Ui.D(8));
                    bool hp = i == hotRow && hotPart == k;
                    if (k == 1) { Toggle.DrawSwitch(g, pr, w.On, hp, bg); continue; }
                    if (hp) Ui.Fill(g, pr, Ui.D(6), t.Border, Color.Empty);
                    int ic = Ui.D(17);
                    Icons.Draw(g, k == 2 ? "edit" : "trash", new Rectangle(pr.X + (pr.Width - ic) / 2, pr.Y + (pr.Height - ic) / 2, ic, ic), hp ? (k == 2 ? t.Text : t.Danger) : t.Muted);
                }
                if (!string.IsNullOrEmpty(w.Right))
                {
                    int rw = Ui.Width(w.Right, Ui.Small) + Ui.D(4);
                    Ui.Text(g, w.Right, Ui.Small, new Rectangle(right - rw, r.Y, rw, RowH), t.Muted, Ui.Right);
                    right -= rw + Ui.D(8);
                }
                Ui.Text(g, w.Title, Ui.Strong, new Rectangle(x, r.Y + Ui.D(9), right - x, Ui.D(20)), dim ? t.Muted : t.Text, Ui.Left);
                Ui.Text(g, w.Sub, Ui.Small, new Rectangle(x, r.Y + Ui.D(30), right - x, Ui.D(18)), t.Muted, Ui.Left);
                if (ShowRing && i == current) Ui.FocusRing(g, Rectangle.Inflate(r, 0, -Ui.D(2)), Ui.D(7));
            }
            if (MaxScroll > 0)
            {
                int total = rows.Count * RowH, th = Math.Max(Ui.D(24), Height * Height / total);
                int ty = (int)((long)(Height - th) * scroll / MaxScroll);
                Ui.Fill(g, new Rectangle(Width - Ui.D(7), ty, Ui.D(5), th), Ui.D(3), Hover ? t.Muted : t.Border, Color.Empty);
            }
        }
    }

    // Scrollable text: headings and paragraphs in turn
    class TextView : UiControl
    {
        private readonly string[] texts;
        private int scroll;
        private int total;
        private const TextFormatFlags Wrap = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;

        public TextView(string[] headingsAndTexts)
        {
            texts = headingsAndTexts;
            AccessibleRole = AccessibleRole.Text;
            AccessibleDescription = string.Join("\n", texts);
        }

        private void ScrollTo(int v)
        {
            scroll = Math.Max(0, Math.Min(Math.Max(0, total - Height), v));
            Invalidate();
        }

        protected override void OnMouseWheel(MouseEventArgs e) { ScrollTo(scroll - Math.Sign(e.Delta) * Ui.D(60)); base.OnMouseWheel(e); }
        protected override void OnResize(EventArgs e) { scroll = 0; base.OnResize(e); }
        protected override bool IsInputKey(Keys k) { return k == Keys.Up || k == Keys.Down || base.IsInputKey(k); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            int d = e.KeyCode == Keys.Up ? -Ui.D(40) : e.KeyCode == Keys.Down ? Ui.D(40) : e.KeyCode == Keys.PageUp ? -Height : e.KeyCode == Keys.PageDown ? Height : 0;
            if (d == 0) return;
            ScrollTo(scroll + d);
            e.Handled = true;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Ui.BackOf(this));
            int y = -scroll, w = Width - Ui.D(16);
            for (int i = 0; i < texts.Length; i++)
            {
                bool head = i % 2 == 0;
                Font f = head ? Ui.H2 : Ui.Body;
                int h = TextRenderer.MeasureText(g, texts[i], f, new Size(w, int.MaxValue), Wrap).Height;
                if (y + h > 0 && y < Height) TextRenderer.DrawText(g, texts[i], f, new Rectangle(0, y, w, h), head ? Ui.T.Text : Ui.T.Muted, Wrap);
                y += h + Ui.D(head ? 4 : 18);
            }
            total = y + scroll;
            if (total > Height)
            {
                int th = Math.Max(Ui.D(24), Height * Height / total), ty = (Height - th) * scroll / (total - Height);
                Ui.Fill(g, new Rectangle(Width - Ui.D(7), ty, Ui.D(5), th), Ui.D(3), Hover ? Ui.T.Muted : Ui.T.Border, Color.Empty);
            }
            if (ShowRing) Ui.FocusRing(g, ClientRectangle, Ui.D(7));
        }
    }

    // Short message at the bottom of the window
    class Toast : UiControl
    {
        private readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        private bool problem;

        public Toast()
        {
            Visible = false;
            TabStop = false;
            SetStyle(ControlStyles.Selectable, false);
            AccessibleRole = AccessibleRole.Alert;
            timer.Tick += delegate { timer.Stop(); Visible = false; };
            Click += delegate { Visible = false; };
        }

        public void Say(string text, bool isProblem)
        {
            problem = isProblem;
            Text = text;
            AccessibleName = text;
            Size = new Size(Math.Min(Parent.Width - Ui.D(40), Ui.Width(text, Ui.Body) + Ui.D(66)), Ui.D(44));
            Location = new Point((Parent.Width - Width) / 2, Parent.Height - Height - Ui.D(20));
            Visible = true;
            BringToFront();
            timer.Stop();
            timer.Interval = isProblem ? 7000 : 3500;
            timer.Start();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) timer.Dispose();
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Ui.BackOf(this));
            Color fill = Ui.T.Dark ? Color.FromArgb(238, 241, 246) : Color.FromArgb(32, 38, 48);
            Ui.Fill(g, ClientRectangle, Ui.D(9), fill, Color.Empty);
            int ic = Ui.D(18);
            Color fore = Ui.On(fill);
            Icons.Draw(g, problem ? "warn" : "check", new Rectangle(Ui.D(16), (Height - ic) / 2, ic, ic), fore);
            Ui.Text(g, Text, Ui.Body, new Rectangle(Ui.D(44), 0, Width - Ui.D(54), Height), fore, Ui.Left);
        }
    }

    // ===================================================================
    //  Dialogs
    // ===================================================================
    class Dlg : Form
    {
        private Btn main;

        public Dlg(string title, int w, int h)
        {
            Text = title;
            AutoScaleMode = AutoScaleMode.None;
            Font = Ui.Body;
            BackColor = Ui.T.BgCard;
            ForeColor = Ui.T.Text;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ShowIcon = false;
            KeyPreview = true;
            ClientSize = new Size(Ui.D(w), Ui.D(h));
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            NativeMethods.StyleCaption(Handle, Ui.T.Dark, Ui.T.BgCard, Ui.T.Text);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); e.Handled = true; }
            else if (e.KeyCode == Keys.Enter && main != null && ActiveControl is Field)
            {
                e.Handled = e.SuppressKeyPress = true;
                main.Press();
            }
            base.OnKeyDown(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            foreach (Control c in Controls) Ui.Tip.SetToolTip(c, null); // the shared tooltip would keep them alive
            base.OnFormClosed(e);
        }

        protected T Put<T>(T c, int x, int y, int w, int h) where T : Control
        {
            c.SetBounds(Ui.D(x), Ui.D(y), Ui.D(w), Ui.D(h));
            Controls.Add(c);
            return c;
        }

        protected Lbl Caption(string text, int x, int y, int w, Control target)
        {
            Field f = target as Field;
            if (f != null) f.Box.AccessibleName = text; else if (target != null) target.AccessibleName = text;
            return Put(new Lbl(text, Ui.Small, true), x, y, w, 18);
        }

        // Buttons bottom right; the first one is the main one
        protected void Footer(params Btn[] buttons)
        {
            main = buttons[0];
            int x = ClientSize.Width - Ui.D(24);
            foreach (Btn b in buttons)
            {
                int w = Math.Max(Ui.D(96), b.Preferred);
                x -= w;
                b.SetBounds(x, ClientSize.Height - Ui.D(56), w, Ui.D(36));
                x -= Ui.D(10);
                Controls.Add(b);
            }
            for (int i = buttons.Length - 1; i >= 0; i--) buttons[i].TabIndex = 1000 + buttons.Length - i;
        }

        // Full-screen picker. The windows are made transparent, hiding a modal dialog would close it.
        protected bool Pick(string label, NumField x, NumField y)
        {
            List<Form> hidden = new List<Form>();
            for (Form f = this; f != null; f = f.Owner) hidden.Add(f);
            foreach (Form f in hidden) f.Opacity = 0;
            try
            {
                using (ScreenPicker p = new ScreenPicker(label))
                {
                    if (p.ShowDialog(this) != DialogResult.OK) return false;
                    x.Number = p.Picked.X;
                    y.Number = p.Picked.Y;
                    return true;
                }
            }
            finally
            {
                foreach (Form f in hidden) f.Opacity = 1;
                Activate();
            }
        }
    }

    class MsgDlg : Dlg
    {
        private int answer = -1;

        private MsgDlg(string title, string text, BtnKind mainKind, string[] buttons)
            : base(title, 460, 176)
        {
            Lbl l = Put(new Lbl(text, Ui.Body, false), 24, 20, 412, 84);
            l.TextAlign = ContentAlignment.TopLeft;
            l.AutoEllipsis = false;
            Btn[] b = new Btn[buttons.Length];
            for (int i = 0; i < b.Length; i++)
            {
                int n = i;
                b[i] = new Btn(buttons[i], null, i == 0 ? mainKind : BtnKind.Soft, delegate { answer = n; DialogResult = DialogResult.OK; });
            }
            Footer(b);
            ActiveControl = b[0];
        }

        // Index of the clicked button, -1 = closed
        public static int Ask(Form owner, string title, string text, BtnKind mainKind, params string[] buttons)
        {
            using (MsgDlg d = new MsgDlg(title, text, mainKind, buttons))
            {
                if (owner != null && owner.Visible) d.ShowDialog(owner);
                else { d.StartPosition = FormStartPosition.CenterScreen; d.TopMost = true; d.ShowDialog(); }
                return d.answer;
            }
        }
    }

    // Dimmed overlay across all monitors, a left click picks the position
    class ScreenPicker : Form
    {
        private readonly string label;
        private Point mouse;
        public Point Picked { get; private set; }

        public ScreenPicker(string target)
        {
            label = target;
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            Bounds = SystemInformation.VirtualScreen;
            BackColor = Color.FromArgb(18, 22, 30);
            Opacity = 0.5;
            Cursor = Cursors.Cross;
            KeyPreview = true;
            DoubleBuffered = true;
            mouse = PointToLocal(Cursor.Position);
        }

        private Point PointToLocal(Point p) { return new Point(p.X - Left, p.Y - Top); }

        protected override void OnMouseMove(MouseEventArgs e) { mouse = e.Location; Invalidate(); base.OnMouseMove(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Picked = Cursor.Position;
            DialogResult = e.Button == MouseButtons.Left ? DialogResult.OK : DialogResult.Cancel;
            base.OnMouseDown(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) DialogResult = DialogResult.Cancel;
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (Pen cross = new Pen(Color.FromArgb(120, 200, 255), 1f))
            {
                g.DrawLine(cross, 0, mouse.Y, Width, mouse.Y);
                g.DrawLine(cross, mouse.X, 0, mouse.X, Height);
            }
            using (Pen ring = new Pen(Color.White, 2f)) g.DrawEllipse(ring, mouse.X - 12, mouse.Y - 12, 24, 24);

            Rectangle prim = Screen.PrimaryScreen.Bounds;
            string text = "Klikni na místo: " + label + "     Esc nebo pravé tlačítko = zrušit";
            int w = Ui.Width(text, Ui.H2) + Ui.D(48), h = Ui.D(48);
            Rectangle r = new Rectangle(prim.X - Left + (prim.Width - w) / 2, prim.Y - Top + Ui.D(28), w, h);
            Ui.Fill(g, r, Ui.D(10), Color.Black, Color.White);
            Ui.Text(g, text, Ui.H2, r, Color.White, Ui.Center);

            Point abs = new Point(mouse.X + Left, mouse.Y + Top);
            int cw = Ui.D(150), ch = Ui.D(28);
            int cx = mouse.X + cw + Ui.D(30) > Width ? mouse.X - cw - Ui.D(18) : mouse.X + Ui.D(18);
            int cy = mouse.Y + ch + Ui.D(30) > Height ? mouse.Y - ch - Ui.D(18) : mouse.Y + Ui.D(18);
            Rectangle c = new Rectangle(cx, cy, cw, ch);
            Ui.Fill(g, c, Ui.D(6), Color.Black, Color.Empty);
            Ui.Text(g, "X " + abs.X + "   Y " + abs.Y, Ui.Strong, c, Color.White, Ui.Center);
        }
    }

    // Small countdown over other windows; mouse clicks pass through it
    class MiniTimer : Form
    {
        private string title = "";
        private string time = "";

        public MiniTimer()
        {
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Size = new Size(Ui.D(196), Ui.D(40));
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= NativeMethods.WS_EX_LAYERED | NativeMethods.WS_EX_TRANSPARENT | NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE;
                return cp;
            }
        }

        public void ShowAt(int corner)
        {
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            int m = Ui.D(12);
            int x = corner == 4 ? wa.Left + (wa.Width - Width) / 2 : (corner == 2 || corner == 3 ? wa.Left + m : wa.Right - Width - m);
            int y = corner == 0 || corner == 2 ? wa.Bottom - Height - m : wa.Top + m;
            Location = new Point(x, y);
            using (GraphicsPath p = Ui.Round(new RectangleF(0, 0, Width, Height), Ui.D(9))) Region = new Region(p);
            if (!Visible) Show();
            // A layered window is invisible until its opacity is set
            NativeMethods.SetLayeredWindowAttributes(Handle, 0, 240, NativeMethods.LWA_ALPHA);
            NativeMethods.SetWindowPos(Handle, NativeMethods.HWND_TOPMOST, x, y, Width, Height, NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
        }

        public void SetState(string name, TimeSpan left)
        {
            string s = Cz.Countdown(left);
            if (name == title && s == time) return;
            title = name;
            time = s;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Ui.T.BgCard);
            Ui.Fill(g, ClientRectangle, Ui.D(9), Ui.T.BgCard, Ui.T.Accent);
            int tw = Ui.Width(time, Ui.Strong) + Ui.D(4);
            Ui.Text(g, title, Ui.Small, new Rectangle(Ui.D(14), 0, Width - tw - Ui.D(36), Height), Ui.T.Muted, Ui.Left);
            Ui.Text(g, time, Ui.Strong, new Rectangle(Width - tw - Ui.D(14), 0, tw, Height), Ui.T.Text, Ui.Right);
        }
    }

    // Create or edit a planned click
    class PlanDialog : Dlg
    {
        private const int HOTKEY_ID = 0x4B4D;
        private readonly AppSettings settings;
        private readonly bool isNew;
        private readonly Field name, time;
        private readonly Segment repeat, days, side;
        private readonly MonthView month;
        private readonly NumField x, y, count, interval, jitter;
        private readonly Lbl repeatNote, hotkeyNote, next, error;
        private bool hotkey;

        public ClickPlan Plan { get; private set; }
        public bool StartPlanner { get; private set; }

        public PlanDialog(AppSettings s, ClickPlan source, bool createNew, bool plannerOn)
            : base(createNew ? "Nový klik" : "Upravit klik", 760, 548)
        {
            settings = s;
            isNew = createNew;
            Plan = source.Clone();

            name = new Field(Plan.Name, null);
            Caption("Název (nepovinný)", 24, 18, 340, name);
            Put(name, 24, 38, 340, 36);

            time = new Field(Cz.Time(Plan.Time), null);
            Caption("Čas", 24, 86, 150, time);
            Put(time, 24, 106, 142, 36);
            Put(new Btn("+1 min", null, BtnKind.Soft, delegate { FromNow(1); }) { TextFont = Ui.Small }, 174, 106, 60, 36).Hint("Za minutu od teď");
            Put(new Btn("+5 min", null, BtnKind.Soft, delegate { FromNow(5); }) { TextFont = Ui.Small }, 239, 106, 60, 36).Hint("Za 5 minut od teď");
            Put(new Btn("+1 h", null, BtnKind.Soft, delegate { FromNow(60); }) { TextFont = Ui.Small }, 304, 106, 60, 36).Hint("Za hodinu od teď");
            Ui.Tip.SetToolTip(time.Box, "Stačí 15:00, 1500 i přesně 15:00:05.250");

            repeat = new Segment(new string[] { "Vybrané dny", "Denně", "Po–Pá", "Vlastní" }, (int)Plan.Repeat, false);
            Caption("Kdy", 24, 154, 340, repeat);
            Put(repeat, 24, 174, 340, 36);

            month = Put(new MonthView(true), 24, 222, 340, 240);
            foreach (DateTime d in Plan.Dates) month.Selected.Add(d);
            if (Plan.Dates.Count > 0)
            {
                DateTime first = Plan.Dates.Min;
                foreach (DateTime d in Plan.Dates) if (d >= DateTime.Today) { first = d; break; }
                month.ShowDay(first);
            }
            days = Put(new Segment(Cz.DayShort, Plan.DayMask, true), 24, 222, 340, 36);
            days.AccessibleName = "Dny v týdnu";
            repeatNote = Put(new Lbl("", Ui.Small, true), 24, 266, 340, 60);
            repeatNote.TextAlign = ContentAlignment.TopLeft;

            x = new NumField(Plan.X, -20000, 20000, "X");
            y = new NumField(Plan.Y, -20000, 20000, "Y");
            Caption("Místo na obrazovce", 396, 18, 340, x);
            y.Box.AccessibleName = "Souřadnice Y";
            Put(x, 396, 38, 165, 36);
            Put(y, 571, 38, 165, 36);
            Put(new Btn("Vybrat na obrazovce", "target", BtnKind.Soft, delegate { Pick(string.IsNullOrEmpty(name.Value) ? "klik" : name.Value, x, y); }), 396, 86, 340, 36);
            hotkeyNote = Put(new Lbl("", Ui.Small, true), 396, 126, 340, 18);

            count = new NumField(Plan.Count, 1, 1000, "×");
            interval = new NumField(Plan.IntervalMs, 10, 60000, "ms");
            Caption("Počet kliků", 396, 154, 165, count);
            Put(count, 396, 174, 165, 36);
            Caption("Rozestup mezi kliky", 571, 154, 165, interval);
            Put(interval, 571, 174, 165, 36);

            jitter = new NumField(Plan.JitterSec, 0, 86400, "s");
            side = new Segment(new string[] { "Později", "Dříve" }, Plan.JitterBefore ? 1 : 0, false);
            Caption("Náhodný posun až o", 396, 222, 165, jitter);
            Put(jitter, 396, 242, 165, 36);
            Caption("Směr posunu", 571, 222, 165, side);
            Put(side, 571, 242, 165, 36);
            Put(new Lbl("0 = klikne přesně na čas", Ui.Small, true), 396, 282, 340, 18);

            next = Put(new Lbl("", Ui.Strong, false), 396, 330, 340, 60);
            next.TextAlign = ContentAlignment.TopLeft;
            next.AutoEllipsis = false;

            error = Put(new Lbl("", Ui.Small, false), 24, 500, 330, 36);
            error.SetTint(Ui.T.Danger);

            Btn cancel = new Btn("Zrušit", null, BtnKind.Ghost, delegate { DialogResult = DialogResult.Cancel; });
            if (plannerOn)
                Footer(new Btn("Uložit", null, BtnKind.Primary, delegate { Finish(false); }), cancel);
            else
                Footer(new Btn("Uložit a zapnout", "play", BtnKind.Primary, delegate { Finish(true); }),
                       new Btn("Jen uložit", null, BtnKind.Soft, delegate { Finish(false); }), cancel);

            repeat.Changed += delegate { SyncRepeat(); UpdateNext(); };
            days.Changed += delegate { UpdateNext(); };
            month.SelectionChanged += UpdateNext;
            time.Box.TextChanged += delegate { UpdateNext(); };
            time.Box.LostFocus += delegate
            {
                TimeSpan t;
                if (Cz.TryTime(time.Value, out t)) time.Value = Cz.Time(t);
            };
            count.Box.TextChanged += delegate { SyncRepeat(); };
            SyncRepeat();
            UpdateNext();
            ActiveControl = isNew ? time : name;
        }

        private void FromNow(int minutes)
        {
            DateTime t = DateTime.Now.AddMinutes(minutes);
            time.Value = Cz.Time(new TimeSpan(t.Hour, t.Minute, t.Second));
            if (repeat.Index == 0)
            {
                month.Selected.Clear();
                month.Selected.Add(t.Date);
                month.ShowDay(t.Date);
            }
            UpdateNext();
        }

        private void SyncRepeat()
        {
            RepeatKind k = (RepeatKind)repeat.Index;
            month.Visible = k == RepeatKind.Dates;
            days.Visible = k == RepeatKind.Weekly;
            repeatNote.Visible = k != RepeatKind.Dates;
            repeatNote.Top = Ui.D(k == RepeatKind.Weekly ? 268 : 224);
            string holidays = settings.SkipHolidays ? " Státní svátky a dny označené jako volno se vynechají." : " Dny označené jako volno se vynechají.";
            repeatNote.Text = k == RepeatKind.Daily ? "Každý den včetně víkendů a svátků. Dny označené jako volno se vynechají."
                : (k == RepeatKind.Workdays ? "Od pondělí do pátku." : "Každý týden ve zvolené dny.") + holidays;
            interval.Enabled = count.Number > 1;
        }

        private bool Collect(ClickPlan p, out string problem)
        {
            problem = null;
            TimeSpan t;
            if (!Cz.TryTime(time.Value, out t)) { problem = "Zadej čas, třeba 15:00 nebo 15:00:05."; return false; }
            p.Name = name.Value.Trim();
            p.Time = t;
            p.X = x.Number;
            p.Y = y.Number;
            p.Count = count.Number;
            p.IntervalMs = interval.Number;
            p.JitterSec = jitter.Number;
            p.JitterBefore = side.Index == 1;
            p.Repeat = (RepeatKind)repeat.Index;
            p.DayMask = days.Mask;
            p.Dates.Clear();
            DateTime now = DateTime.Now;
            if (p.Repeat == RepeatKind.Dates)
            {
                if (month.Selected.Count == 0) { problem = "Vyber v kalendáři aspoň jeden den."; return false; }
                foreach (DateTime d in month.Selected) if (d + t > now) p.Dates.Add(d);
                if (p.Dates.Count == 0) { problem = "Tenhle čas už proběhl. Vyber pozdější den nebo čas."; return false; }
            }
            if (p.Repeat == RepeatKind.Weekly && p.DayMask == 0) { problem = "Vyber aspoň jeden den v týdnu."; return false; }
            return true;
        }

        private void UpdateNext()
        {
            ClickPlan p = Plan.Clone();
            string problem;
            if (!Collect(p, out problem)) { next.Text = problem; next.SetTint(Ui.T.Muted); return; }
            p.Enabled = true;
            p.LastRun = DateTime.MinValue;
            DateTime? d = p.NextDay(DateTime.Now, settings);
            next.SetTint(null);
            next.Text = d == null ? "Žádný klik v dohledné době."
                : "Klikne " + Cz.RelDay(d.Value) + " v " + Cz.Time(p.Time) + (p.Repeat == RepeatKind.Dates && p.Dates.Count == 1 ? "." :
                    p.Repeat == RepeatKind.Dates ? ", celkem " + Cz.Count(p.Dates.Count, "den", "dny", "dnů") + "." : ", pak " + p.RepeatText + ".");
        }

        private void Finish(bool start)
        {
            TimeSpan before = Plan.Time;
            string problem;
            ClickPlan p = Plan.Clone();
            if (!Collect(p, out problem))
            {
                error.Text = problem;
                TimeSpan t;
                if (!Cz.TryTime(time.Value, out t)) { time.Error = true; time.Box.Focus(); }
                return;
            }
            if (p.Time != before) p.LastRun = DateTime.MinValue; // a changed time may run again the same day
            if (start) p.Enabled = true;
            p.Quick = false; // an edited quick action becomes a normal plan
            p.ActiveFrom = DateTime.Now;
            Plan = p;
            StartPlanner = start;
            DialogResult = DialogResult.OK;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            hotkey = NativeMethods.RegisterHotKey(Handle, HOTKEY_ID, 0, (uint)settings.HotkeyKey);
            hotkeyNote.Text = hotkey
                ? "Nebo najeď myší na místo a stiskni " + settings.HotkeyName + "."
                : "Klávesu " + settings.HotkeyName + " používá jiný program, změň ji v Nastavení.";
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            if (hotkey) NativeMethods.UnregisterHotKey(Handle, HOTKEY_ID);
            hotkey = false;
            base.OnHandleDestroyed(e);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeMethods.WM_HOTKEY && m.WParam.ToInt32() == HOTKEY_ID)
            {
                Point p = Cursor.Position;
                x.Number = p.X;
                y.Number = p.Y;
                hotkeyNote.Text = "Zachyceno: X " + p.X + ", Y " + p.Y;
                hotkeyNote.SetTint(Ui.T.Success);
                return;
            }
            base.WndProc(ref m);
        }
    }

    // Times and positions of the two quick actions
    class QuickDialog : Dlg
    {
        private readonly AppSettings settings;
        private readonly Field[] time = new Field[2];
        private readonly NumField[] jitter = new NumField[2];
        private readonly NumField[] x = new NumField[2];
        private readonly NumField[] y = new NumField[2];

        public QuickDialog(AppSettings s) : base("Rychlé akce", 640, 344)
        {
            settings = s;
            Column(0, 24, "Odchod", s.LeaveTime, s.LeaveJitter, "Náhodně později až o", s.LeaveX, s.LeaveY);
            Column(1, 332, "Příchod", s.ArriveTime, s.ArriveJitter, "Náhodně dříve až o", s.ArriveX, s.ArriveY);
            Footer(new Btn("Uložit", null, BtnKind.Primary, Finish),
                   new Btn("Zrušit", null, BtnKind.Ghost, delegate { DialogResult = DialogResult.Cancel; }));
            ActiveControl = time[0];
        }

        private void Column(int i, int left, string title, string t, int j, string jitterLabel, int px, int py)
        {
            Put(new Lbl(title, Ui.H2, false), left, 18, 284, 26);
            time[i] = new Field(t, null);
            Caption("Čas", left, 54, 137, time[i]);
            Put(time[i], left, 74, 137, 36);
            jitter[i] = new NumField(j, 0, 86400, "s");
            Caption(jitterLabel, left + 147, 54, 140, jitter[i]);
            Put(jitter[i], left + 147, 74, 137, 36);
            x[i] = new NumField(px, -20000, 20000, "X");
            y[i] = new NumField(py, -20000, 20000, "Y");
            Caption("Místo na obrazovce", left, 126, 284, x[i]);
            y[i].Box.AccessibleName = "Souřadnice Y";
            Put(x[i], left, 146, 137, 36);
            Put(y[i], left + 147, 146, 137, 36);
            Put(new Btn("Vybrat na obrazovce", "target", BtnKind.Soft, delegate { Pick(title, x[i], y[i]); }), left, 194, 284, 36);
            if (i == 0) Put(new Lbl("Příchod se plánuje na nejbližší pracovní den.", Ui.Small, true), left, 246, 592, 20);
        }

        private void Finish()
        {
            TimeSpan[] t = new TimeSpan[2];
            for (int i = 0; i < 2; i++)
            {
                if (Cz.TryTime(time[i].Value, out t[i])) continue;
                time[i].Error = true;
                time[i].Box.Focus();
                return;
            }
            settings.LeaveTime = Cz.Time(t[0]);
            settings.LeaveJitter = jitter[0].Number;
            settings.LeaveX = x[0].Number;
            settings.LeaveY = y[0].Number;
            settings.ArriveTime = Cz.Time(t[1]);
            settings.ArriveJitter = jitter[1].Number;
            settings.ArriveX = x[1].Number;
            settings.ArriveY = y[1].Number;
            settings.QuickReady = true;
            DialogResult = DialogResult.OK;
        }
    }

    // ===================================================================
    //  Pages
    // ===================================================================
    abstract class Page : Panel, IThemed
    {
        protected readonly MainForm M;
        protected readonly Lbl Title;
        protected readonly Lbl Sub;
        private bool ready;
        protected const int Pad = 28;
        protected const int Top0 = 92;

        protected Page(MainForm main, string title, string sub)
        {
            M = main;
            DoubleBuffered = true;
            Dock = DockStyle.Fill;
            Visible = false;
            Title = new Lbl(title, Ui.H1, false);
            Sub = new Lbl(sub, Ui.Body, true);
            Controls.Add(Title);
            Controls.Add(Sub);
        }

        public virtual void ApplyTheme() { BackColor = Ui.T.BgApp; }
        public virtual void Reload() { }
        public virtual void Tick() { }
        protected abstract void Arrange(int w, int h);

        // Called once the page has all its controls
        public void Start()
        {
            ready = true;
            PerformLayout();
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (!ready || Width < 50) return;
            Title.SetBounds(Ui.D(Pad), Ui.D(20), Width - Ui.D(Pad * 2 + 200), Ui.D(38));
            Sub.SetBounds(Ui.D(Pad) + Ui.D(1), Ui.D(58), Width - Ui.D(Pad * 2 + 200), Ui.D(20));
            Arrange(Width, Height);
        }

        // Main button of the page, top right
        protected void PlaceAction(Btn b)
        {
            int w = b.Preferred;
            b.SetBounds(Width - Ui.D(Pad) - w, Ui.D(30), w, Ui.D(38));
        }
    }

    // Large countdown
    class Hero : Card
    {
        private readonly MainForm main;
        private readonly Btn action;

        public Hero(MainForm m)
        {
            main = m;
            action = new Btn("", "play", BtnKind.Primary, delegate { main.HeroAction(); });
            Controls.Add(action);
        }

        public void Sync()
        {
            bool on = main.Planner.Armed;
            bool any = on || main.Planner.HasFuture();
            action.Text = on ? "Vypnout plánovač" : (any ? "Zapnout plánovač" : "Naplánovat klik");
            action.AccessibleName = action.Text;
            action.Icon = on ? "stop" : (any ? "play" : "plus");
            action.Kind = on ? BtnKind.Soft : BtnKind.Primary;
            PerformLayout();
            Invalidate(true);
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (action == null) return;
            int w = action.Preferred + Ui.D(8);
            action.SetBounds(Width - w - Ui.D(24), (Height - Ui.D(42)) / 2, w, Ui.D(42));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            ThemePalette t = Ui.T;
            Graphics g = e.Graphics;
            Occurrence next = main.Planner.Next;
            int x = Ui.D(26), w = action.Left - x - Ui.D(16);
            string cap, big, sub;
            Color capColor = t.Muted;
            if (main.Planner.Armed && next != null)
            {
                cap = "Další klik za";
                capColor = t.Accent;
                big = Cz.Countdown(next.At - DateTime.Now);
                sub = next.Plan.Title + "  ·  " + Cz.RelDay(next.Day) + " " + Cz.Time(next.Plan.Time);
            }
            else
            {
                DateTime? when;
                ClickPlan p = main.Nearest(out when);
                if (p != null)
                {
                    cap = "Plánovač je vypnutý, nic se neklikne";
                    capColor = t.Warning;
                    big = Cz.Time(p.Time);
                    sub = "První na řadě: " + p.Title + "  ·  " + Cz.RelDay(when.Value);
                }
                else
                {
                    cap = "Zatím nic v plánu";
                    big = "––:––";
                    sub = "Přidej klik nebo použij rychlou akci.";
                }
            }
            Ui.Text(g, cap, Ui.SmallStrong, new Rectangle(x, Ui.D(22), w, Ui.D(20)), capColor, Ui.Left);
            Ui.Text(g, big, Ui.Clock, new Rectangle(x - Ui.D(2), Ui.D(42), w, Ui.D(64)), t.Text, Ui.Left);
            Ui.Text(g, sub, Ui.Body, new Rectangle(x, Ui.D(108), w, Ui.D(22)), t.Muted, Ui.Left);

            if (main.Planner.Armed && next != null)
            {
                double total = (next.At - main.Planner.WaitingSince).TotalSeconds;
                double part = total <= 0 ? 1 : Math.Max(0, Math.Min(1, (DateTime.Now - main.Planner.WaitingSince).TotalSeconds / total));
                Rectangle bar = new Rectangle(x, Height - Ui.D(18), Width - x * 2, Ui.D(4));
                Ui.Fill(g, bar, Ui.D(2), t.BgHover, Color.Empty);
                int bw = (int)(bar.Width * part);
                if (bw > Ui.D(4)) Ui.Fill(g, new Rectangle(bar.X, bar.Y, bw, bar.Height), Ui.D(2), t.Accent, Color.Empty);
            }
        }
    }

    class HomePage : Page
    {
        private readonly Hero hero;
        private readonly Card quick, upcoming;
        private readonly Btn btnNew, btnLeave, btnBoth, btnSetup, btnCancel;
        private readonly Lbl quickTitle, quickInfo, upTitle;
        private readonly RowList list;

        public HomePage(MainForm m) : base(m, "Přehled", "")
        {
            btnNew = new Btn("Nový klik", "plus", BtnKind.Soft, delegate { M.NewPlan(null); });
            btnNew.Hint("Ctrl+N");
            Controls.Add(btnNew);
            hero = new Hero(m);
            Controls.Add(hero);

            quick = new Card();
            Controls.Add(quick);
            quickTitle = new Lbl("Rychlé akce", Ui.H2, false);
            quickInfo = new Lbl("", Ui.Small, true);
            quickInfo.TextAlign = ContentAlignment.TopLeft;
            btnLeave = new Btn("Odchod", "out", BtnKind.Primary, delegate { M.RunQuick(false); });
            btnBoth = new Btn("Odchod + příchod", "swap", BtnKind.Soft, delegate { M.RunQuick(true); });
            btnSetup = new Btn("", "edit", BtnKind.Ghost, delegate { M.SetupQuick(); }).Hint("Upravit časy a místa rychlých akcí");
            btnCancel = new Btn("Zrušit rychlou akci", "cross", BtnKind.Soft, delegate { M.CancelQuick(); });
            quick.Controls.AddRange(new Control[] { quickTitle, btnSetup, btnLeave, btnBoth, btnCancel, quickInfo });

            upcoming = new Card();
            Controls.Add(upcoming);
            upTitle = new Lbl("Nejbližší kliky", Ui.H2, false);
            list = new RowList { EmptyIcon = "clock", EmptyText = "Nic v plánu", EmptySub = "Naplánované kliky uvidíš tady." };
            list.AccessibleName = "Nejbližší kliky";
            list.Edit += delegate(Row r) { M.EditPlan((ClickPlan)r.Tag); };
            list.Delete += delegate(Row r) { M.DeletePlan((ClickPlan)r.Tag); };
            upcoming.Controls.AddRange(new Control[] { upTitle, list });
        }

        public override void Reload()
        {
            Sub.Text = M.Settings.ShowFooterQuote ? M.Settings.FooterQuote : Cz.Cap(Cz.LongDate(DateTime.Today));
            hero.Sync();

            AppSettings s = M.Settings;
            List<string> planned = new List<string>();
            foreach (ClickPlan p in s.Plans)
            {
                DateTime? w = p.Quick ? M.Planner.NextPlanned(p) : null;
                if (w != null) planned.Add(p.Title + " " + Cz.RelDay(w.Value) + " v " + Cz.Time(p.Time));
            }
            bool active = planned.Count > 0;
            btnLeave.Visible = btnBoth.Visible = !active;
            btnCancel.Visible = active;
            quickInfo.Text = active ? string.Join("\n", planned.ToArray())
                : "Odchod " + s.LeaveTime + " (+" + s.LeaveJitter + " s)\nPříchod " + s.ArriveTime + " (−" + s.ArriveJitter + " s)";

            List<KeyValuePair<DateTime, Row>> l = new List<KeyValuePair<DateTime, Row>>();
            foreach (ClickPlan p in s.Plans)
            {
                DateTime? w = M.Planner.NextPlanned(p);
                if (w == null) continue;
                l.Add(new KeyValuePair<DateTime, Row>(w.Value, new Row
                {
                    Tag = p, Title = p.Title, Icon = "clock", Editable = true, Sub = p.RepeatText + "  ·  " + p.Details,
                    Right = Cz.RelDay(w.Value) + "  " + Cz.Time(p.Time)
                }));
            }
            l.Sort(delegate(KeyValuePair<DateTime, Row> a, KeyValuePair<DateTime, Row> b) { return a.Key.CompareTo(b.Key); });
            List<Row> rows = new List<Row>();
            foreach (KeyValuePair<DateTime, Row> k in l) rows.Add(k.Value);
            list.SetRows(rows);
            PerformLayout();
        }

        public override void Tick() { hero.Invalidate(); }

        protected override void Arrange(int w, int h)
        {
            int p = Ui.D(Pad), gap = Ui.D(16), top = Ui.D(Top0);
            PlaceAction(btnNew);
            hero.SetBounds(p, top, w - p * 2, Ui.D(164));
            int y = hero.Bottom + gap, qh = h - y - Ui.D(24), qw = Ui.D(268);
            quick.SetBounds(p, y, qw, qh);
            int i = Ui.D(20);
            quickTitle.SetBounds(i, Ui.D(14), qw - i * 2 - Ui.D(34), Ui.D(28));
            btnSetup.SetBounds(qw - i - Ui.D(26), Ui.D(12), Ui.D(32), Ui.D(32));
            btnLeave.SetBounds(i, Ui.D(56), qw - i * 2, Ui.D(46));
            btnBoth.SetBounds(i, Ui.D(110), qw - i * 2, Ui.D(46));
            btnCancel.SetBounds(i, Ui.D(56), qw - i * 2, Ui.D(40));
            quickInfo.SetBounds(i, btnCancel.Visible ? Ui.D(110) : Ui.D(170), qw - i * 2, Ui.D(44));
            upcoming.SetBounds(quick.Right + gap, y, w - p - quick.Right - gap, qh);
            upTitle.SetBounds(i, Ui.D(14), upcoming.Width - i * 2, Ui.D(28));
            list.SetBounds(Ui.D(12), Ui.D(50), upcoming.Width - Ui.D(24), qh - Ui.D(62));
        }
    }

    class CalendarPage : Page
    {
        private readonly Card left, right;
        private readonly MonthView month;
        private readonly Lbl dayTitle, daySub;
        private readonly RowList list;
        private readonly Btn btnAdd;
        private readonly Toggle off;

        public CalendarPage(MainForm m) : base(m, "Kalendář", "Tažením nebo s Ctrl vybereš víc dní najednou.")
        {
            left = new Card();
            right = new Card();
            Controls.Add(left);
            Controls.Add(right);
            month = new MonthView(false);
            month.Info = GetInfo;
            month.SelectionChanged += Reload;
            month.DayActivated += Add;
            left.Controls.Add(month);

            dayTitle = new Lbl("", Ui.H2, false);
            daySub = new Lbl("", Ui.Small, true);
            list = new RowList { EmptyIcon = "calendar", EmptyText = "Žádný klik", EmptySub = "Přidej ho tlačítkem dole nebo dvojklikem na den." };
            list.AccessibleName = "Kliky vybraného dne";
            list.Toggled += delegate(Row r) { M.SetDay((ClickPlan)r.Tag, month.Selected.Min, r.On); };
            list.Edit += delegate(Row r) { M.EditPlan((ClickPlan)r.Tag); };
            list.Delete += delegate(Row r)
            {
                if (month.Selected.Count == 1) M.DeleteOnDay((ClickPlan)r.Tag, month.Selected.Min);
                else M.DeletePlan((ClickPlan)r.Tag);
            };
            btnAdd = new Btn("Přidat klik", "plus", BtnKind.Primary, Add);
            off = new Toggle("Volno", "Vynechá opakované kliky", false);
            off.Toggled += delegate { M.SetDaysOff(month.Selected, off.On); };
            right.Controls.AddRange(new Control[] { dayTitle, daySub, list, off, btnAdd });
            month.ShowDay(DateTime.Today);
        }

        private void Add() { M.NewPlan(month.Selected); }

        private DayInfo GetInfo(DateTime d)
        {
            AppSettings s = M.Settings;
            DayInfo i = new DayInfo { Off = s.DaysOff.Contains(d), Holiday = Cz.Holiday(d) };
            List<ClickPlan> l = new List<ClickPlan>();
            foreach (ClickPlan p in s.Plans)
            {
                if (!p.RunsOn(d, s)) continue;
                if (p.Repeat != RepeatKind.Dates && d < DateTime.Today) continue; // a pattern says nothing about the past
                l.Add(p);
            }
            l.Sort(delegate(ClickPlan a, ClickPlan b) { return a.Time.CompareTo(b.Time); });
            foreach (ClickPlan p in l) i.Chips.Add(string.Format("{0:D2}:{1:D2} {2}", p.Time.Hours, p.Time.Minutes, p.Name));
            return i;
        }

        public override void Reload()
        {
            if (btnAdd == null) return;
            AppSettings s = M.Settings;
            SortedSet<DateTime> sel = month.Selected;
            if (sel.Count == 0) return;
            bool one = sel.Count == 1;
            DateTime d = sel.Min;

            List<ClickPlan> plans = new List<ClickPlan>();
            Dictionary<ClickPlan, int> hits = new Dictionary<ClickPlan, int>();
            foreach (ClickPlan p in s.Plans)
            {
                int n = 0;
                foreach (DateTime x in sel) if (p.Matches(x, s)) n++;
                if (n == 0) continue;
                plans.Add(p);
                hits[p] = n;
            }
            plans.Sort(delegate(ClickPlan a, ClickPlan b) { return a.Time.CompareTo(b.Time); });
            List<Row> rows = new List<Row>();
            foreach (ClickPlan p in plans)
            {
                bool done = one && (p.LastRun >= d || d + p.Time < DateTime.Now);
                rows.Add(new Row
                {
                    Tag = p, Title = Cz.Time(p.Time) + (p.Name.Length > 0 ? "  " + p.Name : ""),
                    Sub = !p.Enabled ? "plán je vypnutý" : done ? "už proběhl" : one ? p.RepeatText : Cz.Count(hits[p], "den", "dny", "dnů") + " z výběru",
                    HasToggle = one && !done && p.Enabled, On = p.RunsOn(d, s), Editable = true, Muted = done || !p.Enabled
                });
            }
            list.SetRows(rows);

            dayTitle.Text = one ? Cz.Cap(Cz.LongDate(d)) : Cz.Count(sel.Count, "vybraný den", "vybrané dny", "vybraných dnů");
            string hol = one ? Cz.Holiday(d) : null;
            daySub.Text = !one ? Cz.RelDay(sel.Min) + " až " + Cz.RelDay(sel.Max)
                : hol != null ? hol + (s.SkipHolidays ? "  ·  svátek, Po–Pá se vynechá" : "  ·  státní svátek")
                : d == DateTime.Today ? "dnes" : d.Year.ToString();
            daySub.SetTint(hol != null ? Ui.T.Danger : (Color?)null);

            bool allOff = true;
            foreach (DateTime x in sel) if (!s.DaysOff.Contains(x)) allOff = false;
            off.SetSilent(allOff);
            btnAdd.Text = one ? "Přidat klik" : "Přidat klik na " + Cz.Count(sel.Count, "den", "dny", "dnů");
            btnAdd.Enabled = sel.Max >= DateTime.Today;
            month.Invalidate();
        }

        public override void ApplyTheme() { base.ApplyTheme(); Reload(); }

        protected override void Arrange(int w, int h)
        {
            int p = Ui.D(Pad), top = Ui.D(Top0), rw = Ui.D(296), hh = h - top - Ui.D(24), i = Ui.D(18);
            right.SetBounds(w - p - rw, top, rw, hh);
            left.SetBounds(p, top, right.Left - p - Ui.D(16), hh);
            month.SetBounds(Ui.D(14), Ui.D(12), left.Width - Ui.D(28), hh - Ui.D(24));
            dayTitle.SetBounds(i, Ui.D(14), rw - i * 2, Ui.D(26));
            daySub.SetBounds(i, Ui.D(40), rw - i * 2, Ui.D(20));
            btnAdd.SetBounds(i, hh - Ui.D(58), rw - i * 2, Ui.D(40));
            off.SetBounds(i, btnAdd.Top - Ui.D(58), rw - i * 2, Ui.D(46));
            list.SetBounds(Ui.D(10), Ui.D(70), rw - Ui.D(20), off.Top - Ui.D(80));
        }
    }

    class PlansPage : Page
    {
        private readonly Card card;
        private readonly RowList list;
        private readonly Btn btnNew, btnClean;

        public PlansPage(MainForm m) : base(m, "Plány", "")
        {
            btnNew = new Btn("Nový klik", "plus", BtnKind.Primary, delegate { M.NewPlan(null); });
            btnClean = new Btn("Smazat dokončené", null, BtnKind.Ghost, delegate { M.RemoveFinished(); });
            card = new Card();
            list = new RowList { EmptyIcon = "list", EmptyText = "Zatím žádný plán", EmptySub = "Přidej první klik, jednorázový nebo opakovaný." };
            list.AccessibleName = "Všechny plány";
            list.Toggled += delegate(Row r) { M.SetEnabled((ClickPlan)r.Tag, r.On); };
            list.Edit += delegate(Row r) { M.EditPlan((ClickPlan)r.Tag); };
            list.Delete += delegate(Row r) { M.DeletePlan((ClickPlan)r.Tag); };
            card.Controls.Add(list);
            Controls.AddRange(new Control[] { btnNew, btnClean, card });
        }

        public override void Reload()
        {
            List<Row> rows = new List<Row>();
            bool finished = false;
            int active = 0;
            List<ClickPlan> l = new List<ClickPlan>(M.Settings.Plans);
            l.Sort(delegate(ClickPlan a, ClickPlan b)
            {
                int c = a.IsFinished.CompareTo(b.IsFinished);
                return c != 0 ? c : a.Time.CompareTo(b.Time);
            });
            foreach (ClickPlan p in l)
            {
                bool f = p.IsFinished;
                finished |= f;
                DateTime? w = M.Planner.NextPlanned(p);
                if (w != null) active++;
                rows.Add(new Row
                {
                    Tag = p, Title = Cz.Time(p.Time) + (p.Name.Length > 0 ? "  " + p.Name : ""), Sub = p.RepeatText + "  ·  " + p.Details,
                    Icon = f ? "check" : (p.Repeat == RepeatKind.Dates ? "calendar" : "clock"), Muted = f,
                    HasToggle = !f, On = p.Enabled, Editable = true, Right = f ? "dokončeno" : (w != null ? "další " + Cz.RelDay(w.Value) : "")
                });
            }
            list.SetRows(rows);
            btnClean.Visible = finished;
            Sub.Text = rows.Count == 0 ? "Všechny kliky na jednom místě." : Cz.Count(active, "aktivní plán", "aktivní plány", "aktivních plánů");
        }

        protected override void Arrange(int w, int h)
        {
            int p = Ui.D(Pad), top = Ui.D(Top0);
            PlaceAction(btnNew);
            btnClean.SetBounds(btnNew.Left - btnClean.Preferred - Ui.D(8), btnNew.Top, btnClean.Preferred, btnNew.Height);
            card.SetBounds(p, top, w - p * 2, h - top - Ui.D(24));
            list.SetBounds(Ui.D(12), Ui.D(10), card.Width - Ui.D(24), card.Height - Ui.D(20));
        }
    }

    class HistoryPage : Page
    {
        private readonly Card card;
        private readonly RowList list;
        private readonly Btn btnClear;

        public HistoryPage(MainForm m) : base(m, "Historie", "Jak dopadlo posledních 200 kliků.")
        {
            btnClear = new Btn("Vymazat historii", null, BtnKind.Ghost, delegate { M.ClearHistory(); });
            card = new Card();
            list = new RowList { EmptyIcon = "clock", EmptyText = "Zatím prázdno", EmptySub = "Po prvním kliku tu uvidíš, jestli prošel a jak přesně." };
            list.AccessibleName = "Historie kliků";
            card.Controls.Add(list);
            Controls.AddRange(new Control[] { btnClear, card });
        }

        public override void Reload()
        {
            List<Row> rows = new List<Row>();
            foreach (HistoryItem i in M.Log.Items)
            {
                rows.Add(new Row
                {
                    Title = i.Name, Sub = i.Text, Right = Cz.RelDay(i.When) + "  " + i.When.ToString("HH:mm:ss"),
                    Icon = i.State == RunState.Done ? "check" : (i.State == RunState.Cancelled ? "cross" : "warn"),
                    Tint = i.State == RunState.Done ? Ui.T.Success : (i.State == RunState.Failed ? Ui.T.Danger : Ui.T.Warning)
                });
            }
            list.SetRows(rows);
            btnClear.Visible = rows.Count > 0;
        }

        public override void ApplyTheme() { base.ApplyTheme(); if (btnClear != null) Reload(); }

        protected override void Arrange(int w, int h)
        {
            int p = Ui.D(Pad), top = Ui.D(Top0);
            PlaceAction(btnClear);
            card.SetBounds(p, top, w - p * 2, h - top - Ui.D(24));
            list.SetBounds(Ui.D(12), Ui.D(10), card.Width - Ui.D(24), card.Height - Ui.D(20));
        }
    }

    class SettingsPage : Page
    {
        private class Line
        {
            public Lbl Label;
            public Control Control;
        }

        private readonly Card look = new Card(), click = new Card(), behave = new Card();
        private readonly Dictionary<Card, List<Line>> lines = new Dictionary<Card, List<Line>>();
        private readonly Dictionary<Card, Lbl> heads = new Dictionary<Card, Lbl>();

        public SettingsPage(MainForm m) : base(m, "Nastavení", "Změny se ukládají hned.")
        {
            AppSettings s = m.Settings;
            Head(look, "Vzhled");
            Head(click, "Klikání");
            Head(behave, "Chování");

            List<string> themes = new List<string>();
            themes.Add("Podle Windows");
            foreach (ThemePalette p in ThemePalette.All) themes.Add(p.Name);
            Select theme = new Select(themes.ToArray(), s.ThemeIndex + 1);
            theme.Changed += delegate { s.ThemeIndex = theme.Index - 1; M.ApplyTheme(); M.Saved(); };
            Add(look, "Motiv", theme);
            Switch(look, "Mini časovač", "Odpočet přes ostatní okna", s.ShowMiniTimer, delegate(bool v) { s.ShowMiniTimer = v; });
            Select corner = new Select(AppSettings.MiniTimerCornerNames, s.MiniTimerCorner);
            corner.Changed += delegate { s.MiniTimerCorner = corner.Index; M.Saved(); };
            Add(look, "Kde ho ukázat", corner);
            Switch(look, "Hláška na přehledu", null, s.ShowFooterQuote, delegate(bool v) { s.ShowFooterQuote = v; });
            Field quote = new Field(s.FooterQuote, null);
            quote.Box.MaxLength = 90;
            quote.Box.LostFocus += delegate { if (s.FooterQuote != quote.Value) { s.FooterQuote = quote.Value; M.Saved(); } };
            quote.Box.AccessibleName = "Text hlášky";
            Add(look, null, quote);

            Select key = new Select(AppSettings.HotkeyOptions, Array.IndexOf(AppSettings.HotkeyOptions, s.HotkeyName));
            key.Changed += delegate { s.HotkeyName = AppSettings.HotkeyOptions[key.Index]; M.Saved(); };
            Add(click, "Klávesa pro zachycení místa", key);
            Number(click, "Předstih kurzoru", s.PreMoveMs, 100, "ms", delegate(int v) { s.PreMoveMs = v; });
            Number(click, "Náhodný posun nových kliků", s.JitterMaxSec, 86400, "s", delegate(int v) { s.JitterMaxSec = v; });

            Select post = new Select(AppSettings.PostPlanActionNames, s.PostPlanAction);
            post.Changed += delegate { s.PostPlanAction = post.Index; M.Saved(); };
            Add(behave, "Po posledním kliku", post);
            Switch(behave, "Držet počítač vzhůru", "Když je plánovač zapnutý", s.KeepAwakeWithPlanner, delegate(bool v) { s.KeepAwakeWithPlanner = v; });
            Switch(behave, "Vynechat státní svátky", "U opakování Po–Pá a Vlastní", s.SkipHolidays, delegate(bool v) { s.SkipHolidays = v; });
            Switch(behave, "Schovat okno po rychlé akci", "Zůstane ikona u hodin", s.HideAfterQuick, delegate(bool v) { s.HideAfterQuick = v; });
            Switch(behave, "Oznámení po kliku", "Problémy se ohlásí vždy", s.Notify, delegate(bool v) { s.Notify = v; });
            Switch(behave, "Zapnout plánovač po spuštění", "Jinak ho zapneš ručně", s.AutoStartPlanner, delegate(bool v) { s.AutoStartPlanner = v; });
        }

        private void Head(Card c, string title)
        {
            Controls.Add(c);
            lines[c] = new List<Line>();
            heads[c] = new Lbl(title, Ui.H2, false);
            c.Controls.Add(heads[c]);
        }

        private void Add(Card c, string label, Control control)
        {
            Line l = new Line { Control = control };
            if (label != null)
            {
                l.Label = new Lbl(label, Ui.Body, false);
                c.Controls.Add(l.Label);
                Field f = control as Field;
                if (f != null) f.Box.AccessibleName = label; else control.AccessibleName = label;
            }
            c.Controls.Add(control);
            lines[c].Add(l);
        }

        private void Switch(Card c, string text, string sub, bool value, Action<bool> set)
        {
            Toggle t = new Toggle(text, sub, value);
            t.Toggled += delegate { set(t.On); M.PlansChanged(); };
            Add(c, null, t);
        }

        private void Number(Card c, string label, int value, int max, string unit, Action<int> set)
        {
            NumField n = new NumField(value, 0, max, unit);
            n.Changed += delegate { set(n.Number); M.Saved(); };
            Add(c, label, n);
        }

        private int Fill(Card c, int x, int y, int w)
        {
            int i = Ui.D(20), cy = Ui.D(50);
            heads[c].SetBounds(i, Ui.D(14), w - i * 2, Ui.D(28));
            foreach (Line l in lines[c])
            {
                int cw = Ui.D(156), h = l.Control.Height;
                if (l.Label != null)
                {
                    l.Label.SetBounds(i, cy, w - i * 2 - cw - Ui.D(8), h);
                    l.Control.SetBounds(w - i - cw, cy, cw, h);
                }
                else l.Control.SetBounds(i, cy, w - i * 2, h);
                cy += h + Ui.D(8);
            }
            c.SetBounds(x, y, w, cy + Ui.D(10));
            return c.Bottom;
        }

        protected override void Arrange(int w, int h)
        {
            int p = Ui.D(Pad), gap = Ui.D(16), cw = (w - p * 2 - gap) / 2;
            int y = Fill(look, p, Ui.D(Top0), cw);
            Fill(click, p, y + gap, cw);
            Fill(behave, p + cw + gap, Ui.D(Top0), w - p * 2 - cw - gap);
        }
    }

    class HelpPage : Page
    {
        private readonly Card card;
        private readonly TextView box;

        private static readonly string[] Texts =
        {
            "Jak začít",
            "1. Klikni na Nový klik (Ctrl+N), zadej čas a vyber místo na obrazovce.\n2. Dej Uložit a zapnout. Od té chvíle běží plánovač a klikne sám.\n3. Okno můžeš minimalizovat, aplikace zůstane u hodin.",
            "Kalendář",
            "Klikni na den a uvidíš, co je v plánu. Dvojklik přidá nový klik. Tažením, s Ctrl nebo Shift vybereš víc dní a klik přidáš na všechny najednou.\nPřepínač u kliku ho vynechá jen pro ten den. Volno vynechá všechny opakované kliky, třeba při dovolené. Státní svátky zná aplikace sama.",
            "Rychlé akce",
            "Odchod naplánuje klik na dnešek, a když už čas proběhl, na nejbližší pracovní den. Odchod + příchod k němu přidá klik na ráno nejbližšího pracovního dne. Časy a místa změníš tužkou vedle nadpisu.",
            "Kdy klik neprojde",
            "Když je zamčená obrazovka, Windows klik nepustí. Když počítač v tu chvíli spí, klik se přeskočí; opožděně se provede nejvýš do 5 sekund. Obojí najdeš v Historii a přijde ti oznámení.\nAplikace musí běžet a plánovač musí být zapnutý.",
            "Náhodný posun",
            "Klik se provede v náhodný okamžik do zadaného počtu sekund po čase (Později) nebo před ním (Dříve).",
            "Klávesové zkratky",
            "Ctrl+N  nový klik\nCtrl+1 až Ctrl+6  stránky v menu\nF1  nápověda\nV kalendáři šipky, Page Up a Page Down, Enter přidá klik\nV seznamech mezerník přepne, Enter upraví, Delete smaže",
            "Kde jsou data",
            "Nastavení, plány a historie jsou ve složce %AppData%\\KlikVcas. Aplikace nic neposílá na internet."
        };

        public HelpPage(MainForm m) : base(m, "Nápověda", "Verze " + AppInfo.Version + "  ·  Vyrobil Domek, protože kdo má pořád hlídat hodiny ručně.")
        {
            card = new Card();
            box = new TextView(Texts);
            box.AccessibleName = "Nápověda";
            card.Controls.Add(box);
            Controls.Add(card);
        }

        protected override void Arrange(int w, int h)
        {
            int p = Ui.D(Pad), top = Ui.D(Top0);
            card.SetBounds(p, top, w - p * 2, h - top - Ui.D(24));
            box.SetBounds(Ui.D(22), Ui.D(18), card.Width - Ui.D(30), card.Height - Ui.D(36));
        }
    }

    // ===================================================================
    //  Main window
    // ===================================================================
    class Sidebar : Panel, IThemed
    {
        private readonly Icon icon;

        public Sidebar(Icon appIcon)
        {
            icon = appIcon;
            DoubleBuffered = true;
            SetStyle(ControlStyles.ResizeRedraw, true);
        }

        public void ApplyTheme() { BackColor = Ui.T.BgSide; }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            int s = Ui.D(30);
            e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            e.Graphics.DrawIcon(icon, new Rectangle(Ui.D(20), Ui.D(22), s, s));
            Ui.Text(e.Graphics, AppInfo.Name, Ui.H2, new Rectangle(Ui.D(60), Ui.D(22), Width - Ui.D(64), s), Ui.T.Text, Ui.Left);
        }
    }

    class MainForm : Form
    {
        public readonly AppSettings Settings;
        public readonly History Log;
        public readonly Planner Planner;

        private readonly Icon icon;
        private readonly Sidebar side;
        private readonly Panel content;
        private readonly Page[] pages;
        private readonly NavItem[] nav;
        private readonly Lbl status;
        private readonly Toggle awake, topMost;
        private readonly Toast toast;
        private readonly MiniTimer mini;
        private readonly NotifyIcon tray;
        private readonly ContextMenuStrip trayMenu;
        private readonly ToolStripMenuItem trayPlanner, trayMini;
        private readonly System.Windows.Forms.Timer timer;
        private int page = -1;
        private bool justRan;       // the last planner event was a real click, not an edit
        private bool lastProblem;
        private bool asking;
        private bool quitting;
        private bool trayTipShown;

        public MainForm(AppSettings settings)
        {
            Settings = settings;
            Log = History.Load();
            Ui.T = ThemePalette.Resolve(settings.ThemeIndex);

            Text = AppInfo.Name;
            icon = AppInfo.CreateIcon();
            Icon = icon;
            AutoScaleMode = AutoScaleMode.None;
            Font = Ui.Body;
            StartPosition = FormStartPosition.CenterScreen;
            KeyPreview = true;
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            Size frame = Size - ClientSize;
            Size = new Size(Math.Min(wa.Width, Ui.D(1080) + frame.Width), Math.Min(wa.Height, Ui.D(684) + frame.Height));
            MinimumSize = new Size(Math.Min(wa.Width, Ui.D(980) + frame.Width), Math.Min(wa.Height, Ui.D(660) + frame.Height));

            Planner = new Planner(this, settings);
            Planner.Changed += OnPlannerChanged;
            Planner.Ran += OnRan;
            Planner.Finished += OnFinished;

            content = new Panel { Dock = DockStyle.Fill };
            side = new Sidebar(icon) { Dock = DockStyle.Left, Width = Ui.D(212) };
            Controls.Add(content);
            Controls.Add(side);

            pages = new Page[] { new HomePage(this), new CalendarPage(this), new PlansPage(this), new HistoryPage(this), new SettingsPage(this), new HelpPage(this) };
            string[] names = { "Přehled", "Kalendář", "Plány", "Historie", "Nastavení", "Nápověda" };
            string[] icons = { "home", "calendar", "list", "clock", "gear", "help" };
            nav = new NavItem[pages.Length];
            for (int i = 0; i < pages.Length; i++)
            {
                int n = i;
                nav[i] = new NavItem(names[i], icons[i]);
                nav[i].SetBounds(Ui.D(12), Ui.D(76) + i * Ui.D(44), Ui.D(188), Ui.D(40));
                nav[i].Click += delegate { ShowPage(n); };
                Ui.Tip.SetToolTip(nav[i], "Ctrl+" + (i + 1));
                side.Controls.Add(nav[i]);
                content.Controls.Add(pages[i]);
                pages[i].Start();
            }
            toast = new Toast();
            content.Controls.Add(toast);

            status = new Lbl("", Ui.SmallStrong, true);
            awake = new Toggle("Probouzeč", null, settings.KeepAwake);
            topMost = new Toggle("Vždy navrchu", null, settings.TopMost);
            Ui.Tip.SetToolTip(awake, "Počítač ani displej neusnou, i když je plánovač vypnutý");
            awake.Toggled += delegate { Settings.KeepAwake = awake.On; UpdateAwake(); Saved(); };
            topMost.Toggled += delegate { Settings.TopMost = TopMost = topMost.On; Saved(); };
            side.Controls.AddRange(new Control[] { status, awake, topMost });
            side.Layout += delegate
            {
                int w = side.Width - Ui.D(40);
                topMost.SetBounds(Ui.D(20), side.Height - Ui.D(50), w, Ui.D(32));
                awake.SetBounds(Ui.D(20), side.Height - Ui.D(84), w, Ui.D(32));
                status.SetBounds(Ui.D(20), side.Height - Ui.D(122), w, Ui.D(24));
            };
            TopMost = settings.TopMost;

            mini = new MiniTimer();
            trayMenu = new ContextMenuStrip { Font = Ui.Body };
            trayMenu.Items.Add(new ToolStripMenuItem("Otevřít", null, delegate { Restore(); }) { Font = Ui.Strong });
            trayPlanner = new ToolStripMenuItem("Zapnout plánovač", null, delegate { TogglePlanner(); });
            trayMini = new ToolStripMenuItem("Mini časovač", null, delegate { Settings.ShowMiniTimer = !Settings.ShowMiniTimer; Saved(); });
            trayMenu.Items.Add(trayPlanner);
            trayMenu.Items.Add(trayMini);
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add(new ToolStripMenuItem("Ukončit", null, delegate { Close(); }));
            tray = new NotifyIcon { Icon = icon, Text = AppInfo.Name, ContextMenuStrip = trayMenu, Visible = true };
            tray.MouseClick += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) Restore(); };
            tray.BalloonTipClicked += delegate { Restore(); };

            timer = new System.Windows.Forms.Timer { Interval = 100 };
            timer.Tick += delegate { Tick(); };
            timer.Start();

            SystemEvents.UserPreferenceChanged += OnPreferences;
            ApplyTheme();
            ShowPage(0);
            OnPlannerChanged();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (Settings.AutoStartPlanner && Planner.Arm()) Say("Plánovač běží.", false);
        }

        // ---- look ----

        private void OnPreferences(object sender, UserPreferenceChangedEventArgs e)
        {
            if (Settings.ThemeIndex < 0 && e.Category == UserPreferenceCategory.General && ThemePalette.Resolve(-1) != Ui.T) ApplyTheme();
        }

        public void ApplyTheme()
        {
            Ui.T = ThemePalette.Resolve(Settings.ThemeIndex);
            BackColor = Ui.T.BgApp;
            content.BackColor = Ui.T.BgApp;
            Ui.ApplyTheme(this);
            trayMenu.Renderer = new MenuRenderer();
            if (IsHandleCreated) NativeMethods.StyleCaption(Handle, Ui.T.Dark, Ui.T.BgSide, Ui.T.Text);
            SyncStatus();
            Invalidate(true);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            NativeMethods.StyleCaption(Handle, Ui.T.Dark, Ui.T.BgSide, Ui.T.Text);
        }

        public void ShowPage(int i)
        {
            if (page == i) return;
            page = i;
            pages[i].Reload();
            pages[i].Visible = true;
            for (int k = 0; k < pages.Length; k++)
            {
                if (k != i) pages[k].Visible = false;
                nav[k].Selected = k == i;
            }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys k)
        {
            if (k == (Keys.Control | Keys.N)) { NewPlan(null); return true; }
            if (k == Keys.F1) { ShowPage(5); return true; }
            for (int i = 0; i < pages.Length; i++)
                if (k == (Keys.Control | (Keys)((int)Keys.D1 + i))) { ShowPage(i); return true; }
            return base.ProcessCmdKey(ref msg, k);
        }

        private void Say(string text, bool problem)
        {
            if (Visible && WindowState != FormWindowState.Minimized) toast.Say(text, problem);
        }

        private void SyncStatus()
        {
            status.Text = Planner.Armed ? "●  Plánovač běží" : "○  Plánovač je vypnutý";
            status.SetTint(Planner.Armed ? Ui.T.Success : Ui.T.Muted);
            trayPlanner.Text = Planner.Armed ? "Vypnout plánovač" : "Zapnout plánovač";
            trayMini.Checked = Settings.ShowMiniTimer;
        }

        private void Tick()
        {
            Occurrence n = Planner.Next;
            bool showMini = Planner.Armed && n != null && Settings.ShowMiniTimer && !Visible;
            if (showMini)
            {
                mini.SetState(n.Plan.Title, n.At - DateTime.Now);
                if (!mini.Visible) mini.ShowAt(Settings.MiniTimerCorner);
            }
            else if (mini.Visible) mini.Hide();
            if (Visible) pages[page].Tick();
        }

        private void UpdateAwake()
        {
            bool on = Settings.KeepAwake || (Planner.Armed && Settings.KeepAwakeWithPlanner);
            NativeMethods.SetThreadExecutionState(on
                ? NativeMethods.ES_CONTINUOUS | NativeMethods.ES_SYSTEM_REQUIRED | NativeMethods.ES_DISPLAY_REQUIRED
                : NativeMethods.ES_CONTINUOUS);
        }

        // ---- planner events ----

        private void OnPlannerChanged()
        {
            UpdateAwake();
            SyncStatus();
            string t = AppInfo.Name;
            if (Planner.Armed && Planner.Next != null) t += "\n" + Planner.Next.Plan.Title + " " + Cz.RelDay(Planner.Next.Day) + " " + Cz.Time(Planner.Next.Plan.Time);
            tray.Text = t.Length > 63 ? t.Substring(0, 63) : t;
            if (page >= 0) pages[page].Reload();
        }

        private void OnRan(ClickPlan plan, HistoryItem item)
        {
            justRan = true;
            lastProblem = item.State == RunState.Missed || item.State == RunState.Failed;
            Log.Add(item);
            if (plan.Quick && plan.IsFinished) Settings.Plans.RemoveAll(delegate(ClickPlan p) { return p.Id == plan.Id; });
            Saved();

            string text = item.Name + ": " + item.Text;
            if (Visible) Say(text, lastProblem);
            else if (lastProblem || Settings.Notify)
                tray.ShowBalloonTip(lastProblem ? 10000 : 3000, item.Name, item.Text, lastProblem ? ToolTipIcon.Warning : ToolTipIcon.Info);
            if (Settings.PostPlanAction == 2) System.Media.SystemSounds.Asterisk.Play();
        }

        private void OnFinished()
        {
            if (!justRan) return;
            justRan = false;
            if (Settings.PostPlanAction == 1) HideToTray();
            else if (Settings.PostPlanAction == 3) NativeMethods.LockWorkStation();
            else if (Settings.PostPlanAction == 4 && !lastProblem) Close(); // stay open when there is something to read
        }

        // ---- actions used by pages ----

        public void Saved()
        {
            if (!Settings.Save()) Say("Nastavení se nepodařilo uložit: " + Settings.SaveError, true);
            SyncStatus();
        }

        public void PlansChanged()
        {
            justRan = false;
            Saved();
            Planner.Rebuild();
        }

        public ClickPlan Nearest(out DateTime? when)
        {
            ClickPlan best = null;
            when = null;
            foreach (ClickPlan p in Settings.Plans)
            {
                DateTime? w = Planner.NextPlanned(p);
                if (w == null || (when != null && w >= when)) continue;
                when = w;
                best = p;
            }
            return best;
        }

        public void HeroAction()
        {
            if (!Planner.Armed && !Planner.HasFuture()) NewPlan(null);
            else TogglePlanner();
        }

        private void TogglePlanner()
        {
            if (Planner.Armed) { Planner.Disarm(); Say("Plánovač je vypnutý.", false); }
            else if (Planner.Arm()) Say("Plánovač běží.", false);
            else { Restore(); Say("Není co klikat, nejdřív přidej klik.", true); }
        }

        public void NewPlan(IEnumerable<DateTime> days)
        {
            ClickPlan p = new ClickPlan { X = Settings.LastX, Y = Settings.LastY, JitterSec = Settings.JitterMaxSec, DayMask = 31 };
            Cz.TryTime(Settings.LastTime, out p.Time);
            if (days != null) foreach (DateTime d in days) if (d >= DateTime.Today) p.Dates.Add(d);
            if (p.Dates.Count == 0) p.Dates.Add(DateTime.Today + p.Time > DateTime.Now ? DateTime.Today : DateTime.Today.AddDays(1));
            Edit(p, true);
        }

        public void EditPlan(ClickPlan p) { Edit(p, false); }

        private void Edit(ClickPlan p, bool isNew)
        {
            using (PlanDialog d = new PlanDialog(Settings, p, isNew, Planner.Armed))
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                ClickPlan r = d.Plan;
                int i = Settings.Plans.FindIndex(delegate(ClickPlan q) { return q.Id == r.Id; });
                if (i >= 0) Settings.Plans[i] = r; else Settings.Plans.Add(r);
                Settings.LastTime = Cz.Time(r.Time);
                Settings.LastX = r.X;
                Settings.LastY = r.Y;
                PlansChanged();
                if (d.StartPlanner) Planner.Arm();
                DateTime? w = Planner.NextPlanned(r);
                Say("Uloženo" + (w != null ? ", další klik " + Cz.RelDay(w.Value) + " v " + Cz.Time(r.Time) : "") + (Planner.Armed ? "." : ". Plánovač je vypnutý."), false);
            }
        }

        public void DeletePlan(ClickPlan p)
        {
            if (MsgDlg.Ask(this, "Smazat plán", "Opravdu smazat „" + p.Title + "“ (" + p.RepeatText + ")?", BtnKind.Danger, "Smazat", "Zrušit") != 0) return;
            Settings.Plans.Remove(p);
            PlansChanged();
            Say("Plán je smazaný.", false);
        }

        public void DeleteOnDay(ClickPlan p, DateTime day)
        {
            if (p.Repeat == RepeatKind.Dates && p.Dates.Count == 1) { DeletePlan(p); return; }
            int a = MsgDlg.Ask(this, "Smazat klik", "„" + p.Title + "“ má v plánu víc dní (" + p.RepeatText + "). Co smazat?", BtnKind.Primary, "Jen " + Cz.RelDay(day), "Celý plán", "Zrušit");
            if (a == 0) { if (p.Repeat == RepeatKind.Dates) p.Dates.Remove(day); else p.Skip.Add(day); }
            else if (a == 1) Settings.Plans.Remove(p);
            else return;
            PlansChanged();
        }

        // Switch a plan on or off for a single day
        public void SetDay(ClickPlan p, DateTime day, bool on)
        {
            if (on)
            {
                p.Skip.Remove(day);
                p.ActiveFrom = DateTime.Now;
            }
            else p.Skip.Add(day);
            PlansChanged();
        }

        public void SetEnabled(ClickPlan p, bool on)
        {
            p.Enabled = on;
            if (on) p.ActiveFrom = DateTime.Now;
            PlansChanged();
        }

        public void SetDaysOff(IEnumerable<DateTime> days, bool off)
        {
            foreach (DateTime d in days) if (off) Settings.DaysOff.Add(d); else Settings.DaysOff.Remove(d);
            // Switching a day back on must not bring back a time that has already passed
            foreach (ClickPlan p in Settings.Plans) if (p.Repeat != RepeatKind.Dates) p.ActiveFrom = DateTime.Now;
            PlansChanged();
        }

        public void RemoveFinished()
        {
            Settings.Plans.RemoveAll(delegate(ClickPlan p) { return p.IsFinished; });
            PlansChanged();
        }

        public void ClearHistory()
        {
            if (MsgDlg.Ask(this, "Vymazat historii", "Opravdu vymazat celou historii kliků?", BtnKind.Danger, "Vymazat", "Zrušit") != 0) return;
            Log.Clear();
            pages[page].Reload();
        }

        public bool SetupQuick()
        {
            using (QuickDialog d = new QuickDialog(Settings))
            {
                if (d.ShowDialog(this) != DialogResult.OK) return false;
            }
            PlansChanged();
            return true;
        }

        private DateTime NextWorkday(TimeSpan time, DateTime after)
        {
            DateTime d = after.Date;
            for (int i = 0; i < 400; i++, d = d.AddDays(1)) if (d + time > after && Settings.IsWorkday(d)) return d;
            return after.Date.AddDays(1);
        }

        public void RunQuick(bool withArrival)
        {
            if (!Settings.QuickReady && !SetupQuick()) return;
            Settings.Plans.RemoveAll(delegate(ClickPlan p) { return p.Quick; });

            DateTime now = DateTime.Now, from = now;
            TimeSpan leave, arrive;
            Cz.TryTime(Settings.LeaveTime, out leave);
            Cz.TryTime(Settings.ArriveTime, out arrive);
            bool today = DateTime.Today + leave > now;
            if (today || !withArrival)
            {
                ClickPlan p = new ClickPlan { Quick = true, Name = "Odchod", Time = leave, X = Settings.LeaveX, Y = Settings.LeaveY, JitterSec = Settings.LeaveJitter, ActiveFrom = now };
                DateTime day = today ? DateTime.Today : NextWorkday(leave, now);
                p.Dates.Add(day);
                Settings.Plans.Add(p);
                from = day + leave.Add(TimeSpan.FromSeconds(Settings.LeaveJitter));
            }
            if (withArrival)
            {
                DateTime day = NextWorkday(arrive, from);
                // The random offset must never move the arrival before the departure
                int room = (int)Math.Min(86400, (day + arrive - from).TotalSeconds);
                ClickPlan p = new ClickPlan { Quick = true, Name = "Příchod", Time = arrive, X = Settings.ArriveX, Y = Settings.ArriveY, JitterSec = Math.Min(Settings.ArriveJitter, room), JitterBefore = true, ActiveFrom = now };
                p.Dates.Add(day);
                Settings.Plans.Add(p);
            }
            PlansChanged();
            Planner.Arm();
            if (Settings.HideAfterQuick) HideToTray(); else Say("Naplánováno, plánovač běží.", false);
        }

        public void CancelQuick()
        {
            Settings.Plans.RemoveAll(delegate(ClickPlan p) { return p.Quick; });
            PlansChanged();
            Say("Rychlá akce je zrušená.", false);
        }

        // ---- window and tray ----

        private void HideToTray()
        {
            Hide();
            if (trayTipShown) return;
            trayTipShown = true;
            tray.ShowBalloonTip(3000, AppInfo.Name, "Běžím dál tady u hodin.", ToolTipIcon.Info);
        }

        public void Restore()
        {
            Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
            if (page >= 0) pages[page].Reload();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (WindowState == FormWindowState.Minimized && tray != null && Visible) HideToTray();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (quitting) return;
            if (asking) { e.Cancel = true; return; }
            if (Planner.Armed && e.CloseReason == CloseReason.UserClosing)
            {
                asking = true;
                int a = MsgDlg.Ask(this, AppInfo.Name, "Plánovač běží. Když aplikaci ukončíš, naplánované kliky se neprovedou.", BtnKind.Primary, "Nechat běžet u hodin", "Ukončit");
                asking = false;
                if (a != 1)
                {
                    e.Cancel = true;
                    if (a == 0) HideToTray();
                    return;
                }
            }
            quitting = true;
            timer.Stop();
            SystemEvents.UserPreferenceChanged -= OnPreferences;
            Planner.Shutdown();
            Settings.Save();
            NativeMethods.SetThreadExecutionState(NativeMethods.ES_CONTINUOUS);
            mini.Dispose();
            tray.Visible = false;
            tray.Dispose();
        }
    }

    static class Program
    {
        [STAThread]
        static void Main()
        {
            NativeMethods.SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // Two running copies would click everything twice: the second one just shows the first
            bool first;
            using (Mutex mutex = new Mutex(true, "Local\\KlikVcas", out first))
            using (EventWaitHandle show = new EventWaitHandle(false, EventResetMode.AutoReset, "Local\\KlikVcas.Show"))
            {
                if (!first) { show.Set(); return; }
                Ui.Init();
                MainForm f = new MainForm(AppSettings.Load());
                ThreadPool.RegisterWaitForSingleObject(show, delegate
                {
                    try { if (f.IsHandleCreated && !f.IsDisposed) f.BeginInvoke(new Action(f.Restore)); }
                    catch (InvalidOperationException) { }
                }, null, -1, false);
                Application.Run(f);
                GC.KeepAlive(mutex);
            }
            Environment.Exit(0);
        }
    }
}
