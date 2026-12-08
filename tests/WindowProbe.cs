using System;
using System.IO;
using System.Windows.Forms;

// A disposable window which records WM_CLOSE and keeps running to verify one-shot behavior.
class WindowProbe : Form
{
    readonly string log;
    WindowProbe(string logPath)
    {
        log = logPath;
        Text = "App Rest validation (no user documents)";
        Width = 420; Height = 120;
        // Shell launchers may request SW_HIDE. This probe needs a visible normal window.
        var showTimer = new Timer { Interval = 500 };
        showTimer.Tick += delegate { Show(); WindowState = FormWindowState.Normal; showTimer.Dispose(); };
        showTimer.Start();
        FormClosing += delegate(object sender, FormClosingEventArgs e) { e.Cancel = true; };
    }
    protected override void WndProc(ref Message message)
    {
        if (message.Msg == 0x0010)
            File.AppendAllText(log, "WM_CLOSE " + DateTime.Now.ToString("s") + Environment.NewLine);
        base.WndProc(ref message);
    }
    [STAThread] static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.Run(new WindowProbe(args[0]));
    }
}
