using System.ComponentModel;
using System.Net.Http;

namespace SoundType.Core.Services;

public static class PortableUpdateFailures
{
    // InvalidDataException is not an IOException: integrity failures must also
    // reach the retry UI rather than escape an async click handler.
    public static bool IsRecoverable(Exception error) => error is HttpRequestException or IOException or InvalidDataException or
        UnauthorizedAccessException or InvalidOperationException or TimeoutException or BadImageFormatException or Win32Exception;
}
