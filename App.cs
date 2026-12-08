using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

internal static class Rules
{
    internal static readonly string[] Defaults = { "chrome", "ChatGPT", "iCloud", "iCloudHome", "iCloudDrive", "iCloudPhotos" };
    static readonly Regex Protected = new Regex(@"defender|msmpeng|nissrv|securityhealth|gputweak|gpu tweak|gt3|afterburner|precision[ _-]*x|rivatuner|rtss|firestorm|thundermaster|trixx|aorus|radeon|adrenalin|nvidia|arc[ _-]*control|baballonia|babylonia|babble|vrcft|vrcfacetracking|openvr|vrserver|vrmonitor|vrcompositor|openai[.]codex", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    static readonly Regex SteamProcess = new Regex(@"^(steam(?:service|webhelper|errorreporter(?:64)?)?|steamvr.*|vrserver|vrmonitor|vrcompositor|vrdashboard|vrwebhelper|vrstartup)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    internal static bool Blocked(string path, string description, string windows)
    {
        return path.StartsWith(windows.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)
            || Protected.IsMatch(path + " " + description)
            || SteamProcess.IsMatch(Path.GetFileNameWithoutExtension(path))
            || path.IndexOf("\\SteamVR\\", StringComparison.OrdinalIgnoreCase) >= 0
            || description.IndexOf("SteamVR", StringComparison.OrdinalIgnoreCase) >= 0;
    }
}

internal sealed class Tray : ApplicationContext
{
    readonly string dir;
    readonly HashSet<string> targets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    readonly NotifyIcon icon = new NotifyIcon();
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
    readonly ContextMenuStrip menu = new ContextMenuStrip();
    readonly int session = Process.GetCurrentProcess().SessionId;
    bool active;
    int misses;
    int trimDelay;
    readonly List<Process> pendingTrim = new List<Process>();
    string Config { get { return Path.Combine(dir, "targets.txt"); } }
    string LogPath { get { return Path.Combine(dir, "activity.log"); } }

    internal Tray() : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SteamVRAppRest")) { }

    internal Tray(string dataDirectory)
    {
        dir = dataDirectory;
        Directory.CreateDirectory(dir);
        if (File.Exists(Config)) targets.UnionWith(File.ReadAllLines(Config));
        else { targets.UnionWith(Rules.Defaults); Save(); }
        icon.Icon = SystemIcons.Application;
        icon.ContextMenuStrip = menu;
        menu.Opening += delegate { BuildMenu(); };
        icon.Text = "SteamVR App Rest・待機中";
        icon.Visible = true;
        Log("常駐開始 v" + Application.ProductVersion + " PID=" + Process.GetCurrentProcess().Id + " Session=" + session);
        timer.Interval = 4000;
        timer.Tick += delegate { Check(); };
        Check();
        timer.Start();
    }

    void Save()
    {
        string tmp = Config + ".tmp";
        File.WriteAllLines(tmp, targets.OrderBy(x => x).ToArray());
        if (File.Exists(Config)) File.Replace(tmp, Config, null);
        else File.Move(tmp, Config);
    }

    void Log(string message)
    {
        try {
            if (File.Exists(LogPath) && new FileInfo(LogPath).Length > 262144)
                File.WriteAllText(LogPath, "");
            File.AppendAllText(LogPath, DateTime.Now.ToString("s") + "  " + message + Environment.NewLine);
        } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    void BuildMenu()
    {
        while (menu.Items.Count > 0) menu.Items[0].Dispose();
        menu.Items.Add(active ? "SteamVR 動作中" : "SteamVR 待機中").Enabled = false;
        var list = new ToolStripMenuItem("対象アプリ");
        menu.Items.Add(list);
        foreach (var entry in Rules.Defaults.Concat(targets.Where(Path.IsPathRooted)).ToArray()) {
            string key = entry;
            var item = new ToolStripMenuItem(entry);
            item.Checked = targets.Contains(entry);
            item.Click += delegate {
                if (!targets.Remove(key)) targets.Add(key);
                Save();
            };
            list.DropDownItems.Add(item);
        }
        list.DropDownItems.Add("実行ファイルを追加…", null, delegate {
            using (var dlg = new OpenFileDialog { Filter = "アプリ (*.exe)|*.exe" }) {
                if (dlg.ShowDialog() != DialogResult.OK) return;
                try {
                    if (Blocked(dlg.FileName)) {
                        MessageBox.Show("この実行ファイルは保護対象です。"); return;
                    }
                } catch (IOException) { MessageBox.Show("実行ファイルを読み取れません。"); return; }
                  catch (UnauthorizedAccessException) { MessageBox.Show("実行ファイルを読み取れません。"); return; }
                targets.Add(dlg.FileName); Save();
            }
        });
        menu.Items.Add("動作ログ", null, delegate {
            Log("ログを表示");
            Process.Start("notepad.exe", "\"" + LogPath + "\"");
        });
        menu.Items.Add("常駐を終了", null, delegate { ExitThread(); });
    }

    static bool Blocked(string path)
    {
        var info = FileVersionInfo.GetVersionInfo(path);
        return Rules.Blocked(path, info.ProductName + " " + info.FileDescription + " " + info.OriginalFilename,
                             Environment.GetFolderPath(Environment.SpecialFolder.Windows));
    }

    void Check()
    {
        bool running = false;
        foreach (var p in Process.GetProcessesByName("vrserver")) using (p) {
            try { if (p.SessionId == session) running = true; }
            catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { }
        }
        if (!running) {
            if (active && ++misses >= 3) {
                TrimRemaining(false); active = false; icon.Text = "SteamVR App Rest・待機中"; Log("SteamVR 終了");
            }
            return;
        }
        misses = 0;
        if (active) {
            if (trimDelay > 0 && --trimDelay == 0) TrimRemaining();
            return;
        }
        TrimRemaining(false);
        trimDelay = 3;
        active = true; icon.Text = "SteamVR App Rest・VR動作中"; Log("SteamVR 検出");
        foreach (string name in targets.Select(x => Path.IsPathRooted(x) ? Path.GetFileNameWithoutExtension(x) : x)
                                       .Distinct(StringComparer.OrdinalIgnoreCase)) {
            foreach (var p in Process.GetProcessesByName(name)) using (p) {
                try {
                    if (p.SessionId != session) continue;
                    CloseWindows(p);
                } catch (InvalidOperationException) { }
                  catch (System.ComponentModel.Win32Exception e) { Log(name + " 確認不可 " + e.NativeErrorCode); }
                  catch (FileNotFoundException) { } catch (ArgumentException) { }
            }
        }
    }

    delegate bool EachWindow(IntPtr window, IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumWindows(EachWindow callback, IntPtr data);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out uint pid);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr window);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr window, uint relation);
    [DllImport("user32.dll", SetLastError = true)] static extern bool PostMessage(IntPtr window, uint msg, IntPtr wp, IntPtr lp);

    [DllImport("psapi.dll")] static extern bool EmptyWorkingSet(IntPtr process);

    void TrimRemaining(bool trim = true)
    {
        foreach (var p in pendingTrim) using (p) {
            try {
                if (trim && !p.HasExited && EmptyWorkingSet(p.Handle))
                    Log(p.ProcessName + " 物理メモリの整理を要求");
            } catch (InvalidOperationException) { }
              catch (System.ComponentModel.Win32Exception) { }
        }
        pendingTrim.Clear();
    }

    void CloseWindows(Process p)
    {
        // Keep a handle open while matching windows to this process.
        IntPtr handle = p.Handle;
        string path = p.MainModule.FileName;
        if (!(targets.Contains(path) || (Rules.Defaults.Contains(p.ProcessName, StringComparer.OrdinalIgnoreCase)
              && targets.Contains(p.ProcessName)))) return;
        if (Blocked(path)) { Log(p.ProcessName + " 保護対象のためスキップ"); return; }
        var retained = Process.GetProcessById(p.Id);
        try {
            if (retained.StartTime == p.StartTime) {
                pendingTrim.Add(retained);
                retained = null;
            }
        } finally { if (retained != null) retained.Dispose(); }
        int count = 0;
        int failed = 0;
        EnumWindows(delegate(IntPtr w, IntPtr data) {
            uint pid;
            GetWindowThreadProcessId(w, out pid);
            if (pid == p.Id && IsWindowVisible(w) && IsWindowEnabled(w) && GetWindow(w, 4) == IntPtr.Zero) {
                if (PostMessage(w, 0x0010, IntPtr.Zero, IntPtr.Zero)) count++;
                else { failed++; Log(p.ProcessName + " 終了要求の送信失敗 " + Marshal.GetLastWin32Error()); }
            }
            return true;
        }, IntPtr.Zero);
        if (count > 0) Log(p.ProcessName + " 終了要求 " + count + " ウィンドウ");
        else if (failed == 0) Log(p.ProcessName + " 終了要求なし（操作可能な通常ウィンドウなし）");
    }

    protected override void ExitThreadCore()
    {
        Log("常駐終了");
        TrimRemaining(false); timer.Dispose(); icon.Visible = false; icon.Dispose(); menu.Dispose();
        base.ExitThreadCore();
    }

    [STAThread] static void Main()
    {
        bool first;
        using (var mutex = new Mutex(true, @"Local\SteamVRAppRest-v1", out first)) {
            if (!first) return;
            Application.EnableVisualStyles();
            Application.Run(new Tray());
        }
    }
}
