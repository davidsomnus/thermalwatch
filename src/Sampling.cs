using System;

// Follow a load edge for 30 seconds. A bounded burst prevents noisy signals
// from keeping the logger at 1 Hz indefinitely.
sealed class Sampling
{
    DateTimeOffset previous, burstEnd, allowed;
    double cpu, gpu, cpuPower, gpuPower;
    public string Mode = "Normal";
    public int Next(DateTimeOffset now, int fixedSeconds, string supply, double c, double g, double cw, double gw,
                    double ct, double gt)
    {
        bool reset = previous == default(DateTimeOffset) || now <= previous || (now - previous).TotalSeconds > 40;
        if (reset || fixedSeconds > 0)
        {
            burstEnd = allowed = DateTimeOffset.MinValue;
            Mode = "Normal";
        }
        bool up = c - cpu >= 25 || g - gpu >= 25 || cw - cpuPower >= 15 || gw - gpuPower >= 20;
        bool down = cpu - c >= 25 || gpu - g >= 25 || cpuPower - cw >= 15 || gpuPower - gw >= 20;
        previous = now;
        cpu = c;
        gpu = g;
        cpuPower = cw;
        gpuPower = gw;
        if (fixedSeconds > 0)
        {
            Mode = "Fixed";
            return fixedSeconds;
        }
        if (!reset && (up || down) && now >= allowed)
        {
            burstEnd = now.AddSeconds(30);
            allowed = now.AddSeconds(45);
            Mode = down && !up ? "Cooldown" : "Load change";
        }
        if (now < burstEnd)
        {
            if (down && !up)
                Mode = "Cooldown";
            else if (up)
                Mode = "Load change";
            return 1;
        }
        if (c >= 60 || g >= 60 || cw >= 40 || gw >= 55 || ct >= 90 || gt >= 80)
        {
            Mode = "High load";
            return 5;
        }
        if (supply == "Offline" && c < 10 && g < 10 && cw < 15 && gw < 15 && ct < 70 && gt < 65)
        {
            Mode = "Battery idle";
            return 30;
        }
        Mode = "Normal";
        return 10;
    }
}
