using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Globalization;
partial class Dashboard
{
    bool diagnostics;
    string service = "No service recorded", sampling = "Waiting", rpm = "Unavailable";
    void DiagnosticsTab()
    {
        settings = trends = false;
        diagnostics = true;
        ReloadTrend();
        ReadStatus();
    }
    void ReadStatus()
    {
        sampling = "No recent sample";
        rpm = "Unavailable";
        try
        {
            string status = Path.Combine(dir, "monitor.txt");
            if (File.Exists(status))
            {
                var a = File.ReadAllText(status).Split('|');
                DateTimeOffset t;
                if (a.Length == 4 && DateTimeOffset.TryParse(a[0], out t) && (DateTimeOffset.Now - t).TotalSeconds < 40)
                {
                    sampling = a[1] + "   /   " + a[2] + " s";
                    double speed;
                    if (double.TryParse(a[3], NumberStyles.Float, CultureInfo.InvariantCulture, out speed) &&
                        speed >= 0)
                        rpm = speed.ToString("0") + " rpm";
                }
            }
            service = cleanCount > 0 ? "Cleaning" : "First log";
            string path = Path.Combine(dir, "service.txt");
            if (File.Exists(path))
            {
                var entry = (File.ReadLines(path).LastOrDefault() ?? "").Split('|');
                DateTimeOffset t;
                if (entry.Length == 2 && DateTimeOffset.TryParse(entry[0], out t) && t.LocalDateTime == since)
                    service = entry[1];
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
    void ServiceMenu()
    {
        var menu = new ContextMenuStrip();
        foreach (string label in new[] { "Cleaning", "CPU repaste", "GPU repaste", "Both repasted", "Thermal pads",
                                         "Fan replacement", "Other service" })
        {
            string kind = label;
            menu.Items.Add(kind, null, delegate { RecordService(kind); });
        }
        menu.Closed += delegate
        {
            BeginInvoke(new Action(menu.Dispose));
        };
        menu.Show(Cursor.Position);
    }
    static float TimeAverage(List<Row> rows, int col)
    {
        double seconds = 0, sum = 0;
        for (int i = 1; i < rows.Count; i++)
        {
            double dt = (rows[i].t - rows[i - 1].t).TotalSeconds;
            float pair = rows[i].v[col] + rows[i - 1].v[col];
            if (dt <= 0 || dt > 35 || float.IsNaN(pair) || float.IsInfinity(pair))
                continue;
            seconds += dt;
            sum += dt * pair / 2;
        }
        return seconds > 0 ? (float)(sum / seconds)
                           : rows.Select(a => a.v[col]).Where(x => !float.IsNaN(x)).DefaultIfEmpty(float.NaN).Average();
    }
    // Describe the last sustained power drop, without treating it as proof of a fault.
    static string Recovery(List<Row> rows)
    {
        for (int i = rows.Count - 2; i > 0; i--)
        {
            var a = rows[i - 1];
            var b = rows[i];
            if ((b.t - a.t).TotalSeconds > 16 || b.line != a.line)
                continue;
            foreach (int p in new[] { 2, 6 })
            {
                if (!(a.v[p] - b.v[p] >= 20))
                    continue;
                for (int k = i + 1; k < rows.Count; k++)
                {
                    var r = rows[k];
                    double dt = (r.t - b.t).TotalSeconds;
                    if (dt > 35 || (r.t - rows[k - 1].t).TotalSeconds > 16 || r.line != b.line ||
                        !(r.v[p] <= a.v[p] - 10))
                        break;
                    if (dt < 29)
                        continue;
                    int temp = p == 2 ? 1 : 4;
                    float change = r.v[temp] - b.v[temp];
                    if (!float.IsNaN(change))
                        return (p == 2 ? "CPU  " : "GPU  ") + change.ToString("+0.#;-0.#;0") + "°C in " +
                               dt.ToString("0") + " s";
                    break;
                }
            }
        }
        return "Waiting for a drop";
    }
    static string Advice(List<Row> days, DateTime today)
    {
        if (days.Count < 3)
            return "Learning";
        var last = days.Skip(days.Count - 3).ToArray();
        if (last[0].t != last[2].t.AddDays(-2) || last[2].t < today.AddDays(-1) || last[2].t > today)
            return "Learning";
        bool cpu = last.All(d => d.v[0] >= 5), gpu = last.All(d => d.v[1] >= 5), gap = last.All(d => d.v[2] >= 5);
        if (cpu && gpu)
            return "Airflow";
        if (gap)
            return "Hotspot";
        if (cpu)
            return "CPU";
        if (gpu)
            return "GPU";
        return "Observe";
    }
    void PaintDiagnostics(Row latest)
    {
        string state = Advice(daily, DateTime.Today);
        string
            title = "Building a clean reference",
            detail =
                "Keep the tray running during your usual workloads. The baseline uses 48 steady five-minute intervals.";
        if (baseline.Count == Target)
        {
            title = "Collecting comparable days";
            detail = "Guidance needs three consecutive days with at least three matched intervals each, ending today " +
                     "or yesterday.";
        }
        switch (state)
        {
        case "Airflow":
            title = "Check airflow and room temperature";
            detail = "Both chips ran warmer. Inspect the vents and fans, check the power profile, then repeat the " +
                     "same workload.";
            break;
        case "CPU":
            title = "Check CPU cooling";
            detail = "CPU temperatures rose consistently. Check boost, fan settings and vents before asking a " +
                     "technician to check contact.";
            break;
        case "GPU":
            title = "Check GPU cooling";
            detail = "GPU temperatures rose consistently. Compare fan settings and airflow, then retest with the " +
                     "same graphics workload.";
            break;
        case "Hotspot":
            title = "Investigate a widening GPU hotspot gap";
            detail = "Repeat the workload with clean vents. If the gap persists, ask a technician to inspect " +
                     "heatsink contact and mounting.";
            break;
        case "Observe":
            title = "No sustained increase detected";
            detail = "No measured signal reached +5°C on all three days. Keep comparing similar workloads.";
            break;
        }
        if (issue != "" || error != "")
        {
            title = "Check the log folder";
            detail = "Unable to read the full history. Check permissions and the cleaning timestamps.";
            state = "Learning";
        }
        else if (latest == null || new[] { 0, 1, 2, 3, 4, 6 }.Any(i => float.IsNaN(latest.v[i])))
        {
            title = "Waiting for CPU and GPU readings";
            detail = "Check the tray monitor, sensor access and power readings. A missing value is not a zero.";
            state = "Learning";
        }
        string accent = state == "Learning" ? blue : state == "Observe" ? mint : "#FFCC83";
        Box(30, 94, 980, 151, panel);
        Box(52, 115, 10, 10, accent, 5);
        T("COOLING CHECK", 73, 120, 13, accent, true);
        T(baseline.Count + " / 48 baseline intervals     •     " + matches.Count + " matches", 985, 120, 14, muted,
          false, 2);
        T(title, 51, 160, 25, ink, true);
        T(detail, 53, 199, 15, muted);
        T("Temperature patterns cannot confirm paste wear, blocked fins or fan failure.", 53, 224, 14, muted);
        string[] names = { "CPU package", "GPU core", "Hotspot minus GPU core" };
        for (int j = 0; j < 3; j++)
        {
            int x = 30 + j * 332;
            Box(x, 261, 316, 139, panel);
            T(names[j], x + 19, 286, 16, ink, true);
            var last = daily.LastOrDefault();
            float value = last == null || issue != "" ? float.NaN : last.v[j];
            T(float.IsNaN(value) ? "—" : Delta(value), x + 17, 331, 30, j == 0 ? mint : blue, true);
            T(float.IsNaN(value) ? "No matched reading" : last.t.ToString("dd MMM") + "   /   change from baseline",
              x + 19, 375, 14, muted);
        }
        Box(30, 416, 980, 137, panel);
        T("LATEST READINGS", 52, 442, 13, muted, true);
        string[] fields = { "Sampling", "GPU fan", "Hotspot gap", "After power drop" };
        string[] values = { sampling, rpm, latest == null ? "—" : V(Gap(latest), "°C"), Recovery(data) };
        for (int i = 0; i < 4; i++)
        {
            int x = 52 + 237 * i;
            T(fields[i], x, 478, 15, muted);
            T(values[i], x, 511, 18, ink, true);
        }
        Box(30, 569, 980, 92, panel);
        T("Reference started", 52, 593, 14, muted);
        T(since == DateTime.MinValue ? "Waiting for data"
                                     : service + "    /    " + since.ToString("dd MMM yyyy   HH:mm"),
          52, 626, 18, ink, true);
        Box(756, 593, 225, 46, mint, 9);
        T("Record service   +", 868, 616, 16, bg, true, 1);
        T("A new service starts a fresh reference. Historical CSV files stay on disk.", 33, 685, 14, muted);
    }
}
