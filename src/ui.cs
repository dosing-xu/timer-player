using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace TimerPlayer
{
    static class Program
    {
        // 统一配色
        public static readonly Color Orange = Color.FromArgb(255, 138, 0);      // #FF8A00
        public static readonly Color OrangeDark = Color.FromArgb(232, 122, 0);  // hover
        public static readonly Color OrangePale = Color.FromArgb(255, 240, 218); // #FFF0DA 表头/浅底
        public static readonly Color OrangePale2 = Color.FromArgb(255, 234, 210); // #FFEAD2
        public static readonly Color OrangeLine = Color.FromArgb(255, 215, 168);  // #FFD7A8
        public static readonly Color TextDark = Color.FromArgb(60, 50, 40);

        [STAThread]
        static void Main(string[] args)
        {
            // 开机自启拉起：静默驻留托盘，不弹主窗口
            foreach (string a in args)
            {
                if (a == "--tray" || a == "--autostart")
                {
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    Application.Run(new MainForm(true));
                    return;
                }
            }

            if (args.Length > 0)
            {
                if (args[0] == "--play" || args[0] == "--playmulti" || args[0] == "--lib" || args[0] == "--dir")
                {
                    string file = "", multi = "", lib = "", dir = "", order = "seq";
                    int dur = 0, vol = 100;
                    bool fs = false;
                    for (int i = 0; i < args.Length; i++)
                    {
                        string a = args[i];
                        if (a == "--play" && i + 1 < args.Length) file = args[++i];
                        else if (a == "--playmulti" && i + 1 < args.Length) multi = args[++i];
                        else if (a == "--lib" && i + 1 < args.Length) lib = args[++i];
                        else if (a == "--dir" && i + 1 < args.Length) dir = args[++i];
                        else if (a == "--order" && i + 1 < args.Length) order = args[++i];
                        else if (a == "--duration" && i + 1 < args.Length) int.TryParse(args[++i], out dur);
                        else if (a == "--volume" && i + 1 < args.Length) int.TryParse(args[++i], out vol);
                        else if (a == "--fullscreen") fs = true;
                    }
                    List<string> playList;
                    string target = dir.Length > 0 ? dir : Util.LibDir;
                    if (multi.Length > 0) playList = MultiList(multi);
                    else if (file.Length > 0) playList = MultiList(file);
                    else playList = Util.BuildList(target, order);
                    Environment.Exit(Player.PlayList(playList, dur, vol, fs));
                }

                // --add "名称" "文件(多个用|分隔，可空)" "08:30,12:00" daily|workday|weekly|once "1,3,5" 分钟 音量 [source] [fullscreen]
                if (args[0] == "--add")
                {
                    try
                    {
                        TaskItem t = new TaskItem();
                        t.Name = args[1];
                        t.Media = args[2].Trim('"');
                        t.Times = args[3].Trim('"');
                        t.Repeat = args[4];
                        t.Days = args[5];
                        t.DurationMin = int.Parse(args[6]);
                        t.Volume = int.Parse(args[7]);
                        t.Source = args.Length > 8 && args[8].Length > 0 ? args[8] : "seq";
                        if (t.Source == "libseq" || t.Source == "folderseq") t.Source = "seq";
                        else if (t.Source == "libshuffle" || t.Source == "foldershuffle") t.Source = "shuffle";
                        else if (t.Source == "libone") t.Source = "one";
                        if (t.IsDefaultFolder) t.Media = "";
                        t.Fullscreen = args.Length > 9 && args[9] == "fullscreen";
                        string msg;
                        bool ok = Sched.Create(t, out msg);
                        if (ok)
                        {
                            List<TaskItem> next = new List<TaskItem>();
                            foreach (TaskItem x in Util.LoadAll()) if (x.Name != t.Name) next.Add(x);
                            next.Add(t);
                            Util.SaveAll(next);
                        }
                        Util.Log((ok ? "创建任务成功: " : "创建任务失败: ") + t.Name + " " + msg);
                        Environment.Exit(ok ? 0 : 1);
                    }
                    catch (Exception ex) { Util.Log("创建任务异常: " + ex.Message); Environment.Exit(9); }
                }

                if (args.Length > 1 && args[0] == "--remove")
                {
                    string msg;
                    bool ok = Sched.Delete(args[1], out msg);
                    if (ok)
                    {
                        List<TaskItem> next = new List<TaskItem>();
                        foreach (TaskItem x in Util.LoadAll()) if (x.Name != args[1]) next.Add(x);
                        Util.SaveAll(next);
                    }
                    Util.Log((ok ? "删除任务成功: " : "删除任务失败: ") + args[1] + " " + msg);
                    Environment.Exit(ok ? 0 : 1);
                }

                if (args[0] == "--rebuild")
                {
                    int okCount = 0, failCount = 0;
                    foreach (TaskItem t in Util.LoadAll())
                    {
                        string msg;
                        if (Sched.Create(t, out msg)) okCount++;
                        else { failCount++; Util.Log("重建失败: " + t.Name + " " + msg); }
                    }
                    Util.Log("重建任务完成: 成功 " + okCount + "，失败 " + failCount);
                    Environment.Exit(failCount > 0 ? 1 : 0);
                }

                // --startup on|off|status   开机自启开关（注册表 HKCU Run 写入/删除）
                if (args[0] == "--startup")
                {
                    if (args.Length > 1 && args[1] == "status")
                    {
                        // winexe 没有控制台，状态用退出码表达：0=已开启，1=已关闭
                        bool cur = Startup.IsEnabled();
                        Util.Log("开机自启状态: " + (cur ? "开" : "关") + " " + Startup.CommandLine);
                        Environment.Exit(cur ? 0 : 1);
                    }
                    bool on = args.Length > 1 && args[1] != "off";
                    string msg;
                    bool ok = Startup.Set(on, out msg);
                    Util.Log((ok ? "命令行设置开机自启: " : "命令行设置开机自启失败: ") + (on ? "开" : "关") + " " + msg);
                    Environment.Exit(ok ? 0 : 1);
                }

                if (args[0] == "--dialog")
                {
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    using (TaskDialog d = new TaskDialog(null)) d.ShowDialog();
                    return;
                }
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }

        static bool SamePath(string a, string b)
        {
            try { return string.Equals(Path.GetFullPath(a).TrimEnd('\\'), Path.GetFullPath(b).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase); }
            catch { return false; }
        }

        // 兼容 --playmulti "a|b" 这种直接给文件的调用
        static List<string> MultiList(string media)
        {
            List<string> r = new List<string>();
            foreach (string p in media.Split(new char[] { '|' }, StringSplitOptions.RemoveEmptyEntries))
                if (File.Exists(p.Trim())) r.Add(p.Trim());
            return r;
        }
    }

    // ============ 主界面 ============
    class MainForm : Form
    {
        ListView list;
        Label lblTip;
        List<TaskItem> items;
        Button btnStartup;
        NotifyIcon tray;
        bool startHidden;

        public MainForm() : this(false) { }

        public MainForm(bool hidden)
        {
            startHidden = hidden;
            Text = "定时播放  v1.6";
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(1040, 600);
            MinimumSize = new Size(1000, 480);
            Font = new Font("Microsoft YaHei UI", 9.5F);
            BackColor = Color.White;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            Util.EnsureLib();

            list = new ListView();
            list.Dock = DockStyle.Fill;
            list.View = View.Details;
            list.FullRowSelect = true;
            list.MultiSelect = false;
            list.HideSelection = false;
            list.GridLines = false;
            list.BorderStyle = BorderStyle.None;
            list.OwnerDraw = true;
            list.BackColor = Color.White;
            list.DrawColumnHeader += new DrawListViewColumnHeaderEventHandler(OnDrawHeader);
            list.DrawItem += delegate(object s, DrawListViewItemEventArgs e) { e.DrawDefault = false; };
            list.DrawSubItem += new DrawListViewSubItemEventHandler(OnDrawSubItem);
            list.Columns.Add("任务名称", 160);
            list.Columns.Add("播放时间", 150);
            list.Columns.Add("重复", 150);
            list.Columns.Add("播放内容", 160);
            list.Columns.Add("时长", 110);
            list.Columns.Add("音量", 60);
            list.DoubleClick += new EventHandler(OnEdit);
            Controls.Add(list);

            lblTip = new Label();
            lblTip.Dock = DockStyle.Bottom;
            lblTip.Height = 48;
            lblTip.TextAlign = ContentAlignment.MiddleLeft;
            lblTip.Padding = new Padding(14, 0, 0, 0);
            lblTip.ForeColor = Color.FromArgb(138, 75, 0);
            lblTip.BackColor = Program.OrangePale;
            Controls.Add(lblTip);

            Panel bar = new Panel();
            bar.Dock = DockStyle.Top;
            bar.Height = 62;
            bar.Padding = new Padding(12, 14, 12, 0);
            bar.BackColor = Color.White;
            bar.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen pen = new Pen(Program.OrangeLine))
                    e.Graphics.DrawLine(pen, 0, bar.Height - 1, bar.Width, bar.Height - 1);
            };
            Controls.Add(bar);

            FlowLayoutPanel flow = new FlowLayoutPanel();
            flow.Dock = DockStyle.Fill;
            flow.WrapContents = false;
            flow.AutoScroll = true;
            flow.FlowDirection = FlowDirection.LeftToRight;
            bar.Controls.Add(flow);

            AddButton(flow, "＋  新建任务", new EventHandler(OnNew), true);
            AddButton(flow, "编辑", new EventHandler(OnEdit), false);
            AddButton(flow, "删除", new EventHandler(OnDelete), false);
            AddButton(flow, "试播", new EventHandler(OnTest), false);
            AddButton(flow, "媒体库", new EventHandler(OnOpenLib), false);
            AddButton(flow, "重建任务", new EventHandler(OnRebuild), false);
            AddButton(flow, "日志", new EventHandler(OnLog), false);

            // 开机自启开关固定在工具栏右侧，不与左侧按钮抢位置
            btnStartup = AddButton(bar, "开机自启：关", new EventHandler(OnToggleStartup), false);
            btnStartup.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            bar.Resize += delegate { LayoutStartupButton(bar); };
            LayoutStartupButton(bar);
            btnStartup.BringToFront();

            LoadData();
            RefreshStartupButton();
            if (startHidden) SetupTray();
        }

        // —— 开机自启：注册表 Run 项开关 ——
        void LayoutStartupButton(Control bar)
        {
            if (btnStartup == null) return;
            btnStartup.Left = bar.ClientSize.Width - btnStartup.Width - 14;
            btnStartup.Top = 15;
        }

        void RefreshStartupButton()
        {
            if (btnStartup == null) return;
            bool on = Startup.IsEnabled();
            btnStartup.Text = on ? "开机自启：已开" : "开机自启：关";
            if (on)
            {
                btnStartup.BackColor = Program.Orange;
                btnStartup.ForeColor = Color.White;
                btnStartup.FlatAppearance.BorderColor = Program.Orange;
                btnStartup.FlatAppearance.MouseOverBackColor = Program.OrangeDark;
                btnStartup.FlatAppearance.MouseDownBackColor = Program.OrangeDark;
            }
            else
            {
                btnStartup.BackColor = Color.White;
                btnStartup.ForeColor = Program.TextDark;
                btnStartup.FlatAppearance.BorderColor = Program.OrangeLine;
                btnStartup.FlatAppearance.MouseOverBackColor = Program.OrangePale;
                btnStartup.FlatAppearance.MouseDownBackColor = Program.OrangePale2;
            }
        }

        void OnToggleStartup(object s, EventArgs e)
        {
            bool on = Startup.IsEnabled();
            if (on)
            {
                if (MessageBox.Show(this, "关闭后，开机时「定时播放」不再自动驻留托盘。\r\n\r\n"
                    + "注意：已建好的定时任务由 Windows 任务计划负责，关掉自启不影响它们照常到点播放。\r\n\r\n确定关闭？",
                    "关闭开机自启", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            }

            string msg;
            if (!Startup.Set(!on, out msg))
            {
                MessageBox.Show(this, "设置开机自启失败：\r\n" + msg, "失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            RefreshStartupButton();
            if (!on)
                MessageBox.Show(this, "已开启开机自启。\r\n\r\n写入：" + Startup.CommandLine
                    + "\r\n\r\n下次开机后程序会自动启动，缩在右下角托盘里（不弹窗），双击托盘图标可打开主界面。", "成功");
            else
                MessageBox.Show(this, "已关闭开机自启，启动项已从注册表移除。", "成功");
        }

        // —— 托盘驻留（开机自启时用） ——
        void SetupTray()
        {
            ShowInTaskbar = false;
            WindowState = FormWindowState.Minimized;

            tray = new NotifyIcon();
            Icon ico = null;
            try { ico = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            tray.Icon = ico != null ? ico : SystemIcons.Application;
            tray.Text = "定时播放 · 后台待命";
            tray.Visible = true;
            Util.Log("已进入托盘后台模式（开机自启），图标：" + (ico != null ? "OK" : "默认"));

            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Font = new Font("Microsoft YaHei UI", 9F);
            menu.Items.Add("打开主界面", null, delegate { ShowFromTray(); });
            menu.Items.Add("立即打开媒体库", null, delegate
            {
                Util.EnsureLib();
                Process.Start("explorer.exe", "\"" + Util.LibDir + "\"");
            });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("退出", null, delegate
            {
                tray.Visible = false;
                tray.Dispose();
                Application.Exit();
            });
            tray.ContextMenuStrip = menu;
            tray.DoubleClick += delegate { ShowFromTray(); };
        }

        void ShowFromTray()
        {
            ShowInTaskbar = true;
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
            BringToFront();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (startHidden) Hide();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (tray != null) { tray.Visible = false; tray.Dispose(); tray = null; }
            base.OnFormClosed(e);
        }

        Button AddButton(Control parent, string text, EventHandler h, bool primary)
        {
            Button b = new Button();
            b.Text = text;
            b.AutoSize = true;
            b.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            b.Padding = new Padding(16, 4, 16, 4);
            b.Margin = new Padding(0, 0, 8, 0);
            b.MinimumSize = new Size(0, 32);
            b.FlatStyle = FlatStyle.Flat;
            b.Cursor = Cursors.Hand;
            if (primary)
            {
                b.BackColor = Program.Orange;
                b.ForeColor = Color.White;
                b.Font = new Font(Font, FontStyle.Bold);
                b.FlatAppearance.BorderColor = Program.Orange;
                b.FlatAppearance.BorderSize = 0;
                b.FlatAppearance.MouseOverBackColor = Program.OrangeDark;
                b.FlatAppearance.MouseDownBackColor = Program.OrangeDark;
            }
            else
            {
                b.BackColor = Color.White;
                b.ForeColor = Program.TextDark;
                b.FlatAppearance.BorderColor = Program.OrangeLine;
                b.FlatAppearance.MouseOverBackColor = Program.OrangePale;
                b.FlatAppearance.MouseDownBackColor = Program.OrangePale2;
            }
            b.Click += h;
            parent.Controls.Add(b);
            return b;
        }

        // —— 自绘列表：橙色表头 + 橙色选中行 ——
        void OnDrawHeader(object s, DrawListViewColumnHeaderEventArgs e)
        {
            using (SolidBrush bg = new SolidBrush(Program.OrangePale))
                e.Graphics.FillRectangle(bg, e.Bounds);
            using (SolidBrush fg = new SolidBrush(Color.FromArgb(122, 67, 0)))
            using (StringFormat sf = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
            {
                Rectangle r = e.Bounds;
                r.X += 10;
                e.Graphics.DrawString(e.Header.Text, new Font("Microsoft YaHei UI", 9.5F, FontStyle.Bold), fg, r, sf);
            }
            using (Pen pen = new Pen(Program.OrangeLine))
                e.Graphics.DrawLine(pen, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
        }

        void OnDrawSubItem(object s, DrawListViewSubItemEventArgs e)
        {
            bool sel = e.Item.Selected;
            Color rowBg = sel ? Program.Orange : (e.ItemIndex % 2 == 1 ? Color.FromArgb(255, 251, 245) : Color.White);
            using (SolidBrush bg = new SolidBrush(rowBg))
                e.Graphics.FillRectangle(bg, e.Bounds);
            using (SolidBrush fg = new SolidBrush(sel ? Color.White : Program.TextDark))
            using (StringFormat sf = new StringFormat
            {
                LineAlignment = StringAlignment.Center,
                Trimming = StringTrimming.EllipsisCharacter,
                FormatFlags = StringFormatFlags.NoWrap
            })
            {
                Rectangle r = e.Bounds;
                r.X += 10;
                r.Width -= 12;
                e.Graphics.DrawString(e.SubItem.Text, e.Item.Font, fg, r, sf);
            }
        }

        void LoadData()
        {
            items = Util.LoadAll();
            list.BeginUpdate();
            list.Items.Clear();
            foreach (TaskItem t in items)
            {
                ListViewItem it = new ListViewItem(t.Name);
                it.SubItems.Add(string.Join(" / ", t.TimeList()));
                it.SubItems.Add(t.RepeatText());
                it.SubItems.Add(t.SourceText());
                it.SubItems.Add(t.DurationText());
                it.SubItems.Add(t.Volume.ToString());
                it.Tag = t;
                list.Items.Add(it);
            }
            list.EndUpdate();
            int n = Util.LibFiles().Count;
            lblTip.Text = "媒体库：" + Util.LibDir + "（" + n + " 个音视频，可直接往里拖文件，可建子文件夹分类）\r\n"
                        + "共 " + items.Count + " 个定时任务；整个文件夹可整体拷到其它电脑，点「重建任务」即可恢复。";
        }

        void OnNew(object s, EventArgs e)
        {
            TaskDialog d = new TaskDialog(null);
            if (d.ShowDialog(this) == DialogResult.OK) SaveItem(d.Result, null);
        }

        void OnEdit(object s, EventArgs e)
        {
            if (list.SelectedItems.Count == 0) { MessageBox.Show(this, "请先选中一行任务。", "提示"); return; }
            TaskItem old = (TaskItem)list.SelectedItems[0].Tag;
            TaskDialog d = new TaskDialog(old);
            if (d.ShowDialog(this) == DialogResult.OK) SaveItem(d.Result, old.Name);
        }

        void SaveItem(TaskItem t, string oldName)
        {
            string msg;
            if (!Sched.Create(t, out msg))
            {
                MessageBox.Show(this, "创建系统定时任务失败：\r\n" + msg, "失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            if (!string.IsNullOrEmpty(oldName) && oldName != t.Name) Sched.Delete(oldName, out msg);

            List<TaskItem> next = new List<TaskItem>();
            bool replaced = false;
            foreach (TaskItem x in items)
            {
                if (x.Name == t.Name || (!string.IsNullOrEmpty(oldName) && x.Name == oldName)) { next.Add(t); replaced = true; }
                else next.Add(x);
            }
            if (!replaced) next.Add(t);
            items = next;
            Util.SaveAll(items);
            LoadData();
            MessageBox.Show(this, "已保存：「" + t.Name + "」\r\n\r\n时间：" + string.Join(" / ", t.TimeList()) + "（" + t.RepeatText() + "）\r\n内容："
                + t.SourceText() + "，时长 " + t.DurationText() + "，音量 " + t.Volume, "成功",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        void OnDelete(object s, EventArgs e)
        {
            if (list.SelectedItems.Count == 0) { MessageBox.Show(this, "请先选中一行任务。", "提示"); return; }
            TaskItem t = (TaskItem)list.SelectedItems[0].Tag;
            if (MessageBox.Show(this, "确定删除任务「" + t.Name + "」？", "确认", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return;

            string msg;
            Sched.Delete(t.Name, out msg);
            List<TaskItem> next = new List<TaskItem>();
            foreach (TaskItem x in items) if (x.Name != t.Name) next.Add(x);
            items = next;
            Util.SaveAll(items);
            LoadData();
        }

        void OnTest(object s, EventArgs e)
        {
            TaskItem t = null;
            if (list.SelectedItems.Count > 0) t = (TaskItem)list.SelectedItems[0].Tag;

            string folder = t != null ? t.FolderPath : Util.LibDir;
            string order = t != null ? t.Source : "seq";
            int vol = t != null ? t.Volume : 100;
            bool fs = t != null && t.Fullscreen;

            List<string> first = Util.BuildList(folder, order);
            if (first.Count == 0)
            {
                MessageBox.Show(this, "没有可播放的内容。\r\n播放文件夹：" + folder, "提示");
                return;
            }
            string args = "--play \"" + first[0] + "\" --duration 15 --volume " + vol + (fs ? " --fullscreen" : "");
            Process.Start(Application.ExecutablePath, args);
        }

        void OnOpenLib(object s, EventArgs e)
        {
            Util.EnsureLib();
            Process.Start("explorer.exe", "\"" + Util.LibDir + "\"");
        }

        void OnRebuild(object s, EventArgs e)
        {
            if (items.Count == 0) { MessageBox.Show(this, "列表里没有任务可重建。", "提示"); return; }
            if (MessageBox.Show(this, "将按当前列表在这台电脑上重新登记 " + items.Count + " 个定时任务（同名会覆盖）。\r\n通常用于把整个文件夹拷到新电脑后一键恢复。",
                "重建全部任务", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;

            int ok = 0, fail = 0;
            StringBuilder errs = new StringBuilder();
            foreach (TaskItem t in items)
            {
                string msg;
                if (Sched.Create(t, out msg)) ok++;
                else { fail++; errs.AppendLine(t.Name + "：" + msg); }
            }
            Util.Log("重建任务：成功 " + ok + "，失败 " + fail);
            MessageBox.Show(this, "重建完成，成功 " + ok + " 个，失败 " + fail + " 个。"
                + (fail > 0 ? "\r\n\r\n" + errs.ToString() : ""), "完成");
        }

        void OnLog(object s, EventArgs e)
        {
            if (!File.Exists(Util.LogPath)) { MessageBox.Show(this, "还没有播放日志。", "提示"); return; }
            Process.Start("notepad.exe", "\"" + Util.LogPath + "\"");
        }
    }

    // ============ 新建 / 编辑 对话框 ============
    class TaskDialog : Form
    {
        public TaskItem Result;
        TextBox txtName, txtMedia;
        ComboBox cboRepeat, cboSource;
        ListBox lstTimes;
        NumericUpDown numMin, numVol;
        CheckBox chkFull;
        CheckBox[] chkDays = new CheckBox[7];
        FlowLayoutPanel dayPanel;
        Button btnBrowse, btnBrowseFile, btnAddTime, btnDelTime;
        Label lblLibInfo;
        TaskItem src;

        public TaskDialog(TaskItem item)
        {
            src = item;
            Text = item == null ? "新建定时播放任务" : "编辑定时播放任务";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new Size(560, 404);
            Font = new Font("Microsoft YaHei UI", 9F);
            BackColor = Color.White;

            Label l1 = new Label(); l1.Text = "任务名称"; l1.SetBounds(16, 22, 80, 22); Controls.Add(l1);
            txtName = new TextBox(); txtName.SetBounds(102, 18, 436, 25); Controls.Add(txtName);

            Label l2 = new Label(); l2.Text = "播放顺序"; l2.SetBounds(16, 58, 80, 22); Controls.Add(l2);
            cboSource = new ComboBox(); cboSource.SetBounds(102, 54, 230, 25);
            cboSource.DropDownStyle = ComboBoxStyle.DropDownList;
            cboSource.Items.AddRange(new object[] { "顺序播放", "随机播放", "随机一首" });
            cboSource.SelectedIndex = 0;
            Controls.Add(cboSource);

            lblLibInfo = new Label();
            lblLibInfo.SetBounds(340, 58, 200, 22);
            lblLibInfo.ForeColor = Color.Gray;
            Controls.Add(lblLibInfo);

            Label l3 = new Label(); l3.Text = "指定播放"; l3.SetBounds(16, 94, 80, 22); Controls.Add(l3);
            txtMedia = new TextBox(); txtMedia.SetBounds(102, 90, 272, 25); txtMedia.AllowDrop = true; Controls.Add(txtMedia);
            txtMedia.DragEnter += delegate(object s, DragEventArgs e) { if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy; };
            txtMedia.DragDrop += delegate(object s, DragEventArgs e)
            {
                string[] f = (string[])e.Data.GetData(DataFormats.FileDrop);
                if (f != null && f.Length > 0) { txtMedia.Text = f[0]; SyncSource(); }
            };
            txtMedia.TextChanged += delegate(object s, EventArgs e) { SyncSource(); };
            btnBrowse = new Button(); btnBrowse.Text = "选文件夹"; btnBrowse.SetBounds(378, 89, 86, 27);
            btnBrowse.FlatStyle = FlatStyle.Flat;
            btnBrowse.Cursor = Cursors.Hand;
            btnBrowse.BackColor = Color.White;
            btnBrowse.ForeColor = Program.TextDark;
            btnBrowse.FlatAppearance.BorderColor = Program.OrangeLine;
            btnBrowse.FlatAppearance.MouseOverBackColor = Program.OrangePale;
            Controls.Add(btnBrowse);
            btnBrowse.Click += delegate(object s, EventArgs e)
            {
                FolderBrowserDialog fbd = new FolderBrowserDialog();
                fbd.Description = "选择要播放的文件夹（含子文件夹里的音视频）";
                fbd.ShowNewFolderButton = true;
                string cur = txtMedia.Text.Trim();
                if (cur.Length > 0 && Directory.Exists(cur)) fbd.SelectedPath = cur;
                if (fbd.ShowDialog(this) == DialogResult.OK && fbd.SelectedPath.Length > 0)
                {
                    txtMedia.Text = fbd.SelectedPath;
                    SyncSource();
                }
            };

            btnBrowseFile = new Button(); btnBrowseFile.Text = "选文件"; btnBrowseFile.SetBounds(468, 89, 74, 27);
            btnBrowseFile.FlatStyle = FlatStyle.Flat;
            btnBrowseFile.Cursor = Cursors.Hand;
            btnBrowseFile.BackColor = Color.White;
            btnBrowseFile.ForeColor = Program.TextDark;
            btnBrowseFile.FlatAppearance.BorderColor = Program.OrangeLine;
            btnBrowseFile.FlatAppearance.MouseOverBackColor = Program.OrangePale;
            Controls.Add(btnBrowseFile);
            btnBrowseFile.Click += delegate(object s, EventArgs e)
            {
                OpenFileDialog ofd = new OpenFileDialog();
                ofd.Title = "选择要播放的音视频文件";
                ofd.Filter = "音频/视频|*.mp3;*.wav;*.wma;*.m4a;*.aac;*.flac;*.ogg;*.ape;*.mp4;*.mkv;*.avi;*.mov;*.wmv;*.flv;*.ts;*.webm|所有文件|*.*";
                string cur = txtMedia.Text.Trim();
                if (cur.Length > 0 && File.Exists(cur))
                {
                    ofd.InitialDirectory = Path.GetDirectoryName(cur);
                    ofd.FileName = Path.GetFileName(cur);
                }
                if (ofd.ShowDialog(this) == DialogResult.OK && ofd.FileName.Length > 0)
                {
                    txtMedia.Text = ofd.FileName;
                    SyncSource();
                }
            };

            Label l4 = new Label(); l4.Text = "播放时间"; l4.SetBounds(16, 130, 80, 22); Controls.Add(l4);
            lstTimes = new ListBox(); lstTimes.SetBounds(102, 126, 110, 62);
            lstTimes.BorderStyle = BorderStyle.FixedSingle;
            Controls.Add(lstTimes);
            btnAddTime = new Button(); btnAddTime.Text = "＋ 添加时间"; btnAddTime.SetBounds(220, 126, 100, 27);
            StyleFlat(btnAddTime);
            btnAddTime.Click += delegate(object s, EventArgs e) { AddTime(); };
            Controls.Add(btnAddTime);
            btnDelTime = new Button(); btnDelTime.Text = "－ 删除"; btnDelTime.SetBounds(220, 158, 100, 27);
            StyleFlat(btnDelTime);
            btnDelTime.Click += delegate(object s, EventArgs e)
            {
                if (lstTimes.SelectedIndex >= 0) lstTimes.Items.RemoveAt(lstTimes.SelectedIndex);
            };
            Controls.Add(btnDelTime);
            Label l4b = new Label(); l4b.Text = "可加多个时间点"; l4b.SetBounds(330, 132, 214, 22);
            l4b.ForeColor = Color.Gray;
            Controls.Add(l4b);

            Label l5 = new Label(); l5.Text = "重复"; l5.SetBounds(16, 196, 80, 22); Controls.Add(l5);
            cboRepeat = new ComboBox(); cboRepeat.SetBounds(102, 192, 230, 25);
            cboRepeat.DropDownStyle = ComboBoxStyle.DropDownList;
            cboRepeat.Items.AddRange(new object[] { "每天", "工作日（周一至周五）", "每周指定几天", "只播放一次" });
            cboRepeat.SelectedIndex = 0;
            cboRepeat.SelectedIndexChanged += delegate(object s, EventArgs e) { dayPanel.Visible = (cboRepeat.SelectedIndex == 2); };
            Controls.Add(cboRepeat);

            dayPanel = new FlowLayoutPanel();
            dayPanel.SetBounds(102, 224, 436, 30);
            dayPanel.FlowDirection = FlowDirection.LeftToRight;
            dayPanel.WrapContents = false;
            string[] dn = { "周一", "周二", "周三", "周四", "周五", "周六", "周日" };
            for (int i = 0; i < 7; i++)
            {
                chkDays[i] = new CheckBox();
                chkDays[i].Text = dn[i];
                chkDays[i].Width = 56;
                chkDays[i].Checked = i < 5;
                dayPanel.Controls.Add(chkDays[i]);
            }
            dayPanel.Visible = false;
            Controls.Add(dayPanel);

            Label l6 = new Label(); l6.Text = "播放时长"; l6.SetBounds(16, 264, 80, 22); Controls.Add(l6);
            numMin = new NumericUpDown(); numMin.SetBounds(102, 260, 70, 25);
            numMin.Minimum = 0; numMin.Maximum = 600; numMin.Value = 0; Controls.Add(numMin);
            Label l6b = new Label(); l6b.Text = "分钟（0 = 整段播完）"; l6b.SetBounds(180, 264, 200, 22); Controls.Add(l6b);

            Label l7 = new Label(); l7.Text = "音量"; l7.SetBounds(16, 298, 80, 22); Controls.Add(l7);
            numVol = new NumericUpDown(); numVol.SetBounds(102, 294, 70, 25);
            numVol.Minimum = 0; numVol.Maximum = 100; numVol.Value = 100; Controls.Add(numVol);
            Label l7b = new Label(); l7b.Text = "0 - 100"; l7b.SetBounds(180, 298, 120, 22); Controls.Add(l7b);

            chkFull = new CheckBox(); chkFull.Text = "视频全屏播放（音频任务请勿勾选）"; chkFull.SetBounds(300, 296, 260, 24); Controls.Add(chkFull);

            Button ok = new Button(); ok.Text = "保存"; ok.SetBounds(340, 344, 94, 32);
            ok.FlatStyle = FlatStyle.Flat;
            ok.BackColor = Program.Orange;
            ok.ForeColor = Color.White;
            ok.Font = new Font(Font, FontStyle.Bold);
            ok.FlatAppearance.BorderSize = 0;
            ok.FlatAppearance.MouseOverBackColor = Program.OrangeDark;
            ok.Cursor = Cursors.Hand;
            ok.Click += new EventHandler(OnOk);
            Controls.Add(ok);
            Button cancel = new Button(); cancel.Text = "取消"; cancel.SetBounds(444, 344, 94, 32); cancel.DialogResult = DialogResult.Cancel;
            StyleFlat(cancel);
            Controls.Add(cancel);

            AcceptButton = ok;
            CancelButton = cancel;

            cboSource.SelectedIndexChanged += delegate(object s, EventArgs e) { SyncSource(); };

            lstTimes.Items.Add("08:30");
            txtMedia.Text = "";
            if (item != null)
            {
                txtName.Text = item.Name;
                txtMedia.Text = item.IsDefaultFolder ? "" : item.Media;
                lstTimes.Items.Clear();
                foreach (string tm in item.TimeList()) lstTimes.Items.Add(tm);
                if (lstTimes.Items.Count == 0) lstTimes.Items.Add("08:30");
                if (item.Repeat == "daily") cboRepeat.SelectedIndex = 0;
                else if (item.Repeat == "workday") cboRepeat.SelectedIndex = 1;
                else if (item.Repeat == "weekly") cboRepeat.SelectedIndex = 2;
                else cboRepeat.SelectedIndex = 3;
                for (int i = 0; i < 7; i++) chkDays[i].Checked = false;
                foreach (string p in item.Days.Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    int n;
                    if (int.TryParse(p, out n) && n >= 1 && n <= 7) chkDays[n - 1].Checked = true;
                }
                numMin.Value = Math.Min(numMin.Maximum, item.DurationMin);
                numVol.Value = Math.Min(numVol.Maximum, item.Volume);
                chkFull.Checked = item.Fullscreen;
                if (item.Source == "shuffle") cboSource.SelectedIndex = 1;
                else if (item.Source == "one") cboSource.SelectedIndex = 2;
                else cboSource.SelectedIndex = 0;
            }
            SyncSource();
        }

        void StyleFlat(Button b)
        {
            b.FlatStyle = FlatStyle.Flat;
            b.BackColor = Color.White;
            b.ForeColor = Program.TextDark;
            b.FlatAppearance.BorderColor = Program.OrangeLine;
            b.FlatAppearance.MouseOverBackColor = Program.OrangePale;
            b.Cursor = Cursors.Hand;
        }

        void AddTime()
        {
            using (Form f = new Form())
            {
                f.Text = "添加播放时间";
                f.StartPosition = FormStartPosition.CenterParent;
                f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.MinimizeBox = false;
                f.MaximizeBox = false;
                f.ClientSize = new Size(260, 120);
                f.Font = Font;
                f.BackColor = Color.White;
                DateTimePicker dtp = new DateTimePicker();
                dtp.Format = DateTimePickerFormat.Custom;
                dtp.CustomFormat = "HH:mm";
                dtp.ShowUpDown = true;
                dtp.SetBounds(56, 26, 100, 25);
                f.Controls.Add(dtp);
                Button ok = new Button(); ok.Text = "确定"; ok.DialogResult = DialogResult.OK; ok.SetBounds(56, 70, 70, 28);
                ok.FlatStyle = FlatStyle.Flat; ok.BackColor = Program.Orange; ok.ForeColor = Color.White; ok.FlatAppearance.BorderSize = 0;
                f.Controls.Add(ok);
                Button no = new Button(); no.Text = "取消"; no.DialogResult = DialogResult.Cancel; no.SetBounds(134, 70, 70, 28);
                no.FlatStyle = FlatStyle.Flat; no.BackColor = Color.White; no.FlatAppearance.BorderColor = Program.OrangeLine;
                f.Controls.Add(no);
                f.AcceptButton = ok; f.CancelButton = no;
                if (f.ShowDialog(this) == DialogResult.OK)
                {
                    string v = dtp.Value.ToString("HH:mm");
                    bool exists = false;
                    foreach (object o in lstTimes.Items) if ((string)o == v) exists = true;
                    if (!exists) lstTimes.Items.Add(v);
                }
            }
        }

        void SyncSource()
        {
            string sel = txtMedia.Text.Trim();
            cboSource.Enabled = !File.Exists(sel);   // 只播单个文件时，顺序没意义
            int libN = Util.LibFiles().Count;
            if (sel.Length == 0)
            {
                lblLibInfo.Text = "不填 = 播放媒体库全部（" + libN + " 个）";
                lblLibInfo.ForeColor = libN > 0 ? Color.Gray : Color.Firebrick;
            }
            else if (File.Exists(sel))
            {
                lblLibInfo.Text = "只播这 1 个文件";
                lblLibInfo.ForeColor = Util.IsMedia(sel) ? Color.Gray : Color.Firebrick;
            }            else if (!Directory.Exists(sel))
            {
                lblLibInfo.Text = "路径不存在";
                lblLibInfo.ForeColor = Color.Firebrick;
            }
            else
            {
                int m = Util.ScanDir(sel).Count;
                lblLibInfo.Text = "文件夹内 " + m + " 个音视频";
                lblLibInfo.ForeColor = m > 0 ? Color.Gray : Color.Firebrick;
            }
        }

        void OnOk(object s, EventArgs e)
        {
            string name = txtName.Text.Trim();
            if (name.Length == 0) { MessageBox.Show(this, "请填写任务名称。", "提示"); return; }
            if (name.IndexOfAny(new char[] { '\\', '/', ':', '*', '?', '"', '<', '>', '|' }) >= 0)
            { MessageBox.Show(this, "任务名称不能包含 \\ / : * ? \" < > | 等字符。", "提示"); return; }
            if (lstTimes.Items.Count == 0) { MessageBox.Show(this, "请至少添加一个播放时间。", "提示"); return; }

            TaskItem t = new TaskItem();
            t.Name = name;
            StringBuilder tb = new StringBuilder();
            foreach (object o in lstTimes.Items)
            {
                if (tb.Length > 0) tb.Append(',');
                tb.Append((string)o);
            }
            t.Times = tb.ToString();
            t.DurationMin = (int)numMin.Value;
            t.Volume = (int)numVol.Value;
            t.Fullscreen = chkFull.Checked;

            if (cboSource.SelectedIndex == 1) t.Source = "shuffle";
            else if (cboSource.SelectedIndex == 2) t.Source = "one";
            else t.Source = "seq";

            string sel = txtMedia.Text.Trim();
            if (sel.Length == 0)
            {
                // 不指定 = 整个媒体库
                if (Util.LibFiles().Count == 0)
                {
                    MessageBox.Show(this, "没指定播放内容时默认播媒体库，但媒体库还是空的：\r\n" + Util.LibDir, "提示");
                    return;
                }
                t.Media = "";
            }
            else if (File.Exists(sel))
            {
                if (!Util.IsMedia(sel)) { MessageBox.Show(this, "这个文件不是支持的音视频格式。", "提示"); return; }
                t.Media = sel;
            }
            else if (Directory.Exists(sel))
            {
                if (Util.ScanDir(sel).Count == 0)
                {
                    MessageBox.Show(this, "这个文件夹里没有找到音频或视频文件：\r\n" + sel, "提示");
                    return;
                }
                t.Media = sel;
                if (t.IsDefaultFolder) t.Media = "";   // 媒体库存相对位置，换电脑、换路径都还找得到
            }
            else
            {
                MessageBox.Show(this, "路径不存在：\r\n" + sel, "提示");
                return;
            }

            if (cboRepeat.SelectedIndex == 0) { t.Repeat = "daily"; t.Days = "1,2,3,4,5,6,7"; }
            else if (cboRepeat.SelectedIndex == 1) { t.Repeat = "workday"; t.Days = "1,2,3,4,5"; }
            else if (cboRepeat.SelectedIndex == 2)
            {
                StringBuilder sb = new StringBuilder();
                for (int i = 0; i < 7; i++) if (chkDays[i].Checked) { if (sb.Length > 0) sb.Append(','); sb.Append(i + 1); }
                if (sb.Length == 0) { MessageBox.Show(this, "请至少勾选一天。", "提示"); return; }
                t.Repeat = "weekly"; t.Days = sb.ToString();
            }
            else { t.Repeat = "once"; t.Days = ""; }

            Result = t;
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
