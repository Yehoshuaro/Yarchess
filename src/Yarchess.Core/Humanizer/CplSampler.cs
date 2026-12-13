using System.Globalization;

namespace Yarchess.Core.Humanizer;

/// <summary>Draws a target centipawn loss from the player's empirical quantiles (piecewise-linear inverse CDF).</summary>
public sealed class CplSampler
{
    readonly (double Q, double V)[] _pts;

    public CplSampler(IReadOnlyDictionary<string, double> quantiles, double tailFactor = 1.5)
    {
        var pts = quantiles.Select(kv => (Q: double.Parse(kv.Key, CultureInfo.InvariantCulture), V: kv.Value))
                           .OrderBy(p => p.Q).ToList();
        if (pts.Count == 0) pts.Add((0.5, 0));
        if (pts[0].Q > 0) pts.Insert(0, (0, 0));
        if (pts[^1].Q < 1) pts.Add((1, pts[^1].V * tailFactor));
        _pts = pts.ToArray();
    }

    public double Inverse(double u)
    {
        u = Math.Clamp(u, 0, 1);
        for (int i = 1; i < _pts.Length; i++)
            if (u <= _pts[i].Q)
            {
                var (q0, v0) = _pts[i - 1];
                var (q1, v1) = _pts[i];
                return q1 == q0 ? v1 : v0 + (v1 - v0) * (u - q0) / (q1 - q0);
            }
        return _pts[^1].V;
    }

    public double Sample(Random rng) => Inverse(rng.NextDouble());

    /// <summary>Expected value of the distribution (numerical).</summary>
    public double Mean() => Enumerable.Range(0, 1000).Average(i => Inverse((i + 0.5) / 1000));
}
