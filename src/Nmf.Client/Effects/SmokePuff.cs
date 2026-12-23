namespace Nmf.Client.Effects;

/// <summary>A puff of smoke or dust adrift (centimetres), growing and thinning as it goes.</summary>
public sealed class SmokePuff(double x, double y, double vx, double vy, double startCm, double endCm, double density, bool dust, double lifetime)
{
    public double X { get; private set; } = x;
    public double Y { get; private set; } = y;
    public bool Dust { get; } = dust;
    public double Lifetime { get; } = lifetime;
    public double Age { get; private set; }
    public double Progress => Math.Clamp(Age / Lifetime, 0, 1);
    public double RadiusCm => startCm + (endCm - startCm) * Math.Sqrt(Progress);
    /// <summary>0..1: there once the flash is over, then slowly gone.</summary>
    public double Density => density * Math.Min(1, 0.1 + Age * 2.2) * (1 - Progress) * (1 - Progress);

    internal void Update(double seconds)
    {
        // The throw of the blast dies away; the wind carries on.
        double push = Math.Exp(-Age * 2.5);
        X += (CombatEffects.WindXCm + vx * push) * seconds;
        Y += (CombatEffects.WindYCm + vy * push) * seconds;
        Age += seconds;
    }
}
