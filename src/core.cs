using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace TimerPlayer
{
    // ============ 数据 ============
    class TaskItem
    {
        public string Name = "";
        public string Media = "";          // 播放文件夹，空 = 用媒体库（exe 同目录）
        public string Times = "08:30";     // 逗号分隔的多个时间点
        public string Repeat = "daily";    // daily / workday / weekly / once
        public string Days = "1,2,3,4,5";
        public int DurationMin = 0;
        public int Volume = 100;
        public bool Fullscreen = false;
        public string Source = "seq";      // seq 顺序 / shuffle 随机 / one 随机一首

        // 实际播放的文件夹：没指定就用媒体库
        public string FolderPath
        {
            get
            {
                string d = (Media == null ? "" : Media.Trim().TrimEnd('\\'));
                if (d.Length == 0) return Util.LibDir;
                return d;
            }
        }

        public bool IsDefaultFolder
        {
            get
            {
                string d = (Media == null ? "" : Media.Trim().TrimEnd('\\'));
                if (d.Length == 0) return true;
                try
                {
                    return string.Equals(Path.GetFullPath(d).TrimEnd('\\'),
                        Path.GetFullPath(Util.LibDir).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
                }
                catch { return false; }
            }
        }

        public string[] TimeList()
        {
            List<string> r = new List<string>();
            foreach (string p in Times.Split(new char[] { ',', '，' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string s = p.Trim();
                if (s.Length > 0) r.Add(s);
            }
            return r.ToArray();
        }

        public string[] MediaList()
        {
            List<string> r = new List<string>();
            foreach (string p in Media.Split(new char[] { '|' }, StringSplitOptions.RemoveEmptyEntries))
                if (p.Trim().Length > 0) r.Add(p.Trim());
            return r.ToArray();
        }

        // 指定的是单个文件（而不是文件夹）
        public bool IsSingleFile
        {
            get
            {
                string m = (Media == null ? "" : Media.Trim());
                if (m.Length == 0) return false;
                try { return File.Exists(m); } catch { return false; }
            }
        }

        public string SourceText()
        {
            string order = Source == "shuffle" ? "随机播放" : (Source == "one" ? "随机一首" : "顺序播放");
            if (IsSingleFile) return "单个文件 · " + FolderName();
            return order + " · " + (IsDefaultFolder ? "媒体库" : FolderName());
        }

        public string FolderName()
        {
            try
            {
                string n = Path.GetFileName(FolderPath.TrimEnd('\\'));
                if (string.IsNullOrEmpty(n)) n = FolderPath;
                return n;
            }
            catch { return FolderPath; }
        }

        public string RepeatText()
        {
            if (Repeat == "daily") return "每天";
            if (Repeat == "workday") return "工作日";
            if (Repeat == "weekly") return "每周 " + DayNames(Days);
            if (Repeat == "once") return "只播放一次";
            return Repeat;
        }

        public static string DayNames(string days)
        {
            string[] cn = { "一", "二", "三", "四", "五", "六", "日" };
            StringBuilder sb = new StringBuilder();
            string[] parts = days.Split(new char[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string p in parts)
            {
                int n;
                if (int.TryParse(p, out n) && n >= 1 && n <= 7)
                {
                    if (sb.Length > 0) sb.Append("、");
                    sb.Append("周" + cn[n - 1]);
                }
            }
            return sb.ToString();
        }

        public string DurationText()
        {
            if (DurationMin <= 0) return "整段播完";
            return DurationMin + " 分钟";
        }

        public string ToLine()
        {
            return string.Join("\t", new string[] {
                Clean(Name), Clean(Media), Clean(Times), Repeat, Days,
                DurationMin.ToString(), Volume.ToString(), Fullscreen ? "1" : "0", Source });
        }

        static string Clean(string s)
        {
            return (s == null ? "" : s).Replace("\t", " ").Replace("\r", " ").Replace("\n", " ");
        }

        public static TaskItem FromLine(string line)
        {
            if (string.IsNullOrEmpty(line)) return null;
            string[] p = line.Split('\t');
            if (p.Length < 8) return null;
            TaskItem t = new TaskItem();
            t.Name = p[0]; t.Media = p[1]; t.Times = p[2]; t.Repeat = p[3]; t.Days = p[4];
            int v;
            if (int.TryParse(p[5], out v)) t.DurationMin = v;
            if (int.TryParse(p[6], out v)) t.Volume = v;
            t.Fullscreen = (p[7] == "1");
            t.Source = p.Length >= 9 && p[8].Length > 0 ? p[8] : "seq";
            // 兼容老版本存下的来源代号
            if (t.Source == "libseq" || t.Source == "folderseq") t.Source = "seq";
            else if (t.Source == "libshuffle" || t.Source == "foldershuffle") t.Source = "shuffle";
            else if (t.Source == "libone") t.Source = "one";
            else if (t.Source == "files")
            {
                t.Source = "seq";
                string[] ms = t.MediaList();
                if (ms.Length > 0)
                {
                    try { t.Media = Path.GetDirectoryName(ms[0]); } catch { }
                }
            }
            return t;
        }
    }

    // ============ 工具 ============
    static class Util
    {
        public static string AppDir { get { return Path.GetDirectoryName(Application.ExecutablePath); } }
        public static string ExePath { get { return Application.ExecutablePath; } }
        public static string LogPath { get { return Path.Combine(AppDir, "play.log"); } }
        public static string StorePath { get { return Path.Combine(AppDir, "tasks.tsv"); } }
        public static string LibDir { get { return Path.Combine(AppDir, "媒体库"); } }

        public static readonly string[] MediaExts = {
            ".mp3", ".wav", ".wma", ".m4a", ".aac", ".flac", ".ogg", ".ape",
            ".mp4", ".mkv", ".avi", ".mov", ".wmv", ".flv", ".ts", ".webm", ".m4v", ".mpg", ".mpeg"
        };

        public static void Log(string msg)
        {
            try
            {
                File.AppendAllText(LogPath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + msg + "\r\n", Encoding.UTF8);
            }
            catch { }
        }

        public static bool IsVideo(string path)
        {
            string e = Path.GetExtension(path).ToLower();
            return e == ".mp4" || e == ".mkv" || e == ".avi" || e == ".mov" || e == ".wmv"
                || e == ".flv" || e == ".ts" || e == ".webm" || e == ".m4v" || e == ".mpg" || e == ".mpeg";
        }

        public static bool IsMedia(string path)
        {
            return Array.IndexOf(MediaExts, Path.GetExtension(path).ToLower()) >= 0;
        }

        public static List<string> LibFiles()
        {
            List<string> r = new List<string>();
            if (!Directory.Exists(LibDir)) return r;
            try
            {
                foreach (string f in Directory.GetFiles(LibDir, "*.*", SearchOption.AllDirectories))
                    if (IsMedia(f)) r.Add(f);
                r.Sort(StringComparer.CurrentCultureIgnoreCase);
            }
            catch (Exception ex) { Log("扫描媒体库失败: " + ex.Message); }
            return r;
        }

        public static void EnsureLib()
        {
            try { if (!Directory.Exists(LibDir)) Directory.CreateDirectory(LibDir); } catch { }
        }

        // 唯一的播放列表构造入口：没指定 = 整个媒体库；可指定一个文件夹或一个文件
        public static List<string> BuildList(string target, string order)
        {
            List<string> all;
            string t = target == null ? "" : target.Trim();
            if (t.Length > 0 && File.Exists(t))
            {
                all = new List<string>();
                all.Add(t);
                return all;
            }
            all = ScanDir(t.Length == 0 ? LibDir : t);
            if (all.Count == 0) return all;
            if (order == "one")
            {
                List<string> one = new List<string>();
                one.Add(all[new Random(unchecked((int)DateTime.Now.Ticks)).Next(all.Count)]);
                return one;
            }
            if (order == "shuffle") Shuffle(all);
            return all;
        }

        // 扫描一个文件夹（含子文件夹）里的音视频，按路径排序
        public static List<string> ScanDir(string dir)
        {
            List<string> r = new List<string>();
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return r;
            try
            {
                foreach (string f in Directory.GetFiles(dir, "*.*", SearchOption.AllDirectories))
                    if (IsMedia(f)) r.Add(f);
                r.Sort(StringComparer.CurrentCultureIgnoreCase);
            }
            catch (Exception ex) { Log("扫描文件夹失败: " + ex.Message); }
            return r;
        }

        public static void Shuffle(List<string> r)
        {
            Random rnd = new Random(unchecked((int)DateTime.Now.Ticks));
            for (int i = r.Count - 1; i > 0; i--)
            {
                int j = rnd.Next(i + 1);
                string tmp = r[i]; r[i] = r[j]; r[j] = tmp;
            }
        }

        public static string XmlEsc(string s)
        {
            if (s == null) return "";
            return s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
        }

        public static List<TaskItem> LoadAll()
        {
            List<TaskItem> list = new List<TaskItem>();
            if (!File.Exists(StorePath)) return list;
            foreach (string line in File.ReadAllLines(StorePath, Encoding.UTF8))
            {
                TaskItem t = TaskItem.FromLine(line);
                if (t != null) list.Add(t);
            }
            return list;
        }

        public static void SaveAll(List<TaskItem> list)
        {
            StringBuilder sb = new StringBuilder();
            foreach (TaskItem t in list) sb.AppendLine(t.ToLine());
            File.WriteAllText(StorePath, sb.ToString(), new UTF8Encoding(true));
        }
    }

    // ============ 开机自启（当前用户注册表 Run 项） ============
    static class Startup
    {
        public const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        public const string ValueName = "定时播放";
        public const string TrayArg = "--tray";

        // 写进注册表的命令行：exe 全路径 + --tray，开机后静默驻留托盘
        public static string CommandLine
        {
            get { return "\"" + Util.ExePath + "\" " + TrayArg; }
        }

        public static bool IsEnabled()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey, false))
                {
                    if (k == null) return false;
                    object v = k.GetValue(ValueName);
                    return v != null && v.ToString().Trim().Length > 0;
                }
            }
            catch { return false; }
        }

        // 检查启动项指向的 exe 是不是当前这一个（整个文件夹被挪走/拷贝后旧路径会失效）
        public static bool PointsToThisExe()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey, false))
                {
                    if (k == null) return false;
                    object v = k.GetValue(ValueName);
                    if (v == null) return false;
                    string s = v.ToString();
                    if (s.Length == 0) return false;
                    int a = s.IndexOf('"');
                    if (a >= 0)
                    {
                        int b = s.IndexOf('"', a + 1);
                        if (b > a) s = s.Substring(a + 1, b - a - 1);
                    }
                    else
                    {
                        int sp = s.IndexOf(' ');
                        if (sp > 0) s = s.Substring(0, sp);
                    }
                    return string.Equals(Path.GetFullPath(s).TrimEnd('\\'),
                                         Path.GetFullPath(Util.ExePath).TrimEnd('\\'),
                                         StringComparison.OrdinalIgnoreCase);
                }
            }
            catch { return false; }
        }

        public static bool Set(bool enable, out string msg)
        {
            msg = "";
            try
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (k == null) { msg = "无法打开注册表启动项"; return false; }
                    if (enable) k.SetValue(ValueName, CommandLine, RegistryValueKind.String);
                    else k.DeleteValue(ValueName, false);
                }
                Util.Log((enable ? "已开启开机自启: " : "已关闭开机自启: ") + CommandLine);
                return true;
            }
            catch (Exception ex) { msg = ex.Message; return false; }
        }
    }

    // ============ 任务计划程序 ============
    static class Sched
    {
        public const string Folder = "\\定时播放\\";
        public static string Full(string name) { return Folder + name; }

        public static string Run(string args, out int code)
        {
            string sch = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "schtasks.exe");
            ProcessStartInfo psi = new ProcessStartInfo(sch, args);
            psi.CreateNoWindow = true;
            psi.UseShellExecute = false;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            try { psi.StandardOutputEncoding = Encoding.GetEncoding(936); psi.StandardErrorEncoding = Encoding.GetEncoding(936); }
            catch { }
            using (Process p = Process.Start(psi))
            {
                string o = p.StandardOutput.ReadToEnd();
                string e = p.StandardError.ReadToEnd();
                p.WaitForExit();
                code = p.ExitCode;
                return (o + e).Trim();
            }
        }

        public static bool Create(TaskItem t, out string message)
        {
            string xmlPath = Path.Combine(Path.GetTempPath(), "tp_" + Guid.NewGuid().ToString("N") + ".xml");
            try
            {
                File.WriteAllText(xmlPath, BuildXml(t), Encoding.Unicode);
                int code;
                string outp = Run("/Create /TN \"" + Full(t.Name) + "\" /XML \"" + xmlPath + "\" /F", out code);
                message = outp;
                return code == 0;
            }
            finally
            {
                try { File.Delete(xmlPath); } catch { }
            }
        }

        public static bool Delete(string name, out string message)
        {
            int code;
            message = Run("/Delete /TN \"" + Full(name) + "\" /F", out code);
            return code == 0;
        }

        static string DaysXml(string days)
        {
            string[] map = { "Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday" };
            StringBuilder sb = new StringBuilder();
            List<string> used = new List<string>();
            string[] parts = days.Split(new char[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string p in parts)
            {
                int n;
                if (!int.TryParse(p, out n) || n < 1 || n > 7) continue;
                string nm = map[n % 7];
                if (used.Contains(nm)) continue;
                used.Add(nm);
                sb.Append("<" + nm + "/>");
            }
            if (sb.Length == 0) sb.Append("<Monday/>");
            return sb.ToString();
        }

        public static string PlayArguments(TaskItem t)
        {
            int durSec = t.DurationMin * 60;
            string tail = " --duration " + durSec + " --volume " + t.Volume + (t.Fullscreen ? " --fullscreen" : "");
            if (t.IsSingleFile) return "--play \"" + t.Media.Trim() + "\"" + tail;
            string order = t.Source == "shuffle" ? "shuffle" : (t.Source == "one" ? "one" : "seq");
            return "--dir \"" + t.FolderPath + "\" --order " + order + tail;
        }

        static string BuildXml(TaskItem t)
        {
            string arg = Util.XmlEsc(PlayArguments(t));

            string user = System.Security.Principal.WindowsIdentity.GetCurrent().Name;
            DateTime now = DateTime.Now;
            string today = now.ToString("yyyy-MM-dd");

            string[] times = t.TimeList();
            if (times.Length == 0) times = new string[] { "08:30" };

            StringBuilder triggers = new StringBuilder();
            foreach (string tm in times)
            {
                string start = today + "T" + tm + ":00";
                if (t.Repeat == "daily")
                {
                    triggers.Append("<CalendarTrigger><StartBoundary>" + start + "</StartBoundary><Enabled>true</Enabled>" +
                                    "<ScheduleByDay><DaysInterval>1</DaysInterval></ScheduleByDay></CalendarTrigger>");
                }
                else if (t.Repeat == "workday")
                {
                    triggers.Append("<CalendarTrigger><StartBoundary>" + start + "</StartBoundary><Enabled>true</Enabled>" +
                                    "<ScheduleByWeek><DaysOfWeek><Monday/><Tuesday/><Wednesday/><Thursday/><Friday/></DaysOfWeek>" +
                                    "<WeeksInterval>1</WeeksInterval></ScheduleByWeek></CalendarTrigger>");
                }
                else if (t.Repeat == "weekly")
                {
                    triggers.Append("<CalendarTrigger><StartBoundary>" + start + "</StartBoundary><Enabled>true</Enabled>" +
                                    "<ScheduleByWeek><DaysOfWeek>" + DaysXml(t.Days) + "</DaysOfWeek>" +
                                    "<WeeksInterval>1</WeeksInterval></ScheduleByWeek></CalendarTrigger>");
                }
                else
                {
                    DateTime at = DateTime.ParseExact(today + " " + tm, "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
                    if (at <= now) at = at.AddDays(1);
                    triggers.Append("<TimeTrigger><StartBoundary>" + at.ToString("yyyy-MM-dd'T'HH:mm:ss") +
                                    "</StartBoundary><Enabled>true</Enabled></TimeTrigger>");
                }
            }

            StringBuilder sb = new StringBuilder();
            sb.Append("<?xml version=\"1.0\" encoding=\"UTF-16\"?>");
            sb.Append("<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">");
            sb.Append("<RegistrationInfo><Description>定时播放：").Append(Util.XmlEsc(t.SourceText())).Append("</Description></RegistrationInfo>");
            sb.Append("<Triggers>").Append(triggers.ToString()).Append("</Triggers>");
            sb.Append("<Principals><Principal id=\"Author\"><UserId>").Append(Util.XmlEsc(user))
              .Append("</UserId><LogonType>InteractiveToken</LogonType><RunLevel>LeastPrivilege</RunLevel></Principal></Principals>");
            sb.Append("<Settings>");
            sb.Append("<MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>");
            sb.Append("<DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>");
            sb.Append("<StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>");
            sb.Append("<AllowHardTerminate>true</AllowHardTerminate>");
            sb.Append("<StartWhenAvailable>true</StartWhenAvailable>");
            sb.Append("<WakeToRun>true</WakeToRun>");
            sb.Append("<ExecutionTimeLimit>PT2H</ExecutionTimeLimit>");
            sb.Append("<Enabled>true</Enabled>");
            sb.Append("</Settings>");
            sb.Append("<Actions Context=\"Author\"><Exec><Command>").Append(Util.XmlEsc(Util.ExePath))
              .Append("</Command><Arguments>").Append(arg).Append("</Arguments></Exec></Actions>");
            sb.Append("</Task>");
            return sb.ToString();
        }
    }
}
