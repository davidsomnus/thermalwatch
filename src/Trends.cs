using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Collections.Generic;
using System.Globalization;
using System.Windows.Forms;

partial class Dashboard
{
    bool trends;
    const int Target = 48;
    string marks
    {
        get {
            return Path.Combine(dir, "cleanings.txt");
        }
    }
    DateTime since, refresh;
    List<Row> baseline = new List<Row>(), daily = new List<Row>(), matches = new List<Row>();
    int total, cleanCount;
    string issue = "";
    string[] Files()
    {
        if (!Directory.Exists(dir))
            return new string[0];
        var archive = Path.Combine(dir, "Archive");
        return Directory.GetFiles(dir, "????-??-??.csv")
            .Concat(Directory.Exists(archive) ? Directory.GetFiles(archive, "????-??-??.csv") : new string[0])
            .OrderBy(x => Path.GetFileName(x))
            .ToArray();
    }
    IEnumerable<Row> ReadAll(string only = null)
    {
        foreach (var f in only == null ? Files() : new[] { only })
        {
            if (String.CompareOrdinal(Path.GetFileNameWithoutExtension(f),
                                      since.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)) < 0)
                continue;
            using (var reader =
                       new StreamReader(new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    var a = line.Split(',');
                    DateTimeOffset t;
                    if (a.Length != 9 ||
                        !DateTimeOffset.TryParse(a[0], CultureInfo.InvariantCulture, DateTimeStyles.None, out t) ||
                        t.LocalDateTime < since)
                        continue;
                    var v = new float[7];
                    for (int i = 0; i < 7; i++)
                        if (!float.TryParse(a[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out v[i]))
                            v[i] = float.NaN;
                    yield return new Row { t = t.LocalDateTime, v = v, line = a[8] };
                }
            }
        }
    }
    // Reuse completed days so long histories do not require parsing all raw readings every refresh.
    Dictionary<string, Tuple<DateTime, List<Row>>> cache = new Dictionary<string, Tuple<DateTime, List<Row>>>();
    DateTime cachedSince;
    IEnumerable<Row> History()
    {
        if (cachedSince != since)
        {
            cache.Clear();
            cachedSince = since;
        }
        foreach (var path in Files())
        {
            if (String.CompareOrdinal(Path.GetFileNameWithoutExtension(path),
                                      since.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)) < 0)
                continue;
            var stamp = File.GetLastWriteTimeUtc(path);
            if (!cache.ContainsKey(path) || cache[path].Item1 != stamp)
                cache[path] = Tuple.Create(stamp, Windows(ReadAll(path)).ToList());
            foreach (var row in cache[path].Item2)
                yield return row;
        }
    }
    void ReloadTrend()
    {
        refresh = DateTime.Now.AddMinutes(2);
        issue = "";
        try
        {
            var dates = File.Exists(marks)
                            ? File.ReadAllLines(marks)
                                  .Where(s => s.Length > 0)
                                  .Select(s => DateTimeOffset.Parse(s, CultureInfo.InvariantCulture).LocalDateTime)
                                  .ToList()
                            : new List<DateTime>();
            cleanCount = dates.Count;
            since = dates.LastOrDefault();
            if (cleanCount == 0)
            {
                var first = ReadAll().FirstOrDefault();
                if (first != null)
                    since = first.t;
            }
            Analyze(History());
        }
        catch (Exception ex)
        {
            issue = ex.Message;
        }
        Invalidate();
    }
    void MarkClean()
    {
        RecordService("Cleaning");
    }
    void RecordService(string kind)
    {
        if (MessageBox.Show(this,
                            "Start a fresh baseline now? Previous logs and cleaning dates will be kept. Only " +
                                "readings from now on will count toward the new baseline.",
                            kind, MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                            MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            return;
        try
        {
            SaveService(kind, DateTimeOffset.Now);
            diagnostics = false;
            settings = false;
            trends = true;
            ReloadTrend();
        }
        catch (Exception e)
        {
            MessageBox.Show(this, e.Message);
        }
    }
    void SaveService(string kind, DateTimeOffset time)
    {
        Directory.CreateDirectory(dir);
        string stamp = time.ToString("o");
        File.AppendAllText(Path.Combine(dir, "service.txt"), stamp + "|" + kind + Environment.NewLine);
        File.AppendAllText(marks, Environment.NewLine + stamp + Environment.NewLine);
    }
    string Delta(float n)
    {
        return n.ToString("+0.0;-0.0;0.0") + "°C";
    }
    void PaintTrend()
    {
        if (issue != "")
        {
            T(issue, 520, 350, 15, ink, false, 1);
            return;
        }
        bool ready = baseline.Count == Target;
        Box(30, 94, 980, 132, panel);
        T("Clean baseline", 54, 124, 19, ink, true);
        T((cleanCount == 0 ? "First log   " : "Last cleaning   ") +
              (since == DateTime.MinValue ? "Waiting" : since.ToString("dd MMM yyyy   HH:mm")),
          54, 156, 15, muted);
        T(baseline.Count + " / " + Target + " steady intervals", 54, 194, 15, mint, true);
        Box(273, 190, 170, 8, grid, 4);
        if (baseline.Count > 0)
            Box(273, 190, Math.Max(8, 170 * baseline.Count / Target), 8, mint, 4);
        L(474, 114, 474, 206, grid);
        for (int j = 0; j < 2; j++)
        {
            int x = 506 + j * 248;
            T(j == 0 ? "CPU  /  change" : "GPU  /  change", x, 124, 16, muted, true);
            T(daily.Count == 0 ? "—" : Delta(daily.Last().v[j]), x, 164, 30, j == 0 ? mint : blue, true);
            T(daily.Count == 0 ? "Awaiting matches" : daily.Last().t.ToString("dd MMM yyyy") + " median", x, 199, 14,
              muted);
        }
        Box(30, 244, 980, 338, panel);
        T("Daily change from baseline", 54, 278, 19, ink, true);
        T("●  CPU", 788, 278, 15, mint, true);
        T("●  GPU", 886, 278, 15, blue, true);
        if (daily.Count == 0)
        {
            T(ready ? "Looking for comparable workloads" : "Learning your clean temperatures", 520, 379, 24, ink, true,
              1);
            T(ready ? "A daily point needs three matched intervals."
                    : "The first 48 steady five-minute intervals form your reference.",
              520, 422, 17, muted, false, 1);
            T(ready ? matches.Count + " matched out of " + total + " later intervals"
                    : "About " + ((Target - baseline.Count) * 5) +
                          " minutes of steady use left. Keep the tray monitor running.",
              520, 453, 16, mint, false, 1);
        }
        else
        {
            var list = daily.Where(d => d.t >= daily.Last().t.AddDays(-89)).ToList();
            float max = Math.Max(4, (float)Math.Ceiling(list.Max(a => a.v.Max(v => Math.Abs(v))) / 2) * 2);
            for (int i = -2; i <= 2; i++)
            {
                int y = 415 - i * 45;
                L(112, y, 975, y, i == 0 ? muted : grid);
                T(Delta(max * i / 2), 103, y, 13, muted, false, 2);
            }
            double span = Math.Max(1, (list.Last().t - list.First().t).TotalDays);
            for (int j = 0; j < 2; j++)
            {
                float px = 0, py = 0;
                DateTime prev = DateTime.MinValue;
                string color = j == 0 ? mint : blue;
                foreach (var a in list)
                {
                    float x = list.Count == 1 ? 540 : 120 + 845 * (float)((a.t - list.First().t).TotalDays / span),
                          y = 415 - 90 * a.v[j] / max;
                    if ((a.t - prev).Days == 1)
                        L(px, py, x, y, color, 2);
                    Box(x - 4, y - 4, 8, 8, color, 4);
                    px = x;
                    py = y;
                    prev = a.t;
                }
            }
            T(list.First().t.ToString("dd MMM"), 113, 536, 14, muted);
            T(matches.Count + " of " + total + " intervals matched since baseline", 540, 553, 14, muted, false, 1);
            if (list.Count > 1)
                T(list.Last().t.ToString("dd MMM"), 975, 536, 14, muted, false, 2);
        }
        T("Same AC or battery state   /   CPU within 3 W   /   GPU within 5 W   /   Both loads within 10 percentage " +
              "points",
          34, 613, 15, ink, true);
        T("Positive values mean hotter. Room temperature, fan settings and airflow can also affect the readings.", 34,
          645, 15, muted);
        T("Up to 90 days shown   •   Daily medians require 3 matches   •   Cleaning markers saved: " + cleanCount, 34,
          679, 14, muted);
    }
}
