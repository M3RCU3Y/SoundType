using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace SoundType.Audio;

public interface IAudioOutputDevice : IDisposable
{
    PlaybackState PlaybackState { get; }

    void Init(ISampleProvider provider);

    void Play();

    void Stop();
}

public interface IAudioOutputDeviceFactory
{
    IAudioOutputDevice Create();
}

public sealed class WaveOutAudioOutputDeviceFactory : IAudioOutputDeviceFactory
{
    public IAudioOutputDevice Create() => new WaveOutAudioOutputDevice();
}

public sealed class WasapiAudioOutputDeviceFactory : IAudioOutputDeviceFactory
{
    public IAudioOutputDevice Create() => new WasapiAudioOutputDevice();
}

/// <summary>
/// Low-latency shared-mode WASAPI output (about 20 ms instead of WaveOut's 45 ms plus its
/// buffering), so the click lands with the keypress. Falls back to WaveOut if WASAPI cannot
/// start, and reports itself stopped when Windows switches the default output device so the
/// engine reopens on the new device.
/// </summary>
public sealed class WasapiAudioOutputDevice : IAudioOutputDevice, IMMNotificationClient
{
    private const int LatencyMs = 20;
    private readonly MMDeviceEnumerator? _enumerator;
    private WasapiOut? _wasapi;
    private int _mixSampleRate;
    private WaveOutAudioOutputDevice? _fallback;
    private volatile bool _defaultDeviceChanged;

    public WasapiAudioOutputDevice()
    {
        try
        {
            _enumerator = new MMDeviceEnumerator();
            MMDevice device = _enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            _mixSampleRate = device.AudioClient.MixFormat.SampleRate;
            _wasapi = new WasapiOut(device, AudioClientShareMode.Shared, useEventSync: true, LatencyMs);
            _enumerator.RegisterEndpointNotificationCallback(this);
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException or ArgumentException)
        {
            UseFallback();
        }
    }

    public bool UsesWasapi => _fallback is null;

    public PlaybackState PlaybackState => _defaultDeviceChanged
        ? PlaybackState.Stopped
        : _fallback?.PlaybackState ?? _wasapi!.PlaybackState;

    public void Init(ISampleProvider provider)
    {
        if (_fallback is null)
        {
            try
            {
                // Shared mode runs at the device mix rate; resample the 44.1 kHz mix once here.
                ISampleProvider output = provider.WaveFormat.SampleRate == _mixSampleRate
                    ? provider
                    : new WdlResamplingSampleProvider(provider, _mixSampleRate);
                _wasapi!.Init(output);
                return;
            }
            catch (Exception ex) when (ex is COMException or InvalidOperationException or ArgumentException or NotSupportedException)
            {
                UseFallback();
            }
        }

        _fallback!.Init(provider);
    }

    public void Play()
    {
        if (_fallback is null)
        {
            _wasapi!.Play();
        }
        else
        {
            _fallback.Play();
        }
    }

    public void Stop()
    {
        _wasapi?.Stop();
        _fallback?.Stop();
    }

    public void Dispose()
    {
        try
        {
            _enumerator?.UnregisterEndpointNotificationCallback(this);
        }
        catch (COMException)
        {
            // The endpoint service may already be gone during shutdown.
        }

        _wasapi?.Dispose();
        _fallback?.Dispose();
        _enumerator?.Dispose();
    }

    private void UseFallback()
    {
        _wasapi?.Dispose();
        _wasapi = null;
        _fallback ??= new WaveOutAudioOutputDevice();
    }

    void IMMNotificationClient.OnDefaultDeviceChanged(DataFlow flow, Role role, string defaultDeviceId)
    {
        if (flow == DataFlow.Render && role == Role.Multimedia)
        {
            _defaultDeviceChanged = true;
        }
    }

    void IMMNotificationClient.OnDeviceStateChanged(string deviceId, DeviceState newState) { }

    void IMMNotificationClient.OnDeviceAdded(string pwstrDeviceId) { }

    void IMMNotificationClient.OnDeviceRemoved(string deviceId) { }

    void IMMNotificationClient.OnPropertyValueChanged(string pwstrDeviceId, PropertyKey key) { }
}

public sealed class WaveOutAudioOutputDevice : IAudioOutputDevice
{
    private const int OutputDesiredLatencyMs = 45;
    private const int OutputBufferCount = 3;
    private readonly WaveOutEvent output = new()
    {
        DesiredLatency = OutputDesiredLatencyMs,
        NumberOfBuffers = OutputBufferCount
    };

    public PlaybackState PlaybackState => output.PlaybackState;

    public void Init(ISampleProvider provider) => output.Init(provider);

    public void Play() => output.Play();

    public void Stop() => output.Stop();

    public void Dispose() => output.Dispose();
}
