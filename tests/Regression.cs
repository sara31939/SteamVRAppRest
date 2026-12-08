using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

class Regression
{
    static void Assert(bool success, string message)
    {
        if (!success) throw new Exception("FAIL: " + message);
        Console.WriteLine("PASS: " + message);
    }
    static bool Blocked(string path, string description = "")
    {
        return Rules.Blocked(path, description, @"C:\Windows");
    }
    [STAThread] static void Main(string[] args)
    {
        Assert(!Blocked(@"D:\SteamLibrary\steamapps\common\Example\Example.exe"), "Registered apps in SteamLibrary are eligible");
        Assert(!Blocked(@"C:\Tools\steam-tools\Example.exe"), "Parent directory containing steam does not exclude unrelated app");
        foreach (var path in new[] {
            @"C:\Windows\System32\notepad.exe", @"C:\Tools\MsMpEng.exe", @"C:\Tools\NisSrv.exe",
            @"C:\Tools\SecurityHealthService.exe", @"C:\Tools\GT3ControlService.exe",
            @"C:\Tools\GT3 mobile service.exe", @"C:\Tools\GPUTweakIII.exe", @"C:\Tools\MSIAfterburner.exe",
            @"C:\Tools\RTSS.exe", @"C:\Tools\NVIDIA\Control.exe", @"C:\Tools\AMD\RadeonSoftware.exe",
            @"C:\Tools\Baballonia.exe", @"C:\Tools\VRCFT.exe", @"C:\Tools\VRCFaceTracking.exe",
            @"D:\SteamLibrary\steamapps\common\SteamVR\bin\win64\Other.exe", @"C:\Tools\vrserver.exe",
            @"C:\Tools\steam.exe", @"C:\Tools\steamwebhelper.exe",
            @"C:\Program Files\WindowsApps\OpenAI.Codex_1.0\app\ChatGPT.exe"
        }) Assert(Blocked(path), "Protected: " + path);
        foreach (var description in new[] { "Microsoft Defender", "GPU Tweak III", "Baballonia", "VRCFaceTracking", "SteamVR" })
            Assert(Blocked(@"C:\Tools\renamed.exe", description), "Product metadata protects " + description);
        if (args.Length == 0) return;
        string root = Path.GetFullPath(args[0]);
        string profile = Path.Combine(root, "profile"); Directory.CreateDirectory(profile);
        string allowed = Path.Combine(root, "Allowed.exe");
        string denied = Path.Combine(root, "Baballonia.exe");
        string otherDir = Path.Combine(root, "unregistered"); Directory.CreateDirectory(otherDir);
        string unregistered = Path.Combine(otherDir, "Allowed.exe"); File.Copy(allowed, unregistered, true);
        File.WriteAllLines(Path.Combine(profile, "targets.txt"), new[] { allowed, denied });
        using (var a = Process.Start(allowed, "\"" + Path.Combine(root, "allowed.log") + "\""))
        using (var b = Process.Start(denied, "\"" + Path.Combine(root, "protected.log") + "\""))
        using (var c = Process.Start(unregistered, "\"" + Path.Combine(root, "unregistered.log") + "\""))
        {
            try {
                Assert(a.WaitForInputIdle(10000) && b.WaitForInputIdle(10000) && c.WaitForInputIdle(10000), "Test windows ready");
                var tray = new Tray(profile);
                try {
                    var close = typeof(Tray).GetMethod("CloseWindows", BindingFlags.Instance | BindingFlags.NonPublic);
                    close.Invoke(tray, new object[] { a }); close.Invoke(tray, new object[] { b }); close.Invoke(tray, new object[] { c });
                    Thread.Sleep(1500);
                    Assert(File.ReadAllLines(Path.Combine(root, "allowed.log")).Length == 1, "Registered exact-path app received WM_CLOSE");
                    Assert(!File.Exists(Path.Combine(root, "protected.log")), "Protected registered app received no WM_CLOSE");
                    Assert(!File.Exists(Path.Combine(root, "unregistered.log")), "Same-name unregistered executable received no WM_CLOSE");
                    Console.WriteLine(File.ReadAllText(Path.Combine(profile, "activity.log")));
                } finally { tray.ExitThread(); }
            } finally {
                // Only our three empty test windows are terminated.
                foreach (var p in new[] { a, b, c }) if (!p.HasExited) { p.Kill(); p.WaitForExit(); }
            }
        }
    }
}
