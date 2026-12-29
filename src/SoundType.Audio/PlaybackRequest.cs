using SoundType.Core.Models;

namespace SoundType.Audio;

public sealed class PlaybackRequest
{
    public required string SoundGroup { get; init; }
    public required KeyIdentity Key { get; init; }
    public string? SoundPackId { get; init; }
    public double VolumeMultiplier { get; init; } = 1.0;
    public string? ActiveProcessName { get; init; }
    /// <summary>Optional detached settings for auditioning a mix without changing live typing.</summary>
    public SoundMix? PreviewMix { get; init; }
    public CancellationToken PreviewCancellation { get; init; }
    public bool BypassSoundShaping { get; init; }
    /// <summary>Use the pack's full sample group and randomization instead of keyboard variation settings.</summary>
    public bool UsePackSampleSelection { get; init; }
    public TimeSpan MinimumPlaybackInterval { get; init; }
    public string? ThrottleKey { get; init; }
}
