using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Diagnostics;
partial class Dashboard : Form
{
    class Row
    {
        public DateTime t;
        public float[] v;
        public string line;
    }
    List<Row> data = new List<Row>();
    string dir = Pref.Logs;
    int range = 0, metric = 0, hover = -1;
    int[] minutes = { 15, 60, 360, 1440, 10080 };
    string[] periods = { "15m", "1h", "6h", "24h", "7d" }, names = { "Temperature", "Load", "Power" },
             units = { "°C", "%", " W" };
    int[,] cols = { { 1, 4 }, { 0, 3 }, { 2, 6 } };
    Timer tick = new Timer { Interval = 5000 };
    string error = "";
    const string mint = "#60E6BD", blue = "#86B6FF", ink = "#EFF4FC", muted = "#A0AEC2", panel = "#19232F",
                 grid = "#2B3949", bg = "#101720";
    static Color C(string s)
    {
        return ColorTranslator.FromHtml(s);
    }
    Graphics g;
    float sx, sy;
    DateTime start, end;
    void LoadRows()
    {
        var rows = new List<Row>();
        if (!Directory.Exists(dir))
        {
            data.Clear();
            return;
        }
        error = "";
        try
        {
            var cutoff = DateTime.Now.AddMinutes(-minutes[range]);
            foreach (var f in Directory.GetFiles(dir, "????-??-??.csv").OrderByDescending(x => x))
            {
                if (rows.Count > 0 &&
                    String.CompareOrdinal(Path.GetFileNameWithoutExtension(f),
                                          cutoff.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)) < 0)
                    break;
                using (var r = new StreamReader(new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)))
                {
                    r.ReadLine();
                    string line;
                    while ((line = r.ReadLine()) != null)
                    {
                        var a = line.Split(',');
                        DateTimeOffset t;
                        if (a.Length != 9 ||
                            !DateTimeOffset.TryParse(a[0], CultureInfo.InvariantCulture, DateTimeStyles.None, out t))
                            continue;
                        var v = new float[7];
                        for (int i = 0; i < 7; i++)
                            if (!float.TryParse(a[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out v[i]))
                                v[i] = float.NaN;
                        rows.Add(new Row { t = t.LocalDateTime, v = v, line = a[8] });
                    }
                }
            }
            rows.Sort((a, b) => a.t.CompareTo(b.t));
            if (rows.Count > 0)
            {
                end = rows.Last().t;
                start = end.AddMinutes(-minutes[range]);
                data = rows.Where(x => x.t >= start).ToList();
                if (data.Count > 1 && data[0].t < end && data[0].t > start.AddSeconds(25))
                    start = data[0].t;
            }
            else
                data = rows;
        }
        catch (IOException)
        {
            error = "Waiting for log file";
        }
        catch (UnauthorizedAccessException)
        {
            error = "Log access denied";
        }
        hover = -1;
        Invalidate();
    }
    void Box(float x, float y, float w, float h, string color, int radius = 12)
    {
        using (var p = new GraphicsPath()) using (var b = new SolidBrush(C(color)))
        {
            int d = radius * 2;
            p.AddArc(x, y, d, d, 180, 90);
            p.AddArc(x + w - d, y, d, d, 270, 90);
            p.AddArc(x + w - d, y + h - d, d, d, 0, 90);
            p.AddArc(x, y + h - d, d, d, 90, 90);
            p.CloseFigure();
            g.FillPath(b, p);
        }
    }
    void T(string text, float x, float y, float size, string color = ink, bool bold = false, int align = 0)
    {
        using (var f = new Font(
                   "Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular,
                   GraphicsUnit.Pixel)) using (var b = new SolidBrush(C(color))) using (var sf = new StringFormat {
            Alignment = (StringAlignment)align, LineAlignment = StringAlignment.Center
        }) g.DrawString(text, f, b, new PointF(x, y), sf);
    }
    void L(float x, float y, float x2, float y2, string color, float width = 1)
    {
        using (var p = new Pen(C(color), width)) g.DrawLine(p, x, y, x2, y2);
    }
    string V(float n, string unit)
    {
        return float.IsNaN(n) ? "—" : n.ToString("0.#") + unit;
    }
    float X(Row r)
    {
        return 96 + 894 * (float)((r.t - start).TotalSeconds / (end - start).TotalSeconds);
    }
    void Card(int id, Row r)
    {
        int x = 30 + id * 500;
        string color = id == 0 ? mint : blue;
        Box(x, 94, 480, 156, panel);
        Box(x + 21, 116, 10, 10, color, 5);
        T(id == 0 ? "CPU    /    Package" : "GPU    /    NVIDIA", x + 40, 121, 15, ink, true);
        T(V(r.v[cols[0, id]], "°C"), x + 18, 172, 40, color, true);
        T("LOAD", x + 216, 153, 12, muted, true);
        T("POWER", x + 346, 153, 12, muted, true);
        T(V(r.v[cols[1, id]], "%"), x + 215, 181, 21, ink, true);
        T(V(r.v[cols[2, id]], " W"), x + 345, 181, 21, ink, true);
        var temp = data.Select(a => a.v[cols[0, id]]).Where(n => !float.IsNaN(n)).ToArray();
        T("Avg  " + V(TimeAverage(data, cols[0, id]), "°C") + "      Peak  " +
              V(temp.DefaultIfEmpty(float.NaN).Max(), "°C") + (id == 1 ? "      Hotspot  " + V(r.v[5], "°C") : ""),
          x + 21, 224, 14, muted);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        g = e.Graphics;
        sx = ClientSize.Width / 1040f;
        sy = ClientSize.Height / 710f;
        g.ScaleTransform(sx, sy);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        Box(30, 25, 42, 42, mint, 11);
        g.DrawLines(Pens.Black, new Point[] { new Point(36, 47), new Point(43, 47), new Point(48, 35),
                                              new Point(54, 56), new Point(59, 44), new Point(66, 44) });
        T("ThermalWatch", 84, 44, 25, ink, true);
        Box(284, 26, 82, 40, trends || settings || diagnostics ? panel : mint, 9);
        T("Live", 325, 46, 15, trends || settings || diagnostics ? ink : bg, true, 1);
        Box(372, 26, 92, 40, trends ? mint : panel, 9);
        T("Trends", 418, 46, 15, trends ? bg : ink, true, 1);
        Box(472, 26, 132, 40, diagnostics ? mint : panel, 9);
        T("Diagnostics", 538, 46, 15, diagnostics ? bg : ink, true, 1);
        Box(612, 26, 96, 40, settings ? mint : panel, 9);
        T("Settings", 660, 46, 15, settings ? bg : ink, true, 1);
        if (settings)
        {
            PaintSettings();
            return;
        }
        Row r = data.LastOrDefault();
        bool live = r != null && (DateTime.Now - r.t).TotalSeconds < 32 && error == "";
        Box(716, 26, 154, 40, grid, 9);
        T("Just cleaned", 793, 46, 15, mint, true, 1);

        Box(885, 26, 125, 40, grid, 9);
        T("Open logs  ↗", 947, 46, 15, ink, true, 1);
        if (diagnostics)
        {
            PaintDiagnostics(r);
            return;
        }
        if (trends)
        {
            PaintTrend();
            return;
        }
        if (r == null)
        {
            T("Start ThermalWatch to record sensor readings.", 520, 340, 19, muted, false, 1);
            return;
        }
        Card(0, r);
        Card(1, r);
        Box(30, 270, 980, 389, panel);
        for (int i = 0; i < 3; i++)
        {
            int x = 52 + (i == 0 ? 0 : i == 1 ? 144 : 226), w = i == 0 ? 140 : 78;
            if (metric == i)
                Box(x, 290, w, 36, grid, 8);
            T(names[i], x + w / 2, 308, 15, i == metric ? ink : muted, true, 1);
        }
        for (int i = 0; i < 5; i++)
        {
            int x = 694 + i * 59;
            if (range == i)
                Box(x, 290, 56, 36, mint, 8);
            T(periods[i], x + 28, 308, 14, range == i ? bg : muted, true, 1);
        }
        var values = data.SelectMany(a => new[] { a.v[cols[metric, 0]], a.v[cols[metric, 1]] })
                         .Where(n => !float.IsNaN(n))
                         .ToArray();
        float lo = metric == 0 ? (float)Math.Floor(values.DefaultIfEmpty(10).Min() / 10) * 10 - 10 : 0;
        float hi =
            metric == 1
                ? 100
                : lo + Math.Max(20, (float)Math.Ceiling((values.DefaultIfEmpty(lo + 20).Max() - lo + 2) / 20) * 20);
        for (int i = 0; i <= 4; i++)
        {
            int y = 560 - i * 50;
            L(96, y, 990, y, grid);
            T(V(lo + (hi - lo) * i / 4, units[metric]), 84, y, 13, muted, false, 2);
        }
        for (int i = 0; i <= 5; i++)
        {
            var time = start.AddSeconds((end - start).TotalSeconds * i / 5);
            T(time.ToString((end - start).TotalHours >= 22   ? "dd MMM HH:mm"
                            : (end - start).TotalMinutes < 8 ? "HH:mm:ss"
                                                             : "HH:mm"),
              96 + 894 * i / 5, 585, 13, muted, false,
              i == 0   ? 0
              : i == 5 ? 2
                       : 1);
        }
        for (int j = 0; j < 2; j++)
        {
            string color = j == 0 ? mint : blue;
            using (var pen = new Pen(C(color), 2.4f)) using (var brush = new SolidBrush(C(color)))
            {
                PointF prev = PointF.Empty;
                DateTime last = DateTime.MinValue;
                foreach (var a in data)
                {
                    float v = a.v[cols[metric, j]];
                    if (float.IsNaN(v))
                    {
                        prev = PointF.Empty;
                        continue;
                    }
                    var p = new PointF(X(a), 560 - 200 * (v - lo) / (hi - lo));
                    if (!prev.IsEmpty && (a.t - last).TotalSeconds < 35)
                        g.DrawLine(pen, prev, p);
                    else
                        g.FillEllipse(brush, p.X - 2, p.Y - 2, 4, 4);
                    prev = p;
                    last = a.t;
                }
                if (!prev.IsEmpty)
                    g.FillEllipse(brush, prev.X - 4, prev.Y - 4, 8, 8);
            }
        }
        if (hover >= 0 && hover < data.Count)
        {
            r = data[hover];
            L(X(r), 354, X(r), 563, muted);
        }
        T("●  CPU   " + V(r.v[cols[metric, 0]], units[metric]), 55, 625, 16, mint, true);
        T("●  GPU   " + V(r.v[cols[metric, 1]], units[metric]), 234, 625, 16, blue, true);
        T((hover < 0 ? "Latest   " : "") + r.t.ToString("dd MMM  HH:mm:ss"), 985, 625, 15, ink, false, 2);
        T(data.Count.ToString("N0") + " samples    /    " + start.ToString("dd MMM HH:mm:ss") + " – " +
              end.ToString("dd MMM HH:mm:ss"),
          30, 683, 14, muted);
        T(error != "" ? error : (live ? "●   Live   " : "Last sample   ") + r.t.ToString("HH:mm:ss"), 1010, 683, 14,
          muted, false, 2);
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        float x = e.X / sx, y = e.Y / sy;
        int h = -1;
        if (y >= 26 && y <= 66 && ((x >= 284 && x <= 870) || x >= 885))
        {
            Cursor = Cursors.Hand;
            return;
        }
        if (settings)
        {
            Cursor = x >= 754 && x <= 970 && y >= 108 && y <= 628 ? Cursors.Hand : Cursors.Default;
            return;
        }
        if (trends || diagnostics)
        {
            Cursor = Cursors.Default;
            return;
        }
        if (x >= 92 && x <= 995 && y >= 350 && y <= 570 && data.Count > 0)
        {
            int l = 0, u = data.Count - 1;
            while (l < u)
            {
                int m = (l + u) / 2;
                if (X(data[m]) < x)
                    l = m + 1;
                else
                    u = m;
            }
            h = l;
            if (l > 0 && x - X(data[l - 1]) < X(data[l]) - x)
                h--;
        }
        Cursor = h >= 0                                                                              ? Cursors.Cross
                 : (y >= 290 && y <= 326 && (x < 360 || x >= 694) || y >= 26 && y <= 66 && x >= 885) ? Cursors.Hand
                                                                                                     : Cursors.Default;
        if (h != hover)
        {
            hover = h;
            Invalidate();
        }
    }
    protected override void OnMouseClick(MouseEventArgs e)
    {
        float x = e.X / sx, y = e.Y / sy;
        if (diagnostics && y > 90)
        {
            if (e.Button == MouseButtons.Left && x >= 756 && x <= 981 && y >= 593 && y <= 639)
                ServiceMenu();
            return;
        }
        if (settings && y > 90)
        {
            if (e.Button == MouseButtons.Left)
                Change(x, y);
            return;
        }
        if (y >= 26 && y <= 66 && x >= 885 && x <= 1010 && Directory.Exists(dir))
            Process.Start("explorer.exe", "\"" + dir + "\"");
        if (y >= 26 && y <= 66 && e.Button == MouseButtons.Left)
        {
            if (x >= 612 && x <= 708)
            {
                SettingsTab();
                return;
            }
            if (x >= 716 && x <= 870)
            {
                MarkClean();
                return;
            }
            if (x >= 284 && x <= 464)
                diagnostics = false;
            if (x >= 284 && x <= 604)
                settings = false;
            if (x >= 284 && x <= 366)
            {
                trends = false;
                Invalidate();
            }
            if (x >= 372 && x <= 464)
            {
                trends = true;
                ReloadTrend();
            }
            if (x >= 472 && x <= 604)
            {
                DiagnosticsTab();
                return;
            }
        }
        if (trends)
            return;
        if (y < 290 || y > 326)
            return;
        if (x >= 52 && x <= 356)
        {
            metric = x < 194 ? 0 : x < 276 ? 1 : 2;
            Invalidate();
        }
        if (x >= 694 && x < 989)
        {
            range = (int)(x - 694) / 59;
            LoadRows();
        }
    }
    Dashboard()
    {
        Text = "ThermalWatch";
        BackColor = C(bg);
        DoubleBuffered = true;
        ResizeRedraw = true;
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(780, 550);
        var area = Screen.PrimaryScreen.WorkingArea;
        float scale = Math.Min(1f, Math.Min((area.Width - 30) / 1040f, (area.Height - 70) / 710f));
        ClientSize = new Size((int)(1040 * scale), (int)(710 * scale));
        LoadRows();
        tick.Tick += delegate
        {
            LoadRows();
            if ((trends || diagnostics) && DateTime.Now >= refresh)
                ReloadTrend();
            if (diagnostics)
                ReadStatus();
            var pt = PointToClient(Cursor.Position);
            OnMouseMove(new MouseEventArgs(MouseButtons.None, 0, pt.X, pt.Y, 0));
        };
        tick.Start();
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing)
            tick.Dispose();
        base.Dispose(disposing);
    }
    [STAThread]
    static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        using (var d = new Dashboard())
        {
            if (args.Contains("--diagnostics"))
                d.DiagnosticsTab();
            if (args.Contains("--settings"))
                d.SettingsTab();
            if (args.Contains("--trends"))
            {
                d.trends = true;
                d.ReloadTrend();
            }
            Application.Run(d);
        }
    }
}
