using System;
using System.Collections.Generic;
using System.Linq;

// Fixed clean reference, nearest comparable windows and daily median deltas.
partial class Dashboard
{
    static float Median(IEnumerable<float> source)
    {
        var a = source.OrderBy(n => n).ToArray();
        return (a[a.Length / 2] + a[(a.Length - 1) / 2]) / 2;
    }
    // Each reading represents the midpoint-to-midpoint span around it.
    static double Weight(List<Row> rows, int i)
    {
        return (rows[Math.Min(i + 1, rows.Count - 1)].t - rows[Math.Max(i - 1, 0)].t).TotalSeconds / 2;
    }
    static float Weighted(List<Row> rows, int col, float? center = null)
    {
        double duration = 0, value = 0;
        for (int i = 0; i < rows.Count; i++)
        {
            double w = Weight(rows, i);
            duration += w;
            float v = rows[i].v[col];
            value += w * (center.HasValue ? Math.Abs(v - center.Value) : v);
        }
        return (float)(value / duration);
    }
    static float Gap(Row a)
    {
        return a.v[5] - a.v[4];
    }
    static float ValidMedian(IEnumerable<float> source)
    {
        var numbers = source.Where(x => !float.IsNaN(x) && !float.IsInfinity(x)).ToList();
        return numbers.Count >= 3 ? Median(numbers) : float.NaN;
    }
    static IEnumerable<Row> Windows(IEnumerable<Row> source)
    {
        var buf = new List<Row>();
        foreach (var a in source)
        {
            if (buf.Count > 0 &&
                (a.line != buf[0].line || (a.t - buf.Last().t).TotalSeconds > (a.line == "Offline" ? 34 : 18) ||
                 a.t <= buf.Last().t))
                buf.Clear();
            if ((a.line != "Online" && a.line != "Offline") ||
                new[] { 0, 1, 2, 3, 4, 6 }.Any(i => float.IsNaN(a.v[i]) || float.IsInfinity(a.v[i])))
            {
                buf.Clear();
                continue;
            }
            buf.Add(a);
            if ((a.t - buf[0].t).TotalSeconds < 290)
                continue;
            if (buf.Count >= (a.line == "Offline" ? 10 : 20))
            {
                var avg = Enumerable.Range(0, 7).Select(i => Weighted(buf, i)).ToArray();
                if (new[] { 2, 6 }.All(i => Weighted(buf, i, avg[i]) <= Math.Max(4, avg[i] * .25)))
                    yield return new Row { t = a.t, v = avg, line = a.line };
            }
            buf.Clear();
        }
    }
    static double Distance(Row a, Row b)
    {
        if (a.line != b.line)
            return 99;
        double sum = 0;
        foreach (int i in new[] { 0, 3, 2, 6 })
        {
            double d = Math.Abs(a.v[i] - b.v[i]) / (i == 0 || i == 3 ? 10 : i == 2 ? 3 : 5);
            if (d > 1)
                return 99;
            sum += d * d;
        }
        return sum;
    }
    void Analyze(IEnumerable<Row> windows)
    {
        baseline.Clear();
        matches.Clear();
        daily.Clear();
        total = 0;
        foreach (var w in windows)
        {
            if (baseline.Count < Target)
            {
                baseline.Add(w);
                continue;
            }
            total++;
            var peers = baseline.Select(b => new { b, d = Distance(w, b) })
                            .Where(x => x.d < 99)
                            .OrderBy(x => x.d)
                            .Take(5)
                            .ToList();
            if (peers.Count < 3)
                continue;
            matches.Add(new Row { t = w.t, v = new[] { 1, 4 }
                                                   .Select(i => w.v[i] - Median(peers.Select(p => p.b.v[i])))
                                                   .Concat(new[] { Gap(w) - ValidMedian(peers.Select(p => Gap(p.b))) })
                                                   .ToArray() });
        }
        foreach (var day in matches.GroupBy(a => a.t.Date).Where(x => x.Count() >= 3))
            daily.Add(
                new Row { t = day.Key, v = new[] { Median(day.Select(x => x.v[0])), Median(day.Select(x => x.v[1])),
                                                   ValidMedian(day.Select(x => x.v[2])) } });
    }
}
