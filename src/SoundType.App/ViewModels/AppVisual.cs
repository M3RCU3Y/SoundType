using Microsoft.Win32;
using SoundType.App.Controls;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MediaColor = System.Windows.Media.Color;
using MediaImageSource = System.Windows.Media.ImageSource;

namespace SoundType.App.ViewModels;

internal static class AppVisual
{
    private const uint ShgfiIcon = 0x000000100;
    private static readonly Dictionary<string, MediaImageSource> IconCache = new(StringComparer.OrdinalIgnoreCase);

    public static MediaImageSource ForProcess(string? processName)
    {
        string name = (processName ?? "").Trim().ToLowerInvariant();
        if (name is "" or "unknown") return SectionArt.Apps;
        if (IconCache.TryGetValue(name, out var cached)) return cached;

        MediaImageSource? image = null;
        // An imported rule is just a process name. Avoid looking up paths
        // supplied as names, and tolerate access restrictions on app icons.
        try
        {
            if (name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 &&
                ResolveExecutablePath(name) is { } path)
                image = CreateShellIconSource(path) ?? CreateAssociatedIconSource(path);
        }
        catch (Exception error) when (error is UnauthorizedAccessException or System.Security.SecurityException
            or IOException or ArgumentException or System.ComponentModel.Win32Exception or ExternalException)
        {
            // Restricted accounts and processes that just exited still get a usable tile.
        }

        if (IconCache.Count >= 128) IconCache.Clear();
        return IconCache[name] = image ?? InitialTile(name);
    }

    private static DrawingImage InitialTile(string name)
    {
        var first = System.Globalization.StringInfo.GetNextTextElement(name).ToUpperInvariant();
        var tint = (name[0] % 4) switch
        {
            0 => MediaColor.FromRgb(111, 243, 202),
            1 => MediaColor.FromRgb(128, 211, 255),
            2 => MediaColor.FromRgb(207, 185, 255),
            _ => MediaColor.FromRgb(255, 185, 157)
        };
        var drawing = new DrawingGroup();
        using (var context = drawing.Open())
        {
            var baseColor = new SolidColorBrush(MediaColor.FromRgb(15, 29, 50));
            var surface = new LinearGradientBrush(tint, MediaColor.FromRgb(
                (byte)(tint.R * .62), (byte)(tint.G * .64), (byte)(tint.B * .83)), 75);
            var text = new FormattedText(first, System.Globalization.CultureInfo.InvariantCulture,
                System.Windows.FlowDirection.LeftToRight, new Typeface(new System.Windows.Media.FontFamily("Segoe UI"),
                    FontStyles.Normal, FontWeights.Bold, FontStretches.Normal), 27, baseColor, 1);
            context.DrawRoundedRectangle(surface, null, new Rect(0, 0, 44, 44), 12, 12);
            context.DrawText(text, new System.Windows.Point((44 - text.Width) / 2, (43 - text.Height) / 2));
        }
        var image = new DrawingImage(drawing);
        image.Freeze();
        return image;
    }

    private static string? ResolveExecutablePath(string processName)
    {
        foreach (string path in ResolveFromRunningProcesses(processName))
        {
            return path;
        }

        foreach (string path in ResolveFromAppPaths(processName))
        {
            return path;
        }

        foreach (string path in ResolveKnownInstallPaths(processName))
        {
            return path;
        }

        return null;
    }

    private static IEnumerable<string> ResolveFromRunningProcesses(string processName)
    {
        string nameWithoutExtension = Path.GetFileNameWithoutExtension(processName);
        if (string.IsNullOrWhiteSpace(nameWithoutExtension))
        {
            yield break;
        }

        foreach (Process process in Process.GetProcessesByName(nameWithoutExtension))
        {
            using (process)
            {
                string? fileName = null;
                try
                {
                    fileName = process.MainModule?.FileName;
                }
                catch (InvalidOperationException)
                {
                }
                catch (NotSupportedException)
                {
                }
                catch (System.ComponentModel.Win32Exception)
                {
                }

                if (IsExistingFile(fileName))
                {
                    yield return fileName!;
                }
            }
        }
    }

    private static IEnumerable<string> ResolveFromAppPaths(string processName)
    {
        string[] roots =
        [
            $@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\App Paths\{processName}",
            $@"HKEY_LOCAL_MACHINE\Software\Microsoft\Windows\CurrentVersion\App Paths\{processName}"
        ];

        foreach (string root in roots)
        {
            string? value;
            try { value = Registry.GetValue(root, "", null) as string; }
            catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
            {
                continue;
            }
            if (value is not null && IsExistingFile(value))
            {
                yield return value;
            }
        }
    }

    private static IEnumerable<string> ResolveKnownInstallPaths(string processName)
    {
        string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        string programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);

