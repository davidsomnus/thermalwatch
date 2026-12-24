using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

partial class Dashboard
{
    static int passed;
    static void Check(bool ok, string name)
    {
        if (!ok)
            throw new Exception(name);
        Console.WriteLine("PASS " + name);
        passed++;
    }
    static Row Sample(int seconds)
    {
        return new Row { t = new DateTime(2026, 1, 1).AddSeconds(seconds), line = "Online",
                         v = new float[] { 20, 60, 22, 32, 50, 60, 21 } };
    }
    static List<Row> Series(int count, int interval)
    {
        return Enumerable.Range(0, count).Select(i => Sample(i * interval)).ToList();
    }
    static void Render(Dashboard d)
    {
        using (var b = new Bitmap(d.Width, d.Height)) d.DrawToBitmap(b, new Rectangle(Point.Empty, d.Size));
    }
    [STAThread]
    static int Test()
    {
        try
        {
            Application.EnableVisualStyles();
            Pref.Home = Path.Combine(Path.GetTempPath(), "ThermalWatch-test-" + Guid.NewGuid());
            Pref.Logs = Path.Combine(Pref.Home, "Logs");
            Pref.FileName = Path.Combine(Pref.Home, "Settings.txt");
            Directory.CreateDirectory(Pref.Logs);
            Check(Pref.Read()[3] == 0, "adaptive default");
            var opt = Pref.Read();
            opt[3] = 5;
            Pref.Save(opt);
            Check(Pref.Read()[3] == 5, "settings round trip");
            File.WriteAllText(Pref.FileName, "broken");
            Check(Pref.Read()[3] == 0, "invalid preferences");
            Check(Median(new float[] { 8, 1, 4, 6 }) == 5, "even median");
            Check(Median(new float[] { 8, 1, 4 }) == 4, "odd median");
            foreach (int interval in new[] { 5, 10, 15 })
                Check(Windows(Series(300 / interval + 1, interval)).Count() == 1, "interval " + interval);
            Check(!Windows(Series(29, 10)).Any(), "short series");
            Check(!Windows(Series(18, 18)).Any(), "too few samples");
            var bad = Series(30, 10);
            bad[10].line = "Offline";
            Check(!Windows(bad).Any(), "mixed power sources");
            bad[10].line = "Unknown";
            Check(!Windows(bad).Any(), "unknown power");
            bad = Series(30, 10);
            bad.RemoveAt(10);
            Check(!Windows(bad).Any(), "gap");
            bad = Series(30, 10);
            bad[10].t = bad[9].t;
            Check(!Windows(bad).Any(), "duplicate time");
            bad = Series(30, 10);
            bad[10].v[1] = float.NaN;
            Check(!Windows(bad).Any(), "missing temperature");
            bad[10].v[1] = float.PositiveInfinity;
            Check(!Windows(bad).Any(), "infinite reading");
            bad = Series(30, 10);
            foreach (var a in bad.Take(15))
                a.v[2] = 90;
            Check(!Windows(bad).Any(), "unsteady workload");
            foreach (int col in new[] { 0, 3, 2, 6 })
            {
                var a = Sample(0);
                a.v[col] += col == 2 ? 3 : col == 6 ? 5 : 10;
                Check(Distance(a, Sample(0)) == 1, "inclusive boundary " + col);
                a.v[col] += 1;
                Check(Distance(a, Sample(0)) == 99, "outside boundary " + col);
            }
            var clock = new Sampling();
            var t = DateTimeOffset.Now;
            Check(clock.Next(t, 0, "Online", 12, 20, 20, 25, 60, 55) == 10, "normal cadence");
            Check(clock.Next(t.AddSeconds(10), 0, "Online", 80, 20, 45, 25, 80, 55) == 1, "load burst");
            Check(clock.Next(t.AddSeconds(40), 0, "Online", 80, 20, 45, 25, 80, 55) == 5, "sustained load");
            Check(clock.Next(t.AddSeconds(56), 0, "Online", 5, 5, 10, 5, 60, 50) == 1 && clock.Mode == "Cooldown",
                  "cooldown burst");
            Check(clock.Next(t.AddSeconds(100), 0, "Offline", 4, 3, 7, 5, 50, 45) == 30, "battery idle after resume");
            Check(clock.Next(t.AddSeconds(130), 0, "Offline", 4, 3, 7, 5, 95, 45) == 5, "thermal override");
            Check(clock.Next(t.AddSeconds(135), 15, "Online", 80, 90, 90, 90, 90, 90) == 15, "manual cadence");
            Check(clock.Next(t.AddSeconds(150), 0, "Offline", 5, 4, 8, 6, 40, 40) == 1, "edge after fixed");
            Check(clock.Next(t.AddSeconds(151), 0, "Online", 80, 4, 50, 6, 60, 40) == 1 && clock.Mode == "Load change",
                  "reverse in burst");
            var idle = Series(11, 30);
            foreach (var a in idle)
                a.line = "Offline";
            Check(Windows(idle).Count() == 1, "30 s idle windows");
            var mixed = Series(100, 1).Concat(Enumerable.Range(0, 21).Select(i => Sample(100 + i * 10))).ToList();
            foreach (var a in mixed.Take(100))
                a.v[1] = 90;
            Check(Math.Abs(Windows(mixed).Single().v[1] - (60 + 30 * 99.5 / 290)) < 0.1,
                  "time weighted mixed sampling");
            Check(Math.Abs(TimeAverage(mixed, 1) - 70) < 0.1, "time weighted live view");
            var drop = Series(32, 1);
            drop[0].v[2] = 60;
            drop[1].v[1] = 75;
            Check(Recovery(drop).StartsWith("CPU  -15"), "observe cooling after a power drop");
            drop[5].v[2] = 61;
            Check(Recovery(drop) == "Waiting for a drop", "ignore interrupted recovery");
            var days = Enumerable.Range(0, 3)
                           .Select(i => new Row { t = DateTime.Today.AddDays(i - 2), v = new float[] { 6, 6, 1 } })
                           .ToList();
            Check(Advice(days, DateTime.Today) == "Airflow", "both chips");
            foreach (var a in days)
                a.v[1] = 1;
            Check(Advice(days, DateTime.Today) == "CPU", "cpu only");
            foreach (var a in days)
                a.v = new float[] { 0, 6, 1 };
            Check(Advice(days, DateTime.Today) == "GPU", "gpu only");
            foreach (var a in days)
                a.v = new float[] { 0, 1, 6 };
            Check(Advice(days, DateTime.Today) == "Hotspot", "contact check");
            foreach (var a in days)
                a.v[2] = float.NaN;
            Check(Advice(days, DateTime.Today) == "Observe", "unknown hotspot");
            Check(Advice(days, DateTime.Today.AddDays(2)) == "Learning", "stale matches");
            days.RemoveAt(1);
            Check(Advice(days, DateTime.Today) == "Learning", "short history");
            using (var d = new Dashboard())
            {
                Render(d);
                var rows = Series(60 * 30, 10);
                for (int i = 1440; i < rows.Count; i++)
                {
                    int day = 1 + (i - 1440) / 90;
                    rows[i].t = rows[i].t.AddDays(day);
                    rows[i].v[1] += day * 2;
                    rows[i].v[4] += day;
                }
                d.Analyze(Windows(rows));
                Check(d.daily.Count == 4 && d.daily.Last().v[0] == 8 && d.daily.Last().v[1] == 4,
                      "known four-day degradation");
                Check(d.daily.Last().v[2] == -4, "matched hotspot gap");
                Check(float.IsNaN(ValidMedian(new float[] { 1, 2, float.NaN })), "insufficient hotspot readings");
                d.trends = true;
                d.since = rows[0].t;
                Render(d);
                d.Analyze(Windows(rows.Take(1500)));
                Check(d.daily.Count == 0, "daily minimum");
                foreach (var a in rows.Skip(1440))
                    a.line = "Offline";
                d.Analyze(Windows(rows));
                Check(d.matches.Count == 0, "battery mismatch");
                d.Analyze(Windows(rows.Skip(1440)));
                Check(d.baseline.Count == 12 && d.matches.Count == 0, "new baseline");
                var file = Path.Combine(Pref.Logs, "2026-01-01.csv");
                File.WriteAllLines(file, new[] { "header", "bad line" }.Concat(rows.Take(90).Select(
                                             a => a.t.ToString("o") + ",20,60,22,32,50,60,21,Online")));
                d.ReloadTrend();
                Check(d.baseline.Count == 3, "read CSV and ignore broken lines");
                File.WriteAllText(d.marks, rows[30].t.ToString("o"));
                d.ReloadTrend();
                Check(d.baseline.Count == 2, "cleaning timestamp");
                Render(d);
                d.trends = false;
                d.LoadRows();
                for (d.metric = 0; d.metric < 3; d.metric++)
                    Render(d);
                Action<int, int> click = (x, y) =>
                    d.OnMouseClick(new MouseEventArgs(MouseButtons.Left, 1, (int)(x * d.sx), (int)(y * d.sy), 0));
                click(207, 309);
                Check(d.metric == 1, "switch load chart");
                click(740, 309);
                Check(d.range == 0, "select time range");
                click(784, 309);
                Check(d.range == 1, "hour view");
                d.OnMouseMove(new MouseEventArgs(MouseButtons.None, 0, (int)(500 * d.sx), (int)(430 * d.sy), 0));
                Check(d.hover >= 0, "hover finds sample");
                Render(d);
                click(409, 44);
                Check(d.trends, "open trends");
                click(329, 44);
                Check(!d.trends, "return live");
                click(538, 46);
                Check(d.diagnostics && !d.trends, "open diagnostics");
                Render(d);
                File.WriteAllText(Path.Combine(Pref.Logs, "monitor.txt"),
                                  DateTimeOffset.Now.ToString("o") + "|Normal|10|");
                d.ReadStatus();
                Check(d.rpm == "Unavailable", "missing RPM stays unknown");
                File.WriteAllText(Path.Combine(Pref.Logs, "monitor.txt"),
                                  DateTimeOffset.Now.ToString("o") + "|Normal|10|1380");
                d.ReadStatus();
                Check(d.rpm == "1380 rpm", "reported RPM");
                click(329, 44);
                Check(!d.diagnostics, "leave diagnostics");
                opt[3] = 10;
                Pref.Save(opt);
                d.settings = true;
                d.opts = Pref.Read();
                click(946, 334);
                Check(Pref.Read()[3] == 15, "increase interval");
                click(777, 334);
                Check(Pref.Read()[3] == 10, "decrease interval");
                click(900, 198);
                Check(Pref.Read()[1] == 0, "toggle tray launch");
                Render(d);
                var archive = Directory.CreateDirectory(Path.Combine(Pref.Logs, "Archive"));
                File.Move(file, Path.Combine(archive.FullName, Path.GetFileName(file)));
                d.ReloadTrend();
                Check(d.baseline.Count == 2, "archived history");
                d.SaveService("Fan replacement", new DateTimeOffset(rows[60].t));
                d.DiagnosticsTab();
                Check(d.service == "Fan replacement" && d.baseline.Count == 1 && d.cleanCount == 2,
                      "service preserves history and changes baseline");
                Check(File.ReadAllLines(Path.Combine(archive.FullName, Path.GetFileName(file))).Length == 92,
                      "service leaves raw samples intact");
                d.data = Series(20, 10);
                foreach (var signal in new[] { new float[] { 5, 5, 0 }, new float[] { 0, 5, 0 },
                                               new float[] { 5, 0, 0 }, new float[] { 0, 0, 6 },
                                               new float[] { 0, 0, 0 } })
                {
                    d.daily = Enumerable.Range(0, 3)
                                  .Select(i => new Row { t = DateTime.Today.AddDays(i - 2), v = signal })
                                  .ToList();
                    Render(d);
                }
                d.issue = "unreadable";
                Render(d);
                d.issue = "";
                d.data.Clear();
                Render(d);
            }
            Check(ThermalWatch.SensorFreeCheck(), "sensor-free tray logging and archive");
            Console.WriteLine(passed + " checks passed");
            return 0;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine(e);
            return 1;
        }
    }
    public static int RunSuite()
    {
        return Test();
    }
}
class Runner
{
    [STAThread]
    static int Main()
    {
        return Dashboard.RunSuite();
    }
}

partial class ThermalWatch
{
    public static bool SensorFreeCheck()
    {
        var values = Pref.Read();
        values[4] = 90;
        Pref.Save(values);
        var old = Path.Combine(Pref.Logs, "2001-01-01.csv");
        File.WriteAllText(old, "old");
        using (var app = new ThermalWatch())
        {
            try
            {
                app.Sample();
                app.Sample();
                var file = Directory.GetFiles(Pref.Logs, "*.csv").Single();
                var lines = File.ReadAllLines(file);
                return lines.Length == 3 && lines[0] == header && lines[1].Split(',')[2] == "" &&
                       File.Exists(Path.Combine(Pref.Logs, "Archive", "2001-01-01.csv"));
            }
            finally
            {
                app.ExitThread();
            }
        }
    }
}
