param(
    [Parameter(Mandatory = $true)][string]$ZipPath,
    [Parameter(Mandatory = $true)][string]$InstallDir,
    [Parameter(Mandatory = $true)][string]$ExePath,
    [Parameter(Mandatory = $true)][int]$ProcessId
)

$ErrorActionPreference = 'Stop'
$logDirectory = Join-Path $env:LOCALAPPDATA 'AeroForge'
$logPath = Join-Path $logDirectory 'Updater.log'

function Write-UpdateLog([string]$Message) {
    try {
        if (-not (Test-Path -LiteralPath $logDirectory -PathType Container)) {
            New-Item -ItemType Directory -Path $logDirectory -Force | Out-Null
        }
        Add-Content -LiteralPath $logPath -Value ("[{0}] {1}" -f (Get-Date -Format 'yyyy-MM-dd HH:mm:ss'), $Message)
    }
    catch {
        # Logging must never interrupt the updater.
    }
}

function Show-UpdateError([string]$Message) {
    Write-UpdateLog ("ERROR: " + $Message)
    try {
        Add-Type -AssemblyName System.Windows.Forms
        [System.Windows.Forms.MessageBox]::Show(
            $Message + [Environment]::NewLine + [Environment]::NewLine +
                ('Журнал: ' + $logPath),
            'AeroForge — обновление',
            [System.Windows.Forms.MessageBoxButtons]::OK,
            [System.Windows.Forms.MessageBoxIcon]::Error
        ) | Out-Null
    }
    catch {
        Write-UpdateLog ("Could not show error dialog: " + $_.Exception.Message)
    }
}

# Windows file paths cannot contain double quotes, so quote paths without
# prepending a backslash (which would corrupt the command-line arguments).
function Quote-WindowsArgument([string]$Value) {
    return '"' + $Value + '"'
}

try {
    Write-UpdateLog ("Updater started. ZIP={0}; InstallDir={1}; PID={2}" -f $ZipPath, $InstallDir, $ProcessId)

    if (-not (Test-Path -LiteralPath $ZipPath -PathType Leaf)) {
        throw 'Архив обновления не найден.'
    }
    if (-not (Test-Path -LiteralPath $InstallDir -PathType Container)) {
        throw 'Папка установки AeroForge не найдена.'
    }

    # Request elevation only when the game is installed in a protected folder.
    $probePath = Join-Path $InstallDir ('.aeroforge-write-test-' + [guid]::NewGuid().ToString('N'))
    try {
        [System.IO.File]::WriteAllText($probePath, 'ok')
        Remove-Item -LiteralPath $probePath -Force
        Write-UpdateLog 'Installation folder is writable without elevation.'
    }
    catch {
        Write-UpdateLog 'Installation folder is protected; requesting administrator permission.'
        $argumentLine = '-NoLogo -NoProfile -ExecutionPolicy Bypass -File ' +
            (Quote-WindowsArgument $PSCommandPath) +
            ' -ZipPath ' + (Quote-WindowsArgument $ZipPath) +
            ' -InstallDir ' + (Quote-WindowsArgument $InstallDir) +
            ' -ExePath ' + (Quote-WindowsArgument $ExePath) +
            ' -ProcessId ' + $ProcessId
        $elevatedProcess = Start-Process -FilePath 'powershell.exe' -Verb RunAs -ArgumentList $argumentLine -PassThru
        Write-UpdateLog ("Elevated installer launched. PID={0}" -f $elevatedProcess.Id)
        exit 0
    }

    Write-UpdateLog 'Waiting for the game process to exit.'
    while (Get-Process -Id $ProcessId -ErrorAction SilentlyContinue) {
        Start-Sleep -Seconds 1
    }
    Write-UpdateLog 'Game process exited.'

    $stageDir = Join-Path $env:TEMP ('AeroForgeUpdate-' + [guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $stageDir -Force | Out-Null
    Write-UpdateLog ("Extracting update to {0}" -f $stageDir)
    Expand-Archive -LiteralPath $ZipPath -DestinationPath $stageDir -Force

    $stagedExe = Join-Path $stageDir 'AeroForge.exe'
    if (-not (Test-Path -LiteralPath $stagedExe -PathType Leaf)) {
        throw 'В архиве обновления отсутствует AeroForge.exe.'
    }

    Write-UpdateLog 'Copying updated game files.'
    & robocopy.exe $stageDir $InstallDir /E /R:2 /W:1 | Out-Null
    $copyExitCode = $LASTEXITCODE
    Write-UpdateLog ("Robocopy exit code: {0}" -f $copyExitCode)
    if ($copyExitCode -ge 8) {
        throw 'Не удалось скопировать файлы новой версии в папку игры.'
    }

    if (-not (Test-Path -LiteralPath $ExePath -PathType Leaf)) {
        throw 'Файл AeroForge.exe не появился после установки.'
    }
    $installedUpdater = Get-ChildItem -LiteralPath $InstallDir -Filter 'AeroForgeUpdater-v*.ps1' -File |
        Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if ($null -eq $installedUpdater) {
        throw 'Не удалось установить версионный скрипт автообновления.'
    }
    Write-UpdateLog ("Installed updater script: {0}" -f $installedUpdater.Name)

    Remove-Item -LiteralPath $ZipPath -Force -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath $stageDir -Recurse -Force -ErrorAction SilentlyContinue
    Write-UpdateLog 'Update installed successfully. Restarting AeroForge.'
    Start-Process -FilePath $ExePath -WorkingDirectory $InstallDir
}
catch {
    Show-UpdateError ('Не удалось установить обновление AeroForge.' +
        [Environment]::NewLine + $_.Exception.Message)
}
