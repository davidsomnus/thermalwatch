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
    static IEnumerable<Row> Windows(IEnumerable<Row> source)
    {
        var buf = new List<Row>();
        foreach (var a in source)
        {
            if (buf.Count > 0 &&
                (a.line != buf[0].line || (a.t - buf.Last().t).TotalSeconds > 18 || a.t <= buf.Last().t))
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
            if (buf.Count >= 20)
            {
                var avg = Enumerable.Range(0, 7).Select(i => buf.Average(b => b.v[i])).ToArray();
                if (new[] { 2, 6 }.All(i => buf.Average(b => Math.Abs(b.v[i] - avg[i])) <= Math.Max(4, avg[i] * .25)))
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
            matches.Add(
                new Row { t = w.t,
                          v = new[] { 1, 4 }.Select(i => w.v[i] - Median(peers.Select(p => p.b.v[i]))).ToArray() });
        }
        foreach (var day in matches.GroupBy(a => a.t.Date).Where(x => x.Count() >= 3))
            daily.Add(new Row { t = day.Key,
                                v = new[] { Median(day.Select(x => x.v[0])), Median(day.Select(x => x.v[1])) } });
    }
}
