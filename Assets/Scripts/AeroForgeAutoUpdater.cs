using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace AeroForge
{
    /// <summary>
    /// Checks the latest stable GitHub release and hands installation to a separate
    /// PowerShell process so the Windows player can close before its files are replaced.
    /// </summary>
    public sealed class AeroForgeAutoUpdater : MonoBehaviour
    {
        private const string ReleaseApiUrl =
            "https://api.github.com/repos/y59wzc447w-bit/AeroForgeUnit/releases/latest";
        private const string VersionFileUrl =
            "https://raw.githubusercontent.com/y59wzc447w-bit/AeroForgeUnit/main/VERSION";
        private const string ExpectedArchivePrefix = "AeroForge-v";
        private const string ExpectedArchiveSuffix = "-Windows-x64.zip";

        [Serializable]
        private sealed class GitHubRelease
        {
            public string tag_name;
            public string html_url;
            public bool draft;
            public bool prerelease;
            public ReleaseAsset[] assets;
        }

        [Serializable]
        private sealed class ReleaseAsset
        {
            public string name;
            public string browser_download_url;
        }

        public bool IsChecking { get; private set; }
        public bool IsDownloading { get; private set; }
        public bool UpdateAvailable { get; private set; }
        public string LatestVersion { get; private set; } = "";
        public string StatusMessage { get; private set; } = "Проверка обновлений при запуске...";

        private string downloadUrl;
        private string releasePageUrl;

        private void Start()
        {
            if (Application.platform == RuntimePlatform.WindowsPlayer)
                CheckForUpdates();
            else
                StatusMessage = "Автообновление доступно в Windows-сборке игры.";
        }

        public void CheckForUpdates()
        {
            if (Application.platform != RuntimePlatform.WindowsPlayer)
            {
                StatusMessage = "Автообновление доступно в Windows-сборке игры.";
                return;
            }

            if (IsChecking || IsDownloading) return;
            StartCoroutine(CheckForUpdatesRoutine());
        }

        private IEnumerator CheckForUpdatesRoutine()
        {
            IsChecking = true;
            UpdateAvailable = false;
            downloadUrl = null;
            LatestVersion = "";
            StatusMessage = "Проверяю наличие новой версии...";

            using (UnityWebRequest request = UnityWebRequest.Get(ReleaseApiUrl))
            {
                request.SetRequestHeader("User-Agent", "AeroForge-AutoUpdater");
                request.SetRequestHeader("Accept", "application/vnd.github+json");
                request.timeout = 25;
                yield return request.SendWebRequest();

                if (request.result != UnityWebRequest.Result.Success)
                {
                    long responseCode = request.responseCode;
                    if (responseCode == 404)
                        StatusMessage = "GitHub вернул 404: релиз не найден или репозиторий недоступен публично.";
                    else if (responseCode == 403)
                    {
                        yield return CheckForUpdatesFromVersionFile();
                        IsChecking = false;
                        yield break;
                    }
                    else if (responseCode > 0)
                        StatusMessage = "Ошибка проверки GitHub (HTTP " + responseCode + "): " + request.error;
                    else
                        StatusMessage = "Сетевая ошибка проверки обновлений: " + request.error;
                    IsChecking = false;
                    yield break;
                }

                GitHubRelease release = null;
                try
                {
                    release = JsonUtility.FromJson<GitHubRelease>(request.downloadHandler.text);
                }
                catch (Exception)
                {
                    // A malformed or changed GitHub response is handled as an unavailable update.
                }

                if (release == null || string.IsNullOrEmpty(release.tag_name) ||
                    release.draft || release.prerelease)
                {
                    StatusMessage = "Не удалось прочитать информацию о последнем релизе.";
                    IsChecking = false;
                    yield break;
                }

                Version latest;
                Version current;
                if (!TryParseVersion(release.tag_name, out latest) ||
                    !TryParseVersion(Application.version, out current))
                {
                    StatusMessage = "Не удалось сравнить версии игры.";
                    IsChecking = false;
                    yield break;
                }

                LatestVersion = latest.ToString();
                releasePageUrl = release.html_url;
                if (latest <= current)
                {
                    StatusMessage = "Установлена последняя версия v" + Application.version;
                    IsChecking = false;
                    yield break;
                }

                string expectedName = ExpectedArchivePrefix + LatestVersion + ExpectedArchiveSuffix;
                if (release.assets != null)
                {
                    foreach (ReleaseAsset asset in release.assets)
                    {
                        if (asset != null && string.Equals(asset.name, expectedName,
                            StringComparison.OrdinalIgnoreCase) &&
                            !string.IsNullOrEmpty(asset.browser_download_url))
                        {
                            downloadUrl = asset.browser_download_url;
                            break;
                        }
                    }
                }

                if (string.IsNullOrEmpty(downloadUrl))
                {
                    StatusMessage = "Найдена v" + LatestVersion +
                        ", но ZIP-архив релиза пока не опубликован.";
                    IsChecking = false;
                    yield break;
                }

                UpdateAvailable = true;
                StatusMessage = "Доступно обновление v" + LatestVersion + ".";
            }

            IsChecking = false;
        }

        private IEnumerator CheckForUpdatesFromVersionFile()
        {
            StatusMessage = "GitHub API ограничил запросы. Проверяю резервный источник...";
            using (UnityWebRequest request = UnityWebRequest.Get(VersionFileUrl))
            {
                request.SetRequestHeader("User-Agent", "AeroForge-AutoUpdater");
                request.timeout = 25;
                yield return request.SendWebRequest();

                if (request.result != UnityWebRequest.Result.Success)
                {
                    StatusMessage = "Не удалось проверить обновления через GitHub API или резервный источник: " +
                        request.error;
                    yield break;
                }

                Version latest;
                Version current;
                if (!TryParseVersion(request.downloadHandler.text, out latest) ||
                    !TryParseVersion(Application.version, out current))
                {
                    StatusMessage = "Резервный источник вернул некорректную версию.";
                    yield break;
                }

                LatestVersion = latest.ToString();
                if (latest <= current)
                {
                    StatusMessage = "Установлена последняя версия v" + Application.version;
                    yield break;
                }

                string expectedName = ExpectedArchivePrefix + LatestVersion + ExpectedArchiveSuffix;
                string candidateUrl = "https://github.com/y59wzc447w-bit/AeroForgeUnit/releases/download/v" +
                    LatestVersion + "/" + expectedName;

                using (UnityWebRequest assetCheck = UnityWebRequest.Head(candidateUrl))
                {
                    assetCheck.timeout = 25;
                    assetCheck.redirectLimit = 10;
                    yield return assetCheck.SendWebRequest();
                    if (assetCheck.result != UnityWebRequest.Result.Success)
                    {
                        StatusMessage = "Найдена v" + LatestVersion +
                            ", но ZIP ещё не опубликован или недоступен (резервная проверка).";
                        yield break;
                    }
                }

                downloadUrl = candidateUrl;
                releasePageUrl = "https://github.com/y59wzc447w-bit/AeroForgeUnit/releases/tag/v" +
                    LatestVersion;
                UpdateAvailable = true;
                StatusMessage = "Доступно обновление v" + LatestVersion +
                    " (резервный источник GitHub).";
            }
        }

        public void DownloadAndInstall()
        {
            if (!UpdateAvailable || IsDownloading || IsChecking) return;
            if (Application.platform != RuntimePlatform.WindowsPlayer)
            {
                StatusMessage = "Установка обновлений поддерживается в Windows-сборке.";
                return;
            }

            StartCoroutine(DownloadAndInstallRoutine());
        }

        private IEnumerator DownloadAndInstallRoutine()
        {
            IsDownloading = true;
            StatusMessage = "Скачиваю AeroForge v" + LatestVersion + "...";

            byte[] archiveBytes = null;
            using (UnityWebRequest request = UnityWebRequest.Get(downloadUrl))
            {
                request.downloadHandler = new DownloadHandlerBuffer();
                request.timeout = 600;
                yield return request.SendWebRequest();

                if (request.result != UnityWebRequest.Result.Success ||
                    request.downloadHandler == null ||
                    request.downloadHandler.data == null ||
                    request.downloadHandler.data.Length < 1024)
                {
                    if (request.responseCode > 0)
                        StatusMessage = "Ошибка скачивания (HTTP " + request.responseCode + "): " + request.error;
                    else
                        StatusMessage = "Сетевая ошибка скачивания: " + request.error;
                    IsDownloading = false;
                    yield break;
                }

                archiveBytes = request.downloadHandler.data;
                WriteUpdaterLog("Downloaded v" + LatestVersion + " archive (" +
                    archiveBytes.Length + " bytes).");
            }

            string installDirectory = Directory.GetParent(Application.dataPath).FullName;
            string executablePath = Path.Combine(installDirectory, "AeroForge.exe");
            string versionedUpdaterPath = Path.Combine(installDirectory,
                "AeroForgeUpdater-v" + Application.version + ".ps1");
            string legacyUpdaterPath = Path.Combine(installDirectory, "AeroForgeUpdater.ps1");
            string updaterScriptPath = versionedUpdaterPath;

            // Builds released before v0.6.13 only shipped the unversioned script.
            // Keep them upgradeable; the next package installs the versioned script.
            if (!File.Exists(updaterScriptPath) && File.Exists(legacyUpdaterPath))
            {
                updaterScriptPath = legacyUpdaterPath;
                WriteUpdaterLog("Using legacy updater script for game v" + Application.version + ".");
            }

            if (!File.Exists(executablePath) || !File.Exists(updaterScriptPath))
            {
                StatusMessage = "В этой установке нет совместимого установщика. Один раз установи ZIP вручную.";
                WriteUpdaterLog("Updater script missing. Checked: " + versionedUpdaterPath +
                    " and " + legacyUpdaterPath);
                IsDownloading = false;
                yield break;
            }

            string archivePath = Path.Combine(Application.temporaryCachePath,
                "AeroForgeUpdate-" + LatestVersion + ".zip");

            try
            {
                Directory.CreateDirectory(Application.temporaryCachePath);
                File.WriteAllBytes(archivePath, archiveBytes);

                string updaterLaunchPath = Path.Combine(Application.temporaryCachePath,
                "AeroForgeUpdater-" + Application.version + "-" +
                Guid.NewGuid().ToString("N") + ".ps1");

            try
            {
                Directory.CreateDirectory(Application.temporaryCachePath);

                // Windows PowerShell 5.1 reads UTF-8 scripts without a BOM as ANSI.
                // Re-encode the staged copy with a UTF-8 BOM so Cyrillic messages and
                // quoted strings are parsed correctly on every Windows locale.
                string updaterScriptContents = File.ReadAllText(updaterScriptPath, Encoding.UTF8);
                File.WriteAllText(updaterLaunchPath, updaterScriptContents, new UTF8Encoding(true));

                byte[] encodingSignature = new byte[3];
                using (FileStream stagedScript = new FileStream(
                    updaterLaunchPath, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    if (stagedScript.Read(encodingSignature, 0, encodingSignature.Length) != 3 ||
                        encodingSignature[0] != 0xEF ||
                        encodingSignature[1] != 0xBB ||
                        encodingSignature[2] != 0xBF)
                    {
                        throw new InvalidDataException(
                            "The staged PowerShell updater is not UTF-8 with BOM.");
                    }
                }

                WriteUpdaterLog("Staged PowerShell updater as UTF-8 with BOM: " + updaterLaunchPath);
            }
            catch (Exception exception)
            {
                StatusMessage = "Не удалось подготовить установщик обновления: " + exception.Message;
                WriteUpdaterLog("Failed to stage updater script: " + exception);
                IsDownloading = false;
                yield break;
            }

                string powershellOutputLog = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "AeroForge", "Updater-PowerShell.log");
                Directory.CreateDirectory(Path.GetDirectoryName(powershellOutputLog));

                int gameProcessId = Process.GetCurrentProcess().Id;
                // EncodedCommand avoids Windows command-line quoting issues for paths containing
                // spaces, Cyrillic characters or mixed slash styles.
                string bootstrapCommand =
                    "$ErrorActionPreference = 'Stop'; " +
                    "$logPath = " + QuotePowerShellLiteral(powershellOutputLog) + "; " +
                    "try { " +
                    "Add-Content -LiteralPath $logPath -Value ('[' + (Get-Date -Format 'yyyy-MM-dd HH:mm:ss') + '] PowerShell bootstrap entered.'); " +
                    "& " + QuotePowerShellLiteral(updaterLaunchPath) +
                    " -ZipPath " + QuotePowerShellLiteral(archivePath) +
                    " -InstallDir " + QuotePowerShellLiteral(installDirectory) +
                    " -ExePath " + QuotePowerShellLiteral(executablePath) +
                    " -ProcessId " + gameProcessId +
                    " *>> $logPath; " +
                    "Add-Content -LiteralPath $logPath -Value ('[' + (Get-Date -Format 'yyyy-MM-dd HH:mm:ss') + '] PowerShell bootstrap finished.'); " +
                    "} catch { " +
                    "Add-Content -LiteralPath $logPath -Value ('[' + (Get-Date -Format 'yyyy-MM-dd HH:mm:ss') + '] BOOTSTRAP ERROR: ' + ($_ | Out-String).Trim()); " +
                    "exit 1; }";
                string encodedCommand = Convert.ToBase64String(Encoding.Unicode.GetBytes(bootstrapCommand));

                ProcessStartInfo startInfo = new ProcessStartInfo
                {
                    FileName = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.System),
                        "WindowsPowerShell", "v1.0", "powershell.exe"),
                    Arguments = "-NoLogo -NoProfile -NonInteractive -ExecutionPolicy Bypass -WindowStyle Hidden -EncodedCommand " +
                        encodedCommand,
                    WorkingDirectory = installDirectory,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };

                WriteUpdaterLog("Launching PowerShell updater from temp: " + updaterLaunchPath);
                WriteUpdaterLog("PowerShell diagnostics will be written to: " + powershellOutputLog);
                Process updaterProcess = Process.Start(startInfo);
                if (updaterProcess == null)
                    throw new InvalidOperationException("Не удалось запустить установщик обновления.");

                WriteUpdaterLog("PowerShell updater process created. PID=" + updaterProcess.Id +
                    "; game PID=" + gameProcessId);
                StatusMessage = "Обновление скачано. Закрываю игру и устанавливаю файлы...";
                IsDownloading = false;
                Application.Quit();
            }
            catch (Exception exception)
            {
                WriteUpdaterLog("Failed to start installer: " + exception);
                StatusMessage = "Не удалось запустить установку: " + exception.Message;
                IsDownloading = false;
            }
        }


        private static void WriteUpdaterLog(string message)
        {
            try
            {
                string directory = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "AeroForge");
                Directory.CreateDirectory(directory);
                string path = Path.Combine(directory, "Updater.log");
                File.AppendAllText(path, "[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") +
                    "] " + message + Environment.NewLine);
            }
            catch
            {
                // Diagnostics must never block the game or an update.
            }
        }

        private static bool TryParseVersion(string value, out Version version)
        {
            string normalized = (value ?? "").Trim();
            if (normalized.StartsWith("v", StringComparison.OrdinalIgnoreCase))
                normalized = normalized.Substring(1);
            return Version.TryParse(normalized, out version);
        }

        private static string QuotePowerShellLiteral(string value)
        {
            return "'" + (value ?? "").Replace("'", "''") + "'";
        }
    }
}
