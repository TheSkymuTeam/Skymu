/*==========================================================*/
// Copyright © The Skymu Team and other contributors.
// For any inquiries or concerns, email contact@skymu.app.
/*==========================================================*/
// Modification or redistribution of this code is governed
// by the terms set out in the GNU GPL 2.0 or later.
/*==========================================================*/
// License: https://www.skymu.app/licenses/gpl-2.0
// SPDX-License-Identifier: GPL-2.0-or-later
/*==========================================================*/

using Avalonia.Controls;
using Skymu.Managers.Settings;
using Skymu.Versioning;
using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using static System.String;
using Skymu.Avalonia;

namespace Skymu.Forms.Pages
{
    public partial class Updater : UserControl
    {
        private CancellationTokenSource _cts;
        private readonly string brand = SettingsManager.BrandingName;
        private updateInfo? update_info;
        private SkinnedWindow window;

        internal struct updateInfo
        {
            public bool status;
            public string[] urls;
            public BuildInfo info;
            // changelog, error log
            public string log;
        }

        public Updater(bool manual = false)
        {
            InitializeComponent();
            UpdateHandler(manual);
        }

        public async void UpdateHandler(bool manual, SkinnedWindow exwin = null)
        {
            if (!SettingsManager.CheckUpdates) return;

            update_info = await GetUpdateInfo();

            string versionString = update_info?.info?.GetVersionString();

            bool skipped = !IsNullOrEmpty(SettingsManager.SkippedVersion)
                && versionString == SettingsManager.SkippedVersion;

            if (update_info != null && (manual || (!skipped)))
            {
                if (exwin != null) window = exwin;
                else window = new SkinnedWindow(this);
                window.Width = 518;
                window.Height = 394;
                window.SizeToContent = SizeToContent.Manual;
                window.Title = brand + "™ - " + Universal.Lang["sF_UPGRADE_FRM_CAPTION"];
                window.ButtonRightAction = () => window.Close();

                if (update_info?.status == false) // error when checking for update
                {
                    if (!manual)
                    {
                        window.Close();
                        return;
                    }
                    window.HeaderIcon = SkinnedWindow.IconType.PackageWarning;
                    window.HeaderText = Universal.Lang["sF_UPGRADE_CHECK_FAILED_HEADER"];
                    window.ButtonLeftText = Universal.Lang["sF_UPGRADE_BTN_RETRY"];
                    window.ButtonRightText = Universal.Lang["sF_UPGRADE_BTN_CANCEL"];
                    window.ButtonLeftAction = () => UpdateHandler(true, window);
                    Description.Text =
                        Universal.Lang["sF_UPGRADE_CHECK_FAILED"] + "\n\n" + update_info?.log;
                }
                else // update is available
                {
                    string name = "v" + update_info?.info.GetVersionString() + " " + update_info?.info.GetCodeName();
                    if (update_info?.info.IsBeta == true)
                    {
                        name += "Beta " + update_info?.info.BetaNumber;
                    }
                    window.HeaderIcon = SkinnedWindow.IconType.PackageCheckmark;
                    window.HeaderText =
                        Universal.Lang["sF_UPGRADE_FRM_CAPTION"] + " available: " + name;
                    window.ButtonLeftText = Universal.Lang["sF_UPGRADE_BTN_DOWNLOAD"];
                    window.ButtonLeftAction = () => InitiateUpdate();
                    window.ButtonMiddleText = Universal.Lang["sZAPBUTTON_SKIPVERSION"];
                    window.ButtonMiddleEnabled = true;
                    window.ButtonMiddleAction = () => { SkipUpdate(update_info?.info.GetVersionString()); window.Close(); };
                    window.ButtonRightText = Universal.Lang["sF_UPGRADE_BTN_DECIDELATER"];
                    Description.Text = Universal.Lang["sF_UPGRADE_NORMAL_TEXT1"];
                    string changelog = update_info?.log;
                    if (!string.IsNullOrEmpty(changelog))
                    {
                        changelog = changelog.Replace("*", "•");
                        Description.Text += Environment.NewLine + Environment.NewLine + changelog;
                    }
                }

                window.ShowDialog(AvaloniaHelpers.GetMainWindow()); // show window as dialog
            } // not up to date, must show window
            else // up to date, show dialog
            {
                if (manual)
                    new Dialog(
                        SkinnedWindow.IconType.PackageCheckmark,
                        Universal.Lang["sF_UPGRADE_UPTODATE"],
                        Universal.Lang["sF_UPGRADE_UPTODATE_CAPTION"],
                        "Updater"
                    ).Show();
            }
        }

        public void UpdateError(string error)
        {
            window.HeaderIcon = SkinnedWindow.IconType.PackageWarning;
            window.HeaderText = Universal.Lang["sF_UPGRADE_FAILED_CAPTION"];
            window.ButtonLeftText = Universal.Lang["sF_UPGRADE_BTN_RETRY"];
            window.ButtonRightText = Universal.Lang["sF_UPGRADE_BTN_CANCEL"];
            window.ButtonLeftAction = () => InitiateUpdate();
            Description.Text = Universal.Lang["sF_UPGRADE_FAILED_TEXT1"] + "\n\n" + error + "\n\n" + "You should probably try going to skymu.app/download to get the update.";
            ProgressGrid.IsVisible = false;
        }

