using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Windows.Forms;
using System.Drawing;

static class Pref
{
    public static string Home = Path.Combine(
        Environment.GetFolderPath(File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "DesktopData.flag"))
                                      ? Environment.SpecialFolder.DesktopDirectory
                                      : Environment.SpecialFolder.LocalApplicationData),
        "ThermalWatch");
    public static string Logs = Path.Combine(Home, "Logs");
    public static string FileName = Path.Combine(Home, "Settings.txt");
    public static int[][] choices = { new[] { 0, 1 },
                                      new[] { 0, 1 },
                                      new[] { 0, 1 },
                                      new[] { 0, 5, 10, 15 },
                                      new[] { 0, 90, 180, 365 },
                                      new[] { 0, 85, 90, 95, 100 },
                                      new[] { 0, 75, 80, 85, 90 },
                                      new[] { 0, 3, 5, 8, 10 } };
    public static int[] Read()
    {
        var a = new[] { 0, 1, 1, 0, 0, 0, 0, 0 };
        try
        {
            var lines = File.ReadAllLines(FileName);
            for (int i = 1; i < a.Length; i++)
            {
                int v;
                if (int.TryParse(lines[i - 1].Split('=')[1], out v) && choices[i].Contains(v))
                    a[i] = v;
            }
        }
        catch
        {
        }
        return a;
    }
    public static void Save(int[] a)
    {
        var keys = new[] { "TrayOnly", "DoubleClick", "Seconds", "ArchiveDays", "CpuLimit", "GpuLimit", "TrendLimit" };
        Directory.CreateDirectory(Home);
        File.WriteAllLines(FileName, keys.Select((s, i) => s + "=" + a[i + 1]));
    }
    public static int Startup()
    {
        try
        {
            dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
            service.Connect();
            return service.GetFolder("\\").GetTask("ThermalWatch").Enabled ? 1 : 0;
        }
        catch
        {
            return -1;
        }
    }
}
partial class Dashboard
{
    bool settings;
    int[] opts = Pref.Read();
    string[] labels = { "Start with Windows",    "Start minimized to tray", "Double-click to open dashboard",
                        "Logging interval",      "Archive older logs",      "CPU temperature alert",
                        "GPU temperature alert", "Cooling trend alert" };
    string[] notes = { "Runs when you sign in, including on battery",
                       "Off opens the dashboard at launch",
                       "Off opens it with one click",
                       "Adaptive tracks load changes at 1–30 s. Use + or − for fixed timing.",
                       "Keeps older CSVs in Logs / Archive for trend analysis",
                       "Three consecutive readings at or above this value",
                       "Three consecutive readings at or above this value",
                       "Three consecutive days above the clean baseline" };
    void SettingsTab()
    {
        diagnostics = false;
        settings = true;
        trends = false;
        opts = Pref.Read();
        opts[0] = Pref.Startup();
        Invalidate();
    }
    void PaintSettings()
    {
        Box(30, 94, 980, 550, panel);
        for (int i = 0; i < 8; i++)
        {
            int y = 130 + i * 68;
            if (i > 0)
                L(54, y - 34, 982, y - 34, grid);
            T(labels[i], 56, y - 10, 16, ink, true);
            T(notes[i], 56, y + 12, 14, muted);
            if (i < 3)
            {
                if (opts[i] < 0)
                {
                    T("Check task", 953, y, 14, muted, false, 2);
                    continue;
                }
                bool on = opts[i] == 1;
                T(on ? "On" : "Off", 888, y, 15, on ? mint : muted, true, 2);
                Box(904, y - 14, 56, 28, on ? mint : grid, 14);
                Box(on ? 935 : 907, y - 11, 22, 22, on ? bg : ink, 11);
            }
            else
            {
                Box(759, y - 17, 36, 34, grid, 8);
                Box(928, y - 17, 36, 34, grid, 8);
                T("−", 777, y, 20, ink, true, 1);
                T("+", 946, y, 20, ink, true, 1);
                T(opts[i] == 0 ? (i == 3 ? "Adaptive" : "Off")
                               : (i == 7 ? "+" : "") + opts[i] +
                                     (i == 3   ? " sec"
                                      : i == 4 ? " days"
                                               : "°C"),
                  861, y, 16, mint, true, 1);
            }
        }
        T("Changes save automatically. Windows may ask for approval when you change startup.", 35, 676, 14, muted);
    }
    void Change(float x, float y)
    {
        int i = (int)((y - 96) / 68);
        if (i < 0 || i > 7 || Math.Abs(y - 130 - i * 68) > 22 || x > 969)
            return;
        try
        {
            if (i == 0 && x >= 855)
            {
                var info = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "schtasks.exe"),
                                                "/Change /TN ThermalWatch " + (opts[0] == 1 ? "/Disable" : "/Enable")) {
                    Verb = "runas", UseShellExecute = true, WindowStyle = ProcessWindowStyle.Hidden
                };
                using (var p = Process.Start(info))
                {
                    p.WaitForExit();
                    if (p.ExitCode != 0)
                        throw new Exception("Windows could not change the ThermalWatch task.");
                }
                opts[0] = Pref.Startup();
            }
            else if (i > 0)
            {
                if (i < 3 && x >= 855)
                    opts[i] = 1 - opts[i];
                else if (i >= 3 && ((x >= 754 && x <= 800) || x >= 923))
                {
                    var choices = Pref.choices[i];
                    int idx = Array.IndexOf(choices, opts[i]) + (x < 810 ? -1 : 1);
                    opts[i] = choices[Math.Max(0, Math.Min(choices.Length - 1, idx))];
                }
                else
                    return;
                Pref.Save(opts);
            }
        }
        catch (Exception e)
        {
            MessageBox.Show(this, e.Message, "Settings");
            SettingsTab();
        }
        Invalidate();
    }
    public static bool HotTrend(int limit)
    {
        using (var d = new Dashboard())
        {
            d.ReloadTrend();
            if (d.issue != "" || d.daily.Count < 3)
                return false;
            var days = d.daily.Skip(d.daily.Count - 3).ToArray();
            return days[2].t == DateTime.Today && days[0].t == DateTime.Today.AddDays(-2) &&
                   new[] { 0, 1 }.Any(i => days.All(a => a.v[i] >= limit));
        }
    }
}
