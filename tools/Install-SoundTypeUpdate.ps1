param([Parameter(Mandatory=$true)][string]$InstallDir,[Parameter(Mandatory=$true)][int]$ProcessId,[Parameter(Mandatory=$true)][string]$WorkDir,[switch]$NoRestart,[string]$ResultPath,[switch]$RequireHandoff,[switch]$CleanupOnSuccess)
$ErrorActionPreference = 'Stop'
$installRoot = [IO.Path]::GetFullPath($InstallDir).TrimEnd('\')
$workRoot = [IO.Path]::GetFullPath($WorkDir).TrimEnd('\')
$stageRoot = Join-Path $workRoot 'payload'
$backupRoot = Join-Path $workRoot 'backup'
$journal = New-Object 'System.Collections.Generic.List[object]'
$journalPath = Join-Path $workRoot 'journal.jsonl'
$journalEncoding = [Text.UTF8Encoding]::new($false)
$processExited = $false
$restartedProcess = $null
$instanceMutex = $null
$ownsInstanceMutex = $false
$installWindow = $null
$installStatus = $null
$installProgress = $null
function Release-Instance {
    if ($script:ownsInstanceMutex) { $script:instanceMutex.ReleaseMutex(); $script:ownsInstanceMutex = $false }
}
function Show-InstallProgress {
    if ($NoRestart) { return }
    Add-Type -AssemblyName System.Windows.Forms,System.Drawing
    $script:installWindow = New-Object System.Windows.Forms.Form
    $installWindow.Text = 'SoundType Update'
    $installWindow.ClientSize = New-Object System.Drawing.Size(420,145)
    $installWindow.StartPosition = 'CenterScreen'
    $installWindow.FormBorderStyle = 'FixedDialog'
    $installWindow.ControlBox = $false
    $installWindow.BackColor = [Drawing.Color]::FromArgb(16,22,28)
    $installWindow.ForeColor = [Drawing.Color]::White
    $installWindow.Font = New-Object System.Drawing.Font('Segoe UI',11)
    $script:installStatus = New-Object System.Windows.Forms.Label
    $installStatus.SetBounds(22,20,376,28)
    $script:installProgress = New-Object System.Windows.Forms.ProgressBar
    $installProgress.SetBounds(22,56,376,20)
    $installProgress.Style = 'Continuous'
    $note = New-Object System.Windows.Forms.Label
    $note.SetBounds(22,90,376,40)
    $note.Text = 'SoundType will reopen shortly. Your settings and custom packs are kept.'
    $note.ForeColor = [Drawing.Color]::FromArgb(174,188,201)
    $installWindow.Controls.AddRange(@($installStatus,$installProgress,$note))
    $installWindow.Show()
}
function Update-InstallProgress([int]$percent,[string]$status) {
    if ($installWindow) {
        $installStatus.Text = $status
        $installProgress.Value = [Math]::Min(100,[Math]::Max(0,$percent))
        [System.Windows.Forms.Application]::DoEvents()
    }
}
function Write-Result([bool]$succeeded,[bool]$rollbackSucceeded,[string]$message) {
    if (-not $ResultPath) { return }
    try {
        @{Succeeded=$succeeded;RollbackSucceeded=$rollbackSucceeded;Message=$message} | ConvertTo-Json |
            Set-Content -LiteralPath $ResultPath -Encoding UTF8
    } catch { }
}
function Record-Change([object]$item) {
    $journal.Add($item)
    # Windows PowerShell Add-Content excludes readers while opening its writer.
    # AppendAllText shares reads, so inspecting the recovery log cannot abort an update.
    $line = ($item | ConvertTo-Json -Compress) + [Environment]::NewLine
    [IO.File]::AppendAllText($journalPath, $line, $journalEncoding)
}
function Resolve-Child([string]$root,[string]$relative) {
    if ([IO.Path]::IsPathRooted($relative)) { throw 'Unsafe update path.' }
    $path = [IO.Path]::GetFullPath([IO.Path]::Combine($root,$relative))
    if (-not $path.StartsWith($root + '\',[StringComparison]::OrdinalIgnoreCase)) { throw 'Unsafe update path.' }
    # Check every component again on each access, including after handoff.
    # FileInfo reads attributes in one call, even for a dangling reparse point.
    # A missing entry returns -1, which would otherwise match every flag.
    $ancestor = $path
    while ($ancestor.Length -ge $root.Length) {
        $attributes = [IO.FileInfo]::new($ancestor).Attributes
        if ([int]$attributes -ne -1 -and ($attributes -band [IO.FileAttributes]::ReparsePoint)) { throw 'Update path contains a link.' }
        $ancestor = [IO.Path]::GetDirectoryName($ancestor)
    }
    return $path
}
function Copy-ExecutableAtomically([string]$source,[string]$target) {
    $temporary = Resolve-Child $installRoot ('SoundType.exe.update-' + [Guid]::NewGuid().ToString('N') + '.tmp')
    try {
        [IO.File]::Copy($source, $temporary, $false)
        for ($attempt=0; $attempt -lt 30; $attempt++) {
            try {
                if (Test-Path -LiteralPath $target) { [IO.File]::Replace($temporary, $target, [NullString]::Value) }
                else { [IO.File]::Move($temporary, $target) }
                return
            } catch [IO.IOException] {
                if ($attempt -eq 29) { throw }
                Start-Sleep -Milliseconds 100
            }
        }
    } finally { if (Test-Path -LiteralPath $temporary -PathType Leaf) { Remove-Item -LiteralPath $temporary -Force } }
}
function Add-DependencyCandidates([string]$prefix) {
    $oldDeps = Resolve-Child $installRoot ($prefix + 'SoundType.deps.json')
    if (Test-Path -LiteralPath $oldDeps -PathType Leaf) {
        $deps = Get-Content -LiteralPath $oldDeps -Raw | ConvertFrom-Json
        foreach ($framework in $deps.targets.PSObject.Properties) {
            foreach ($library in $framework.Value.PSObject.Properties) {
                foreach ($group in @('runtime','native','runtimeTargets','resources')) {
                    foreach ($asset in $library.Value.$group.PSObject.Properties) {
                        $name = [IO.Path]::GetFileName($asset.Name.Replace('/', '\'))
                        if ([IO.Path]::GetExtension($name) -notin @('.dll','.exe')) { continue }
                        if ($group -eq 'resources' -and $asset.Value.locale) { $name = Join-Path $asset.Value.locale $name }
                        $script:candidates.Add($prefix + $name)
                    }
                }
            }
        }
    }
}
try {
    if ($installRoot.Length -le 3 -or -not (Test-Path -LiteralPath (Join-Path $installRoot 'SoundType.exe')) -or $workRoot -eq $installRoot -or $workRoot.StartsWith($installRoot + '\',[StringComparison]::OrdinalIgnoreCase)) { throw 'Invalid update destination.' }
    $files = Get-Content -LiteralPath (Join-Path $workRoot 'files.json') -Raw | ConvertFrom-Json
    if ($files.Count -eq 0 -or $files -notcontains 'SoundType.exe') { throw 'Incomplete update.' }
    $parents = New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
    foreach ($file in $files) {
        $source = Resolve-Child $stageRoot $file
        $target = Resolve-Child $installRoot $file
        if (-not [IO.File]::Exists($source) -or [IO.Directory]::Exists($target)) { throw 'Update file collision or missing payload.' }
        [void]$parents.Add([IO.Path]::GetDirectoryName($target))
    }
    $legacyFiles = New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
    $newFiles = New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
    foreach ($file in $files) { [void]$newFiles.Add($file.Replace('/', '\')) }
    $newAssembly = @($newFiles | Where-Object { $_.StartsWith('App\', [StringComparison]::OrdinalIgnoreCase) -and $_.EndsWith('\SoundType.dll', [StringComparison]::OrdinalIgnoreCase) })
    if ($newAssembly.Count -gt 0) {
        if ($newAssembly.Count -ne 1) { throw 'Multiple app runtimes in payload.' }
        $newPrefix = $newAssembly[0].Substring(0,$newAssembly[0].Length - 'SoundType.dll'.Length)
        if ($newPrefix -ne 'App\' -and (Test-Path -LiteralPath (Resolve-Child $installRoot ($newPrefix + 'SoundType.dll')) -PathType Leaf)) {
            throw 'This app build is already installed. Please check for a newer release.'
        }
        # Only retire files owned by the old publish, never arbitrary custom files.
        $candidates = New-Object 'System.Collections.Generic.List[string]'
        $oldPrefixes = New-Object 'System.Collections.Generic.List[string]'
        $oldPrefixes.Add('')
        $oldPrefixes.Add('App\')
        $oldAppRoot = Resolve-Child $installRoot 'App'
        if (Test-Path -LiteralPath $oldAppRoot -PathType Container) {
            foreach ($directory in Get-ChildItem -LiteralPath $oldAppRoot -Directory) {
                if ($directory.Name -match '^Runtime-[0-9a-f]{12}$' -and (Test-Path -LiteralPath (Join-Path $directory.FullName 'SoundType.dll'))) {
                    $oldPrefixes.Add('App\' + $directory.Name + '\')
                }
            }
        }
        foreach ($prefix in $oldPrefixes) {
            foreach ($file in $newFiles) {
                if ($file.StartsWith($newPrefix, [StringComparison]::OrdinalIgnoreCase)) { $candidates.Add($prefix + $file.Substring($newPrefix.Length)) }
            }
            Add-DependencyCandidates $prefix
        }
        foreach ($name in @('README.md','PRIVACY.md','PACKAGING.md','THIRD_PARTY_NOTICES.md')) {
            if ($newFiles.Contains('Documentation\' + $name)) { $candidates.Add($name) }
        }
        foreach ($file in $candidates) {
            if ($file -eq 'SoundType.exe' -or $newFiles.Contains($file)) { continue }
            $target = Resolve-Child $installRoot $file
            if ([IO.File]::Exists($target)) { [void]$legacyFiles.Add($file) }
        }
    }
    # Probe the nearest existing ancestor once per distinct destination.
    $directories = New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
    foreach ($directory in $parents) {
        while (-not [IO.Directory]::Exists($directory)) {
            if ($directory -eq $installRoot -or [IO.File]::Exists($directory)) { throw 'Update directory collides with a file.' }
            $directory = [IO.Path]::GetDirectoryName($directory)
        }
        [void]$directories.Add($directory)
    }
    foreach ($directory in $directories) {
        $name = '.SoundType-update-' + [Guid]::NewGuid().ToString('N') + '.tmp'
        $relativeDirectory = $directory.Substring($installRoot.Length).TrimStart('\')
        $probe = Resolve-Child $installRoot ([IO.Path]::Combine($relativeDirectory, $name))
        try { [IO.File]::WriteAllText($probe, 'write test') }
        finally { if (Test-Path -LiteralPath $probe -PathType Leaf) { Remove-Item -LiteralPath $probe -Force } }
    }
    if ($RequireHandoff) {
        [IO.File]::WriteAllText((Join-Path $workRoot 'ready'), 'ready')
        $deadline = [DateTime]::UtcNow.AddSeconds(45)
        while (-not (Test-Path -LiteralPath (Join-Path $workRoot 'handoff'))) {
            if ([DateTime]::UtcNow -gt $deadline) { throw 'Update handoff timed out.' }
            Start-Sleep -Milliseconds 100
        }
    }
    if (Get-Process -Id $ProcessId -ErrorAction SilentlyContinue) { Wait-Process -Id $ProcessId -Timeout 90 -ErrorAction Stop }
    $processExited = $true
    if (-not $NoRestart) {
        $instanceMutex = New-Object System.Threading.Mutex($false, 'Local\SoundType.Instance')
        try { $ownsInstanceMutex = $instanceMutex.WaitOne(0) }
        catch [System.Threading.AbandonedMutexException] { $ownsInstanceMutex = $true }
        if (-not $ownsInstanceMutex) { throw 'Another SoundType instance is running. Close it and retry the update.' }
        Show-InstallProgress
        Update-InstallProgress 0 'Saving your current version...'
    }
    $completed = 0
    $backupFiles = @($files) + @($legacyFiles)
    foreach ($file in $backupFiles) {
        $target = Resolve-Child $installRoot $file
        if (Test-Path -LiteralPath $target) {
            $backup = Resolve-Child $backupRoot $file
            [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($backup))
            Copy-Item -LiteralPath $target -Destination $backup -Force
        }
        $completed++
        Update-InstallProgress ([int](20 * $completed / $backupFiles.Count)) 'Saving your current version...'
    }
    $completed = 0
    $installFiles = @($files | Where-Object { $_ -ne 'SoundType.exe' }) + @('SoundType.exe')
    foreach ($file in $installFiles) {
        $target = Resolve-Child $installRoot $file
        Record-Change ([pscustomobject]@{Path=$file;Existed=(Test-Path -LiteralPath $target);Operation='Copy'})
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target))
        if ($file -eq 'SoundType.exe') { Copy-ExecutableAtomically (Resolve-Child $stageRoot $file) $target }
        else { Copy-Item -LiteralPath (Resolve-Child $stageRoot $file) -Destination $target -Force }
        $completed++
        $percent = [int](20 + 75 * $completed / $files.Count)
        Update-InstallProgress $percent ("Installing SoundType... {0}%" -f $percent)
    }
    # Keep the old runtime intact until the native executable points at the complete new build.
    foreach ($file in $legacyFiles) {
        $target = Resolve-Child $installRoot $file
        Record-Change ([pscustomobject]@{Path=$file;Existed=$true;Operation='Delete'})
        Remove-Item -LiteralPath $target -Force
    }
    foreach ($file in $legacyFiles) {
        $directory = [IO.Path]::GetDirectoryName((Resolve-Child $installRoot $file))
        while ($directory -ne $installRoot -and (Test-Path -LiteralPath $directory -PathType Container)) {
            if (@(Get-ChildItem -LiteralPath $directory -Force).Count -gt 0) { break }
            Remove-Item -LiteralPath $directory -Force
            $directory = [IO.Path]::GetDirectoryName($directory)
        }
    }
    'Update installed successfully.' | Set-Content -LiteralPath (Join-Path $workRoot 'install.log')
    Write-Result $true $true 'The update was installed successfully.'
    Release-Instance
    if (-not $NoRestart) {
        Update-InstallProgress 100 'Opening SoundType...'
        $restartedProcess = Start-Process -FilePath (Join-Path $installRoot 'SoundType.exe') -WorkingDirectory $installRoot -WindowStyle Normal -PassThru
        if (-not $restartedProcess.WaitForInputIdle(15000)) { throw 'The updated app did not start.' }
        Start-Sleep -Milliseconds 1500
        if ($restartedProcess.HasExited -and $restartedProcess.ExitCode -ne 0) { throw 'The updated app exited unexpectedly.' }
    }
    if ($CleanupOnSuccess) {
        $updatesRoot = [IO.Path]::GetFullPath((Join-Path ([IO.Path]::GetTempPath()) 'SoundTypeUpdate')).TrimEnd('\')
        if ($workRoot.StartsWith($updatesRoot + '\', [StringComparison]::OrdinalIgnoreCase) -and $workRoot.Length -gt $updatesRoot.Length + 1) {
            try { Remove-Item -LiteralPath $workRoot -Recurse -Force } catch { }
        }
    }
} catch {
    $failure = $_.ToString()
    if ($restartedProcess -and -not $restartedProcess.HasExited -and $restartedProcess.Path -eq (Join-Path $installRoot 'SoundType.exe')) {
        Stop-Process -Id $restartedProcess.Id
        $restartedProcess.WaitForExit()
    }
    $restored = $true
    Update-InstallProgress 0 'Restoring your previous version...'
    for ($i=$journal.Count-1; $i -ge 0; $i--) {
        if ($installWindow) {
            $percent = [int](100 * ($journal.Count - 1 - $i) / $journal.Count)
            Update-InstallProgress $percent ("Restoring your previous version... {0}%" -f $percent)
        }
        try {
            $item = $journal[$i]
            $target = Resolve-Child $installRoot $item.Path
            if ($item.Operation -eq 'Delete' -and (Test-Path -LiteralPath $target -PathType Leaf)) { continue }
            if ($item.Existed) {
                [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target))
                if ($item.Path -eq 'SoundType.exe') { Copy-ExecutableAtomically (Resolve-Child $backupRoot $item.Path) $target }
                else { Copy-Item -LiteralPath (Resolve-Child $backupRoot $item.Path) -Destination $target -Force }
            }
            elseif (Test-Path -LiteralPath $target -PathType Leaf) { Remove-Item -LiteralPath $target -Force }
        } catch { $restored = $false }
    }
    "Update failed: $failure`nRollback successful: $restored`nBackup: $backupRoot" | Set-Content -LiteralPath (Join-Path $workRoot 'install.log')
    if ($processExited) {
        $message = if ($restored) { 'The update could not be installed. Your previous version was restored. Please try again.' } else { "The update could not be installed or fully restored. Your backup is at $backupRoot." }
        Write-Result $false $restored $message
    }
    Release-Instance
    if ($restored -and $processExited -and -not $NoRestart) { Start-Process -FilePath (Join-Path $installRoot 'SoundType.exe') -WorkingDirectory $installRoot -WindowStyle Normal }
    exit 1
} finally {
    if ($installWindow) { $installWindow.Close(); $installWindow.Dispose() }
    Release-Instance
    if ($instanceMutex) { $instanceMutex.Dispose() }
}
