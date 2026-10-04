using System.Text.Json;
using SoundType.Core.Services;

namespace SoundType.Tests;

public sealed class PortableUpdateOutcomeTests
{
    [Fact]
    public void OutcomesAreIsolatedToInstallationAndConsumedOnce()
    {
        string install = Path.Combine(Path.GetTempPath(), "SoundType outcome " + Guid.NewGuid());
        string path = PortableUpdateOutcomes.GetPath(install);
        Assert.Equal(path, PortableUpdateOutcomes.GetPath(install.ToLowerInvariant() + Path.DirectorySeparatorChar));
        Assert.NotEqual(path, PortableUpdateOutcomes.GetPath(install + "other"));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        try
        {
            File.WriteAllText(path, JsonSerializer.Serialize(new PortableUpdateOutcome(false, true, "Previous version restored.")));
            Assert.Equal("Previous version restored.", PortableUpdateOutcomes.ReadAndClear(install)!.Message);
            Assert.Null(PortableUpdateOutcomes.ReadAndClear(install));
        }
        finally { File.Delete(path); }
    }
}
