/*==========================================================*/
// Copyright c The Skymu Team and other contributors.
// For any inquiries or concerns, email contact@skymu.app.
/*==========================================================*/
// Modification or redistribution of this code is governed
// by the terms set out in the GNU GPL 2.0 or later.
/*==========================================================*/
// License: https://www.skymu.app/licenses/gpl-2.0
// SPDX-License-Identifier: GPL-2.0-or-later
/*==========================================================*/

using Avalonia.Controls;
using Avalonia.Interactivity;
using Skymu.Avalonia;
using Skymu.Forms;
using Skymu.Managers.Settings;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace Skymu.Forms.Pages
{
    public partial class Userlist : UserControl
    {
        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
        };

        private bool _isLoading;

        public Userlist()
        {
            InitializeComponent();
            Loaded += Userlist_Loaded;
        }

        public static void Open()
        {
            Userlist page = new Userlist();
            SkinnedWindow frame = new SkinnedWindow(page)
            {
                HeaderIcon = SkinnedWindow.IconType.ContactSearch,
                HeaderText = "List of online Skymu users",
                Title = SettingsManager.BrandingName + " - User List",
                MaxWidth = 600
            };

            frame.ButtonRightText = Universal.Lang?["sZAPBUTTON_CLOSE"] ?? "Close";
            frame.ButtonRightAction = () => frame.Close();
            frame.ButtonMiddleEnabled = false;
            frame.ButtonEdgeLeftEnabled = false;

            frame.ButtonLeftEnabled = true;
            frame.ButtonLeftText = "Refresh data";
            frame.ButtonLeftAction = () => page.Refresh();

            AvaloniaHelpers.PresentSkinnedWindow(frame);
        }

        private async void Userlist_Loaded(object sender, RoutedEventArgs e)
        {
            await LoadUsersAsync();
        }

        public async void Refresh()
        {
            await LoadUsersAsync();
        }

        public async Task LoadUsersAsync()
        {
            if (_isLoading)
                return;

            _isLoading = true;
            ShowLoading();

            try
            {
                if (SettingsManager.DisableSWS)
                    throw new InvalidOperationException($"{Universal.NAME} Web Services are disabled. To enable them, go to Settings and check the 'Enable {Universal.NAME} Web Services' option.");

                using Stream stream = await Universal.SkymuHttpClient.GetStreamAsync(Universal.SKYMU_WEBSERVICES_DIRECTORY + "list");
                UserlistResponse response = await JsonSerializer.DeserializeAsync<UserlistResponse>(stream, JsonOptions);

                IReadOnlyList<UserlistUser> users = response?.Users ?? new List<UserlistUser>();

                UserList.ItemsSource = users;
                DescriptionText.Text =
                    $"This is a list of people logged in to the {Universal.NAME} client at any given time. There are currently {(response?.OnlineCount ?? users.Count).ToString(CultureInfo.InvariantCulture)} " +
                    $"users online. The list is fetched live from the {Universal.NAME} user directory and can be refreshed at any time.";

                ShowResults();
            }
            catch (Exception ex)
            {
                ShowError(ex.Message);
            }
            finally
            {
                _isLoading = false;
            }
        }

        private void ShowLoading()
        {
            LoadingPanel.IsVisible = true;
            ResultsScroller.IsVisible = false;
            ErrorText.IsVisible = false;
        }

        private void ShowResults()
        {
            LoadingPanel.IsVisible = false;
            ResultsScroller.IsVisible = true;
            ErrorText.IsVisible = false;
        }

        private void ShowError(string message)
        {
            LoadingPanel.IsVisible = false;
            ResultsScroller.IsVisible = false;
            ErrorText.Text = "Could not load user details." + (string.IsNullOrWhiteSpace(message) ? string.Empty : " " + message);
            ErrorText.IsVisible = true;
        }

        private static string FormatTimestamp(double? timestamp)
        {
            if (timestamp == null)
                return "unknown";

            try
            {
                return DateTimeOffset.FromUnixTimeMilliseconds((long)(timestamp.Value * 1000.0)).ToString("u", CultureInfo.InvariantCulture);
            }
            catch
            {
                return timestamp.Value.ToString(CultureInfo.InvariantCulture);
            }
        }

        public class UserlistResponse
        {
            [JsonPropertyName("online_count")]
            public int OnlineCount { get; set; }

            [JsonPropertyName("users")]
            public List<UserlistUser> Users { get; set; }

            [JsonPropertyName("timestamp")]
            public double? Timestamp { get; set; }
        }

        public class UserlistUser
        {
            [JsonPropertyName("display_name")]
            public string DisplayName { get; set; }

            [JsonPropertyName("username")]
            public string Username { get; set; }

            [JsonPropertyName("plugin")]
            public string Plugin { get; set; }

            [JsonPropertyName("skymu_build_codename")]
            public string SkymuBuildCodename { get; set; }

            [JsonPropertyName("skymu_build_version")]
            public string SkymuBuildVersion { get; set; }

            [JsonPropertyName("online")]
            public bool Online { get; set; }

            [JsonPropertyName("last_ping")]
            public long LastPing { get; set; }

            [JsonPropertyName("connected_at")]
            public long ConnectedAt { get; set; }
            public string UsernameDisplay => string.IsNullOrEmpty(Username) ? string.Empty : " (" + Username + ")";

            public string ConnectedForDisplay
            {
                get
                {
                    string time = "unknown";
                    try
                    {
                        var span = TimeSpan.FromSeconds(LastPing - ConnectedAt);
                        time = $"{(int)span.TotalHours:D2}h {span.Minutes:D2}m {span.Seconds:D2}s";

                    }
                    catch
                    {
                    }
                    return "Online for " + time;
                }
            }

            public string SecondLine =>
                (Plugin ?? string.Empty) + " on Skymu " + (SkymuBuildVersion ?? string.Empty) + " " + (SkymuBuildCodename ?? string.Empty);
        }
    }
}
