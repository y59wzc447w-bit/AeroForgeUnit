param(
    [Parameter(Mandatory = $true)][string]$ZipPath,
    [Parameter(Mandatory = $true)][string]$InstallDir,
    [Parameter(Mandatory = $true)][string]$ExePath,
    [Parameter(Mandatory = $true)][int]$ProcessId
)

$ErrorActionPreference = 'Stop'

function Show-UpdateError([string]$Message) {
    try {
        Add-Type -AssemblyName System.Windows.Forms
        [System.Windows.Forms.MessageBox]::Show(
            $Message,
            'AeroForge — обновление',
            [System.Windows.Forms.MessageBoxButtons]::OK,
            [System.Windows.Forms.MessageBoxIcon]::Error
        ) | Out-Null
    }
    catch {
        Write-Error $Message
    }
}

function Quote-WindowsArgument([string]$Value) {
    return '"' + ($Value -replace '"', '\"') + '"'
}

try {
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
    }
    catch {
        $argumentLine = '-NoLogo -NoProfile -ExecutionPolicy Bypass -File ' +
            (Quote-WindowsArgument $PSCommandPath) +
            ' -ZipPath ' + (Quote-WindowsArgument $ZipPath) +
            ' -InstallDir ' + (Quote-WindowsArgument $InstallDir) +
            ' -ExePath ' + (Quote-WindowsArgument $ExePath) +
            ' -ProcessId ' + $ProcessId
        Start-Process -FilePath 'powershell.exe' -Verb RunAs -ArgumentList $argumentLine | Out-Null
        exit 0
    }

    # The player must fully exit before its executable and Data folder are replaced.
    while (Get-Process -Id $ProcessId -ErrorAction SilentlyContinue) {
        Start-Sleep -Seconds 1
    }

    $stageDir = Join-Path $env:TEMP ('AeroForgeUpdate-' + [guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $stageDir -Force | Out-Null
    Expand-Archive -LiteralPath $ZipPath -DestinationPath $stageDir -Force

    $stagedExe = Join-Path $stageDir 'AeroForge.exe'
    if (-not (Test-Path -LiteralPath $stagedExe -PathType Leaf)) {
        throw 'В архиве обновления отсутствует AeroForge.exe.'
    }

    # Robocopy merges the player folders into the existing installation and
    # handles nested Unity Data / Plugins directories reliably.
    # Keep the currently running updater script so Windows does not overwrite it.
    & robocopy.exe $stageDir $InstallDir /E /R:2 /W:1 /XF AeroForgeUpdater.ps1 | Out-Null
    if ($LASTEXITCODE -ge 8) {
        throw 'Не удалось скопировать файлы новой версии в папку игры.'
    }

    if (-not (Test-Path -LiteralPath $ExePath -PathType Leaf)) {
        throw 'Файл AeroForge.exe не появился после установки.'
    }

    Remove-Item -LiteralPath $ZipPath -Force -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath $stageDir -Recurse -Force -ErrorAction SilentlyContinue
    Start-Process -FilePath $ExePath -WorkingDirectory $InstallDir
}
catch {
    Show-UpdateError ('Не удалось установить обновление AeroForge.' +
        [Environment]::NewLine + $_.Exception.Message)
}
