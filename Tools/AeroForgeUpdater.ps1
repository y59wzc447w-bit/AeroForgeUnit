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

    # Copy the new player and all its data. Keep the currently running updater
    # script in place so Windows never needs to overwrite an executing script.
    Get-ChildItem -LiteralPath $stageDir -Force | ForEach-Object {
        if ($_.Name -ne 'AeroForgeUpdater.ps1') {
            Copy-Item -LiteralPath $_.FullName -Destination $InstallDir -Recurse -Force
        }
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
