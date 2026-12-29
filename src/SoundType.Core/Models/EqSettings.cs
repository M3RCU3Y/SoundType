namespace SoundType.Core.Models;

public sealed class EqSettings
{
    public const int BandCount = 10;

    public static readonly int[] Frequencies = [31, 62, 125, 250, 500, 1000, 2000, 4000, 8000, 16000];

    public bool Enabled { get; set; }
    public double BassGainDb { get; set; }
    public double MidGainDb { get; set; }
    public double TrebleGainDb { get; set; }
    public List<double> BandGainsDb { get; set; } = [];
    public string PresetName { get; set; } = "Flat";

    public double PreampDb { get; set; }

    public EqSettings Copy()
    {
        EqSettings copy = (EqSettings)MemberwiseClone();
        copy.BandGainsDb = BandGainsDb?.ToList() ?? [];
        copy.Normalize();
        return copy;
    }

    public void Normalize()
    {
        PreampDb = Math.Clamp(PreampDb, -12, 12);
        if (string.IsNullOrWhiteSpace(PresetName)) PresetName = "Custom";
        if (BandGainsDb is null || BandGainsDb.Count == 0)
        {
            BandGainsDb =
            [
                BassGainDb,
                BassGainDb,
                MidGainDb,
                MidGainDb,
                MidGainDb,
                MidGainDb,
                TrebleGainDb,
                TrebleGainDb,
                TrebleGainDb,
                TrebleGainDb
            ];
        }

        if (BandGainsDb.Count < BandCount)
        {
            BandGainsDb.AddRange(Enumerable.Repeat(0.0, BandCount - BandGainsDb.Count));
        }
        else if (BandGainsDb.Count > BandCount)
        {
            BandGainsDb = BandGainsDb.Take(BandCount).ToList();
        }

        for (int i = 0; i < BandGainsDb.Count; i++)
        {
            BandGainsDb[i] = Math.Clamp(BandGainsDb[i], -12.0, 12.0);
        }

        BassGainDb = AverageBands(0, 2);
        MidGainDb = AverageBands(2, 4);
        TrebleGainDb = AverageBands(6, 4);
    }

    public double GetBandGainDb(int index)
    {
        Normalize();
        return BandGainsDb[index];
    }

    public void SetBandGainDb(int index, double gainDb)
    {
        Normalize();
        BandGainsDb[index] = Math.Clamp(gainDb, -12.0, 12.0);
        BassGainDb = AverageBands(0, 2);
        MidGainDb = AverageBands(2, 4);
        TrebleGainDb = AverageBands(6, 4);
        Enabled = Math.Abs(PreampDb) > 0.001 || BandGainsDb.Any(gain => Math.Abs(gain) > 0.001);
    }

    public void SetPreset(string name) => SetPreset(name, name switch
    {
        "Flat" => [0, 0, 0, 0, 0, 0, 0, 0, 0, 0],
        "Warm" => [4, 4, 2, 1, 0, -1, -2, -2, -2, -2],
        "Thock" => [6, 5, 3, 2, 1, 0, -1, -2, -2, -2],
        "Crisp" => [-2, -1, 0, 0, 1, 2, 4, 5, 4, 3],
        "Soft Night" => [-2, -2, -1, -1, -1, -2, -3, -4, -4, -4],
        "Deep" => [5, 5, 4, 2, 0, -1, -1, 0, 1, 1],
        "Bright" => [-3, -2, -1, 0, 1, 2, 4, 5, 5, 4],
        "Typewriter" => [-4, -3, -2, 1, 3, 4, 3, 1, -1, -2],
        _ => throw new ArgumentOutOfRangeException(nameof(name))
    });

    public void SetPreset(string name, IReadOnlyList<double> gainsDb)
    {
        PresetName = name;
        BandGainsDb = gainsDb.Take(BandCount).Select(gain => Math.Clamp(gain, -12.0, 12.0)).ToList();
        Normalize();
        Enabled = Math.Abs(PreampDb) > 0.001 || BandGainsDb.Any(gain => Math.Abs(gain) > 0.001);
    }

    private double AverageBands(int start, int count) =>
        BandGainsDb.Skip(start).Take(count).DefaultIfEmpty(0).Average();
}
