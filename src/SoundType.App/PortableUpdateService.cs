using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Text;
using SoundType.Core.Services;

namespace SoundType.App;

internal sealed class PortableUpdateService
{
    public async Task StartUpdateAsync(string portableZipUrl, string portableChecksumUrl, string releaseUrl, Version targetVersion,
        IProgress<string>? progress = null, CancellationToken cancellationToken = default, Func<Task>? beforeHandoff = null)
    {
        string workDir = Path.Combine(Path.GetTempPath(), "SoundTypeUpdate", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(workDir);
        bool handedOff = false;
        Process? installer = null;
        try
        {
            using HttpClient client = new();
            await new PortableUpdateDownload(client).PrepareAsync(portableZipUrl, portableChecksumUrl, workDir,
                targetVersion, progress, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            using Stream resource = Assembly.GetExecutingAssembly().GetManifestResourceStream("SoundType.InstallUpdate.ps1")
                ?? throw new InvalidOperationException("The update installer is missing.");
            using StreamReader reader = new(resource);
            string scriptPath = Path.Combine(workDir, "Install-SoundTypeUpdate.ps1");
            await File.WriteAllTextAsync(scriptPath, await reader.ReadToEndAsync(cancellationToken), new UTF8Encoding(true), cancellationToken);
            string outcomePath = PortableUpdateOutcomes.GetPath(PortableInstallation.RootDirectory);
            Directory.CreateDirectory(Path.GetDirectoryName(outcomePath)!);
            ProcessStartInfo start = new("powershell.exe") { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = workDir };
            foreach (string argument in new[] { "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", scriptPath,
                "-InstallDir", PortableInstallation.RootDirectory, "-ProcessId", Environment.ProcessId.ToString(), "-WorkDir", workDir,
                "-ResultPath", outcomePath, "-RequireHandoff", "-CleanupOnSuccess" })
                start.ArgumentList.Add(argument);
            cancellationToken.ThrowIfCancellationRequested();
            progress?.Report("Preparing to install…");
            installer = Process.Start(start) ?? throw new InvalidOperationException($"Could not start the updater. Download from {releaseUrl}.");
            DateTime deadline = DateTime.UtcNow.AddSeconds(30);
            string readyPath = Path.Combine(workDir, "ready");
            while (!File.Exists(readyPath))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (installer.HasExited)
                {
                    string log = File.Exists(Path.Combine(workDir, "install.log"))
                        ? await File.ReadAllTextAsync(Path.Combine(workDir, "install.log"), cancellationToken) : "";
                    if (log.Contains("already installed", StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException("This app build is already installed. Please check for a newer release.");
                    throw new IOException("The update could not be prepared in this folder. Your current app has not changed. Please retry or choose a writable folder.");
                }
                if (DateTime.UtcNow >= deadline) throw new TimeoutException("The updater did not become ready. Please try again.");
                await Task.Delay(100, cancellationToken);
            }
            if (installer.HasExited) throw new IOException("The updater stopped before installation. Please try again.");
            if (beforeHandoff is not null) await beforeHandoff();
            cancellationToken.ThrowIfCancellationRequested();
            // The helper has checked every destination and waits for this explicit handoff.
            File.WriteAllText(Path.Combine(workDir, "handoff"), "install");
            handedOff = true;
            progress?.Report("Restarting to install…");
        }
        finally
        {
            if (!handedOff)
            {
                if (installer is { HasExited: false })
                {
                    try { installer.Kill(); }
                    catch (InvalidOperationException) when (installer.HasExited) { }
                    await installer.WaitForExitAsync();
                }
                try { Directory.Delete(workDir, recursive: true); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            installer?.Dispose();
        }
    }
}