        private static void MakeExecutableIfNeeded(string file_path)
        {
#if NET7_0_OR_GREATER
    try
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux)
            && file_path.EndsWith(".appimage", StringComparison.OrdinalIgnoreCase))
        {
            File.SetUnixFileMode(
                file_path,
                UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
            );
        }
    }
    catch
    {
    }
#endif
        }

        public void UpdateComplete(string file_path)
        {
            MakeExecutableIfNeeded(file_path);

            if (window.IsVisible == false)
                window.Show();
            window.HeaderText = "Download complete";
            window.ButtonLeftText = Universal.Lang["sZAPBUTTON_OPENFILE"];
            window.ButtonRightText = Universal.Lang["sSKYACCESS_DLG_BTN_CLOSE"];
            window.ButtonLeftAction = () =>
            {
                try
                {
                    Universal.OpenURL(file_path);
                }
                catch (Exception ex)
                {
                    new Dialog(
                        SkinnedWindow.IconType.PackageWarning,
                        ex.Message,
                        "Cannot open file",
                        "Updater"
                    ).Show();
                }
                window.Close();
                return;
            };
            UpdateStatusText.Text = Universal.Lang.Format(
                "sF_UPGRADE_DOWNLOAD_PROGRESS",
                100,
                new TimeSpan(0).ToString(@"hh\:mm\:ss"),
                0
            );
            Description.Text = "The installer has been saved to your Downloads folder.";
            ProgBar.Value = 100;
        }

        private static string[] GetPlatformExtensions()
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                return new[] { ".exe", ".msi" };
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
                return new[] { ".appimage" };
            if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
                return new[] { ".dmg", ".pkg" };
            return null;
        }

        private static bool ContainsAny(string text, params string[] values)
        {
            foreach (string value in values)
                if (text.Contains(value, StringComparison.Ordinal))
                    return true;
            return false;
        }

        private static Architecture? DetectArchitecture(string fileName)
        {
            string name = fileName.ToLowerInvariant()
                .Replace("_", "").Replace("-", "").Replace(" ", "").Replace(".", "");

            if (ContainsAny(name, "x8664", "x64", "amd64", "intel"))
                return Architecture.X64;
            if (ContainsAny(name, "arm64", "aarch64", "applesilicon"))
                return Architecture.Arm64;
            if (ContainsAny(name, "x86", "i386", "i686", "win32"))
                return Architecture.X86;

            return null;
        }

        private static string FindPlatformDownloadUrl(string[] urls)
        {
            string[] extensions = GetPlatformExtensions();
            Architecture current = RuntimeInformation.OSArchitecture;

            if (extensions == null || urls == null)
                return null;

            foreach (string url in urls)
            {
                if (IsNullOrWhiteSpace(url))
                    continue;

                string assetName = Path.GetFileName(new Uri(url).LocalPath).ToLowerInvariant();

                bool extensionMatches = false;
                foreach (string ext in extensions)
                {
                    if (assetName.EndsWith(ext, StringComparison.Ordinal))
                    {
                        extensionMatches = true;
                        break;
                    }
                }
                if (!extensionMatches)
                    continue;

                if (DetectArchitecture(assetName) == current)
                    return url;
            }

            return null;
        }

        public async void InitiateUpdate()
        {
            window.HeaderIcon = SkinnedWindow.IconType.PackageStar;
            window.HeaderText = Universal.Lang["sF_UPGRADE_DOWNLOAD_CAPTION"];
            window.ButtonLeftText = Universal.Lang["sF_UPGRADE_BTN_HIDE"];
            window.ButtonRightText = Universal.Lang["sF_UPGRADE_BTN_CANCEL"];
            window.ButtonLeftAction = () => window.Hide();
            window.ButtonMiddleEnabled = false;
            Description.Text = Universal.Lang["sF_UPGRADE_DOWNLOAD_TEXT"];
            UpdateStatusText.Text = Universal.Lang["sF_UPGRADE_INIT"];
            ProgressGrid.IsVisible = true;

            window.Closing += (s, e) =>
            {
                _cts?.Cancel();
            };

            try
            {
                string downloadUrl = FindPlatformDownloadUrl(update_info?.urls);

                if (IsNullOrWhiteSpace(downloadUrl))
                {
                    UpdateError(
                        "No download was found for your platform ("
                            + RuntimeInformation.OSDescription
                            + ", "
                            + RuntimeInformation.OSArchitecture
                            + ") in this release."
                    );
                    return;
                }

                string downloadsFolder = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                    "Downloads"
                );

                if (!Directory.Exists(downloadsFolder))
                    Directory.CreateDirectory(downloadsFolder);

                string fileName = Path.GetFileName(new Uri(downloadUrl).LocalPath);
                string filePath = Path.Combine(downloadsFolder, fileName);

                _cts = new CancellationTokenSource();

                using (
                    HttpResponseMessage response = await Universal.SkymuHttpClient.GetAsync(
                        downloadUrl,
                        HttpCompletionOption.ResponseHeadersRead,
                        _cts.Token
                    )
                )
                {
                    response.EnsureSuccessStatusCode();

                    int totalFileSize = (int)(response.Content.Headers.ContentLength ?? 0);
                    ProgBar.Minimum = 0;
                    ProgBar.Maximum = 100;

                    using (var stream = await response.Content.ReadAsStreamAsync())
                    using (
                        var fs = new FileStream(
                            filePath,
                            FileMode.Create,
                            FileAccess.Write,
                            FileShare.None
                        )
                    )
                    {
                        byte[] buffer = new byte[81920];
                        long totalRead = 0;
                        int read;
                        var stopwatch = System.Diagnostics.Stopwatch.StartNew();

                        FileSize.IsVisible = true;
                        FileSize.Text = Universal.Lang.Format(
                            "sF_UPGRADE_DOWNLOAD_FILESIZE",
                            (int)Math.Round(totalFileSize / 1024.0)
                        );

                        while (
                            (read = await stream.ReadAsync(buffer, 0, buffer.Length, _cts.Token))
                            > 0
                        )
                        {
                            await fs.WriteAsync(buffer, 0, read);
                            totalRead += read;

                            if (totalFileSize > 0)
                            {
                                int percent = (int)
                                    Math.Round((double)totalRead * 100 / totalFileSize);
                                ProgBar.Value = percent;

                                int kbPerSec = (int)
                                    Math.Round(totalRead / 1024.0 / stopwatch.Elapsed.TotalSeconds);

                                double bytesRemaining = totalFileSize - totalRead;
                                TimeSpan eta = TimeSpan.FromSeconds(
                                    bytesRemaining / (totalRead / stopwatch.Elapsed.TotalSeconds)
                                );

                                UpdateStatusText.Text = Universal.Lang.Format(
                                    "sF_UPGRADE_DOWNLOAD_PROGRESS",
                                    percent,
                                    eta.ToString(@"hh\:mm\:ss"),
                                    kbPerSec
                                );
                            }
                        }
                    }
                }

                UpdateComplete(filePath);
            }
            catch (Exception ex)
            {
                UpdateError(ex.Message);
            }
        }

        internal static async Task<updateInfo?> GetUpdateInfo()
        {
            try
            {
                using (HttpResponseMessage response = await Universal.SkymuHttpClient.GetAsync(Universal.GITHUB_RELEASES_URL))
                {
                    if (!response.IsSuccessStatusCode)
                        return null;

                    string json = await response.Content.ReadAsStringAsync();

                    using (JsonDocument doc = JsonDocument.Parse(json))
                    {
                        string latestTag = doc
                            .RootElement.GetProperty("tag_name")
                            .GetString();

                        // abort: the latest build's tag is empty or invalid
                        if (string.IsNullOrWhiteSpace(latestTag) || !VersionTools.Validate(latestTag))
                            return null;

                        string releaseName = doc.RootElement.GetProperty("name").GetString() ?? string.Empty;
                        BuildInfo latest_build = new BuildInfo(latestTag, ExtractCodeName(releaseName));

                        // abort: the latest build is a beta build and we have disabled updating from the beta branch
                        if (latest_build.IsBeta && !SettingsManager.AllowBetaBuildUpdates)
                            return null;

                        // abort: the build we are updating to is not newer than the build installed
                        if (!latest_build.IsNewerThan(Universal.BUILD_INFO))
                            return null;

                        string changelog =
                            doc.RootElement.GetProperty("body").GetString() ?? string.Empty;

                        JsonElement assets = doc.RootElement.GetProperty("assets");
                        List<string> urls = new List<string>();

                        foreach (JsonElement asset in assets.EnumerateArray())
                        {
                            if (asset.TryGetProperty("browser_download_url", out JsonElement urlElement))
                            {
                                string downloadUrl = urlElement.GetString();
                                if (!IsNullOrEmpty(downloadUrl))
                                    urls.Add(downloadUrl);
                            }
                        }

                        return new updateInfo
                        {
                            status = true,
                            urls = urls.ToArray(),
                            info = latest_build,
                            log = changelog
                        };
                    }
                }
            }
            catch (Exception ex)
            {
                return new updateInfo
                {
                    status = false,
                    log = ex.Message,
                };
            }
        }

        private static string ExtractCodeName(string releaseName)
        {
            char[] quotes = { '"', '\u201C', '\u201D' };

            int start = releaseName.IndexOfAny(quotes);
            if (start >= 0)
            {
                int end = releaseName.IndexOfAny(quotes, start + 1);
                if (end > start)
                {
                    string quoted = releaseName.Substring(start + 1, end - start - 1).Trim();
                    return quoted.Length > 0 ? quoted : "(invalid codename)";
                }
            }

            return releaseName.Length > 2 ? releaseName : "(invalid codename)";
        }

        internal static void SkipUpdate(string tag)
        {
            SettingsManager.SkippedVersion = tag;
            SettingsManager.Save();
        }
    }
}