        IEnumerable<string> candidates = processName switch
        {
            "explorer.exe" => [Path.Combine(windows, "explorer.exe")],
            "notepad.exe" => [Path.Combine(windows, "System32", "notepad.exe")],
            "powershell.exe" => [Path.Combine(windows, "System32", "WindowsPowerShell", "v1.0", "powershell.exe")],
            "code.exe" => [
                Path.Combine(localAppData, "Programs", "Microsoft VS Code", "Code.exe"),
                Path.Combine(programFiles, "Microsoft VS Code", "Code.exe"),
                Path.Combine(programFilesX86, "Microsoft VS Code", "Code.exe")
            ],
            "chrome.exe" => [
                Path.Combine(programFiles, "Google", "Chrome", "Application", "chrome.exe"),
                Path.Combine(programFilesX86, "Google", "Chrome", "Application", "chrome.exe")
            ],
            "discord.exe" => ResolveDiscordPaths(localAppData),
            "spotify.exe" => [
                Path.Combine(appData, "Spotify", "Spotify.exe"),
                Path.Combine(localAppData, "Microsoft", "WindowsApps", "Spotify.exe")
            ],
            "obs64.exe" => [Path.Combine(programFiles, "obs-studio", "bin", "64bit", "obs64.exe")],
            "devenv.exe" => ResolveVisualStudioPaths(programFiles, programFilesX86),
            _ => []
        };

        foreach (string candidate in candidates)
        {
            if (IsExistingFile(candidate))
            {
                yield return candidate;
            }
        }
    }

    private static IEnumerable<string> ResolveDiscordPaths(string localAppData)
    {
        string root = Path.Combine(localAppData, "Discord");
        if (!Directory.Exists(root))
        {
            yield break;
        }

        foreach (string path in Directory.EnumerateDirectories(root, "app-*").Select(dir => Path.Combine(dir, "Discord.exe")).Where(File.Exists)
                     .OrderByDescending(File.GetLastWriteTimeUtc))
        {
            yield return path;
        }
    }

    private static IEnumerable<string> ResolveVisualStudioPaths(string programFiles, string programFilesX86)
    {
        foreach (string root in new[] { programFiles, programFilesX86 }
                     .Select(path => Path.Combine(path, "Microsoft Visual Studio"))
                     .Where(Directory.Exists))
        {
            foreach (string path in Directory.EnumerateDirectories(root).SelectMany(year => Directory.EnumerateDirectories(year))
                         .Select(edition => Path.Combine(edition, "Common7", "IDE", "devenv.exe")).Where(File.Exists)
                         .OrderByDescending(File.GetLastWriteTimeUtc))
            {
                yield return path;
            }
        }
    }

    private static MediaImageSource? CreateShellIconSource(string executablePath)
    {
        nint iconHandle = 0;
        try
        {
            ShellFileInfo shellFileInfo = new();
            nint result = SHGetFileInfo(executablePath, 0, ref shellFileInfo,
                (uint)Marshal.SizeOf<ShellFileInfo>(), ShgfiIcon);

            iconHandle = shellFileInfo.IconHandle;
            if (result == 0 || iconHandle == 0)
            {
                return null;
            }

            BitmapSource source = Imaging.CreateBitmapSourceFromHIcon(
                iconHandle,
                Int32Rect.Empty,
                BitmapSizeOptions.FromWidthAndHeight(32, 32));
            source.Freeze();
            return source;
        }
        catch (ArgumentException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
        finally
        {
            if (iconHandle != 0)
            {
                DestroyIcon(iconHandle);
            }
        }
    }

    private static MediaImageSource? CreateAssociatedIconSource(string executablePath)
    {
        try
        {
            using System.Drawing.Icon? icon = System.Drawing.Icon.ExtractAssociatedIcon(executablePath);
            if (icon is null)
            {
                return null;
            }

            BitmapSource source = Imaging.CreateBitmapSourceFromHIcon(
                icon.Handle,
                Int32Rect.Empty,
                BitmapSizeOptions.FromWidthAndHeight(32, 32));
            source.Freeze();
            return source;
        }
        catch (ArgumentException)
        {
            return null;
        }
        catch (FileNotFoundException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern nint SHGetFileInfo(
        string path,
        uint fileAttributes,
        ref ShellFileInfo shellFileInfo,
        uint fileInfoSize,
        uint flags);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(nint iconHandle);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ShellFileInfo
    {
        public nint IconHandle;
        public int IconIndex;
        public uint Attributes;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string DisplayName;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
        public string TypeName;
    }

    private static bool IsExistingFile(string? path) =>
        !string.IsNullOrWhiteSpace(path) && File.Exists(path);
}
