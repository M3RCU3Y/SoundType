namespace SoundType.Core.Models;

public enum PanMode
{
    KeyPosition,
    Random
}

public sealed class PanSettings
{
    private const double LegacyDefaultStrength = 1.1;

    public bool Enabled { get; set; }
    public PanMode Mode { get; set; } = PanMode.KeyPosition;
    public double Strength { get; set; }

    public double Balance { get; set; }

    public PanSettings Copy()
    {
        PanSettings copy = (PanSettings)MemberwiseClone();
        copy.Normalize();
        return copy;
    }

    public void Normalize()
    {
        Balance = Math.Clamp(Balance, -1, 1);
        if (!Enum.IsDefined(Mode)) Mode = PanMode.KeyPosition;
        Strength = Math.Clamp(Strength, 0.0, 1.5);
    }

    public void NormalizeLegacyDefault()
    {
        if (Enabled && Balance == 0 &&
            Mode == PanMode.KeyPosition &&
            Math.Abs(Strength - LegacyDefaultStrength) < 0.001)
        {
            Enabled = false;
            Strength = 0.0;
        }

        Normalize();
    }
}
