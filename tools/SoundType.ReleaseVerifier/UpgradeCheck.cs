using System.Diagnostics;
using System.Text.Json;
using SoundType.Core.Services;

internal static class UpgradeCheck
{
    internal const string Installer = "tools/Install-SoundTypeUpdate.ps1";
    private const string OldRuntime = "App/Runtime-000000000000/";
    internal static readonly Dictionary<string, string> CustomFiles = new()
    {
        ["Assets/packs/My custom pack/pack.json"] = """{"id":"custom"}""",
        [OldRuntime + "leave-me.txt"] = "custom runtime file",
        ["notes.txt"] = "user file at installation root"
    };

    private static readonly Dictionary<string, string> Previous = new()
    {
        ["SoundType.exe"] = "old apphost",
        [OldRuntime + "SoundType.dll"] = "old managed assembly",
        [OldRuntime + "SoundType.deps.json"] = """{"targets":{"net10.0":{"old":{"runtime":{"retired.dll":{}}}}}}""",
        [OldRuntime + "retired.dll"] = "old dependency",
        ["Documentation/README.md"] = "old guide",
        ["Assets/SoundType.ico"] = "old icon"
    };

    internal static async Task RunAsync(string scratch, string stage, bool rollback)
    {
        string test = Path.Combine(scratch, rollback ? "rollback" : "upgrade");
        string install = Path.Combine(test, "prior install");
        string work = Directory.CreateDirectory(Path.Combine(test, "work")).FullName;
        string payload = Path.Combine(work, "payload");
        string staged = Path.Combine(stage, "payload");
        string result = Path.Combine(work, "result.json");
        string ready = Path.Combine(work, "ready");
        File.Copy(Path.Combine(stage, "files.json"), Path.Combine(work, "files.json"));
        foreach (var (name, contents) in Previous.Concat(CustomFiles))
        {
            string target = Path.Combine(install, name);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.WriteAllText(target, contents);
        }

        // Execute the reviewed source copy only. Its bytes were compared to the
        // embedded resource before these tests. NoRestart suppresses UI, restart,
        // the instance mutex and any interaction with a running copy of SoundType.
        ProcessStartInfo start = new("powershell.exe") { UseShellExecute = false, CreateNoWindow = true };
        foreach (string arg in new[] { "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", Path.GetFullPath(Installer),
                     "-InstallDir", install, "-ProcessId", "2147483647", "-WorkDir", work,
                     "-ResultPath", result, "-RequireHandoff", "-NoRestart" })
            start.ArgumentList.Add(arg);

        Directory.Move(staged, payload);
        var watch = Stopwatch.StartNew();
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start the updater.");
        try
        {
            while (!File.Exists(ready))
            {
                if (process.HasExited) throw Failure(work, "The installer exited during preflight.");
                if (watch.Elapsed > TimeSpan.FromSeconds(30))
                    throw new TimeoutException("The installer did not signal ready within the app's 30-second limit.");
                await Task.Delay(100);
            }
            Console.WriteLine($"Installer ready in {watch.Elapsed.TotalSeconds:F1}s. Exercising {(rollback ? "rollback" : "upgrade")}.");
            CheckFiles(install, Previous);
            // The launcher is committed last. A read lock on its source forces
            // an error only after the new runtime and sound packs have landed.
            using var blocked = rollback ? File.Open(Path.Combine(payload, "SoundType.exe"),
                FileMode.Open, FileAccess.Read, FileShare.None) : null;
            File.WriteAllText(Path.Combine(work, "handoff"), "install");
            using var deadline = new CancellationTokenSource(TimeSpan.FromMinutes(4));
            await process.WaitForExitAsync(deadline.Token);
            if (!File.Exists(result)) throw Failure(work, "The installer did not write an outcome.");
            var outcome = JsonSerializer.Deserialize<PortableUpdateOutcome>(File.ReadAllText(result));
            if (outcome is null || !outcome.RollbackSucceeded || outcome.Succeeded == rollback ||
                process.ExitCode != (rollback ? 1 : 0))
                throw Failure(work, "Unexpected installer result.");

            CheckFiles(install, CustomFiles);
            if (rollback)
            {
                CheckFiles(install, Previous);
                if (!File.ReadLines(Path.Combine(work, "journal.jsonl")).Last().Contains("SoundType.exe") ||
                    Directory.EnumerateFiles(install, "*", SearchOption.AllDirectories).Count() != Previous.Count + CustomFiles.Count)
                    throw Failure(work, "The late rollback did not restore the original file set.");
            }
            else
            {
                CheckFiles(Path.Combine(work, "backup"), Previous);
            }
            Console.WriteLine($"{(rollback ? "Rollback" : "Upgrade")} passed. Custom files preserved.");
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill();
                await process.WaitForExitAsync();
            }
            Directory.Move(payload, staged);
        }
    }

    private static void CheckFiles(string root, Dictionary<string, string> expected)
    {
        foreach (var (name, text) in expected)
            if (File.ReadAllText(Path.Combine(root, name)) != text)
                throw new InvalidDataException($"File was not preserved: {name}");
    }

    private static Exception Failure(string work, string reason)
    {
        string log = Path.Combine(work, "install.log");
        return new InvalidDataException(reason + (File.Exists(log) ? " " + File.ReadAllText(log) : ""));
    }
}
