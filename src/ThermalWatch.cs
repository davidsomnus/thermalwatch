using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Globalization;
using System.Diagnostics;
using System.Runtime.InteropServices;
using LibreHardwareMonitor.Hardware;

partial class ThermalWatch : ApplicationContext
{
    readonly Computer pc = new Computer { IsCpuEnabled = true, IsGpuEnabled = true };
    readonly NotifyIcon tray = new NotifyIcon();
    readonly Timer timer = new Timer { Interval = 10000 };
    readonly ContextMenuStrip menu = new ContextMenuStrip();
    readonly string folder = Pref.Logs;
    readonly ToolStripItem cpu, gpu, status;
    const string header = "local_time,cpu_load_pct,cpu_package_c,cpu_package_w,gpu_load_pct,gpu_core_c,gpu_hotspot_c," +
                          "gpu_package_w,power_line";
    [DllImport("user32.dll")]
    static extern bool DestroyIcon(IntPtr icon);
    static string Read(IHardware h, SensorType type, string name)
    {
        if (h == null)
            return "";
        var s = h.Sensors.FirstOrDefault(x => x.SensorType == type && x.Name == name);
        if (s == null || !s.Value.HasValue)
            return "";
        float v = s.Value.Value;
        if (float.IsNaN(v) || float.IsInfinity(v) || (type == SensorType.Power && v <= 0))
            return "";
        return v.ToString("0.0", CultureInfo.InvariantCulture);
    }
    static string Show(string n, string unit)
    {
        return n == "" ? "—" : n + unit;
    }
    void Draw(string value)
    {
        using (var b = new Bitmap(32, 32)) using (var g = Graphics.FromImage(b)) using (
            var f = new Font("Segoe UI", value.Length > 2 ? 17 : 24, FontStyle.Bold,
                             GraphicsUnit.Pixel)) using (var fmt = new StringFormat {
            Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center
        })
        {
            g.Clear(Color.FromArgb(15, 35, 38));
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.DrawString(value, f, Brushes.Aquamarine, new RectangleF(-2, -1, 36, 34), fmt);
            var handle = b.GetHicon();
            var old = tray.Icon;
            try
            {
                using (var icon = Icon.FromHandle(handle)) tray.Icon = (Icon)icon.Clone();
            }
            finally
            {
                DestroyIcon(handle);
            }
            if (old != null)
                old.Dispose();
        }
    }
    int[] opt = Pref.Read(), hits = new int[2];
    DateTime nextAlert, nextTrend, lastTrend, archiveDate;
    int archiveDays;
    void Extras(DateTime now, string ct, string gt)
    {
        var temps = new[] { ct, gt };
        for (int i = 0; i < 2; i++)
        {
            double v;
            hits[i] = opt[5 + i] > 0 &&
                              double.TryParse(temps[i], NumberStyles.Float, CultureInfo.InvariantCulture, out v) &&
                              v >= opt[5 + i]
                          ? hits[i] + 1
                          : 0;
            if (hits[i] >= 3 && now >= nextAlert)
            {
                tray.ShowBalloonTip(7000, "ThermalWatch",
                                    (i == 0 ? "CPU" : "GPU") + " is at " + temps[i] +
                                        "°C. Three high readings in a row.",
                                    ToolTipIcon.Warning);
                nextAlert = now.AddMinutes(15);
            }
        }
        if (opt[7] > 0 && now >= nextTrend && lastTrend != now.Date)
        {
            nextTrend = now.AddMinutes(30);
            if (Dashboard.HotTrend(opt[7]))
            {
                tray.ShowBalloonTip(7000, "ThermalWatch",
                                    "Matched temperatures are up at least " + opt[7] +
                                        "°C for three days. Check Trends.",
                                    ToolTipIcon.Info);
                lastTrend = now.Date;
            }
        }
        if (opt[4] > 0 && (archiveDate != now.Date || archiveDays != opt[4]))
        {
            string dest = Path.Combine(folder, "Archive");
            foreach (string path in Directory.GetFiles(folder, "????-??-??.csv"))
            {
                DateTime day;
                if (DateTime.TryParseExact(Path.GetFileNameWithoutExtension(path), "yyyy-MM-dd",
                                           CultureInfo.InvariantCulture, DateTimeStyles.None, out day) &&
                    day < now.Date.AddDays(-opt[4]))
                {
                    Directory.CreateDirectory(dest);
                    string target = Path.Combine(dest, Path.GetFileName(path));
                    if (!File.Exists(target))
                        File.Move(path, target);
                }
            }
            archiveDate = now.Date;
            archiveDays = opt[4];
        }
    }
    readonly Sampling cadence = new Sampling();
    static double Number(string s)
    {
        double n;
        return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out n) ? n : double.NaN;
    }
    void Sample()
    {
        opt = Pref.Read();
        timer.Interval = 1000 * (opt[3] == 0 ? 10 : opt[3]);
        try
        {
            var c = pc.Hardware.FirstOrDefault(x => x.HardwareType == HardwareType.Cpu);
            var n = pc.Hardware.FirstOrDefault(x => x.HardwareType == HardwareType.GpuNvidia);
            if (c != null)
                c.Update();
            if (n != null)
                n.Update();
            string cl = Read(c, SensorType.Load, "CPU Total"), ct = Read(c, SensorType.Temperature, "CPU Package"),
                   cw = Read(c, SensorType.Power, "CPU Package"), gl = Read(n, SensorType.Load, "GPU Core"),
                   gt = Read(n, SensorType.Temperature, "GPU Core"),
                   hot = Read(n, SensorType.Temperature, "GPU Hot Spot"), gw = Read(n, SensorType.Power, "GPU Package");
            cpu.Text = "CPU    " + Show(ct, "°C") + "    " + Show(cl, "%") + "    " + Show(cw, " W");
            gpu.Text = "GPU    " + Show(gt, "°C") + "    " + Show(gl, "%") + "    " + Show(gw, " W");
            Draw(gt == "" ? "--" : Math.Round(double.Parse(gt, CultureInfo.InvariantCulture)).ToString());
            tray.Text =
                "GPU " + Show(gt, "°C") + "  " + Show(gl, "%") + "\nCPU " + Show(ct, "°C") + "  " + Show(cl, "%");
            var now = DateTimeOffset.Now;
            string supply = System.Windows.Forms.SystemInformation.PowerStatus.PowerLineStatus.ToString();
            int seconds = cadence.Next(now, opt[3], supply, Number(cl), Number(gl), Number(cw), Number(gw), Number(ct),
                                       Number(gt));
            timer.Interval = 1000 * seconds;
            Directory.CreateDirectory(folder);
            var file = Path.Combine(folder, now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ".csv");
            using (var stream = new FileStream(file, FileMode.Append, FileAccess.Write, FileShare.ReadWrite)) using (
                var w = new StreamWriter(stream))
            {
                if (stream.Length == 0)
                    w.WriteLine(header);
                w.WriteLine(string.Join(",", now.ToString("o"), cl, ct, cw, gl, gt, hot, gw, supply));
            }
            status.Text = "Logged " + now.ToString("HH:mm:ss") + "   ·   " + cadence.Mode + " / " + seconds + " s";
            try
            {
                string rpm = "";
                if (n != null)
                {
                    var fan = n.Sensors.FirstOrDefault(x => x.SensorType == SensorType.Fan && x.Value.HasValue);
                    if (fan != null)
                        rpm = Read(n, SensorType.Fan, fan.Name);
                }
                File.WriteAllText(Path.Combine(folder, "monitor.txt"),
                                  string.Join("|", now.ToString("o"), cadence.Mode, seconds.ToString(), rpm));
                Extras(DateTime.Now, ct, gt);
            }
            catch
            {
                status.Text += " (check alerts / archive)";
            }
        }
        catch (Exception e)
        {
            status.Text = "Retrying in " + (timer.Interval / 1000) + " s   ·   " + e.Message;
            tray.Text = "ThermalWatch - sampling or log error";
            Draw("!");
        }
    }
    void OpenDashboard(string args = "")
    {
        Process.Start(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Dashboard.exe"), args);
    }
    ThermalWatch()
    {

        menu.Items.Add("ThermalWatch   /   GPU °C");
        menu.Items.Add(new ToolStripSeparator());
        cpu = menu.Items.Add("CPU");
        gpu = menu.Items.Add("GPU");
        status = menu.Items.Add("Starting");
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Dashboard", null, delegate { OpenDashboard(); });
        menu.Items.Add("Diagnostics", null, delegate { OpenDashboard("--diagnostics"); });
        menu.Items.Add("Settings", null, delegate { OpenDashboard("--settings"); });
        menu.Items.Add("Open logs", null, delegate { Process.Start("explorer.exe", "\"" + folder + "\""); });
        menu.Items.Add("Exit", null, delegate { ExitThread(); });
        tray.ContextMenuStrip = menu;
        tray.MouseClick += (s, e) =>
        {
            if (e.Button == MouseButtons.Left && opt[2] == 0)
                OpenDashboard();
        };
        tray.MouseDoubleClick += (s, e) =>
        {
            if (e.Button == MouseButtons.Left && opt[2] == 1)
                OpenDashboard();
        };
        timer.Tick += delegate
        {
            Sample();
        };
    }
    void StartMonitoring()
    {
        pc.Open();
        Sample();
        tray.Visible = true;
        timer.Start();
        if (opt[1] == 0)
            OpenDashboard();
    }
    protected override void ExitThreadCore()
    {
        timer.Dispose();
        tray.Visible = false;
        if (tray.Icon != null)
            tray.Icon.Dispose();
        tray.Dispose();
        menu.Dispose();
        pc.Close();
        base.ExitThreadCore();
    }
    [STAThread]
    static void Main()
    {
        bool first;
        using (var mutex = new System.Threading.Mutex(true, "Local\\ThermalWatch_Blade15", out first))
        {
            if (!first)
            {
                MessageBox.Show("ThermalWatch is already in your system tray.");
                return;
            }
            Application.EnableVisualStyles();
            try
            {
                var monitor = new ThermalWatch();
                monitor.StartMonitoring();
                Application.Run(monitor);
            }
            catch (Exception e)
            {
                MessageBox.Show(e.Message, "ThermalWatch");
            }
        }
    }
}
