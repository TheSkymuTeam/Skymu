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
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Labs.Gif;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Skymu.Preferences;
using Skymu;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Yggdrasil.Models;

namespace Skymu.Forms
{
    // Native recreation of the Skype Home page, which was formerly an incredibly messy, bloated COM-controlled ActiveX web applet from Skype
    public partial class Home : UserControl, IDisposable
    {
        private const int MaxTopContacts = 10;
        private const string CommunityAdsManifestUrl = "https://www.skymu.app/ads/list.json";
        private const string CommunityAdsImageBaseUrl = "https://www.skymu.app/ads/";
        private static readonly string[] CommunityAdDimensions = { "300x250", "640x420", "650x90" };

        private readonly User _user;
        private readonly List<DirectMessage> _contacts;
        private readonly List<TopContactItem> _topContacts = new List<TopContactItem>();
        private readonly Action<DirectMessage> _avatarRequested;
        private PropertyChangedEventHandler _userAvatarHandler;
        private CancellationTokenSource _adLoadCts;
        private string _currentAdLink;
        private MemoryStream _adImageStream;
        private GifImage _activeAdGif;

        // EVENTS TO HOOK INTO TODO(omega): Hook into these in MainWindow base class


        /// <summary>Raised when a top contact is clicked, so the host can open that conversation.</summary>
        public event EventHandler<DirectMessage> ContactClicked;

        private void ApplyMetroColorsOnly()
        {
            if (Universal.Skin != "Skype6" && Universal.Skin != "Skype7")
                return;

            Alias("Home.Column.Background", "Metro.Background");
            Alias("Home.Banner.Background", "Metro.Strip.Background");
            Alias("Home.ContactsArea.Background", "Metro.Background");
            Alias("Home.AlertsContainer.Border", "Metro.Border");
            Alias("Card.Background", "Metro.Background");
            Alias("Card.Border", "Metro.Border");
            Alias("Sidebar.Header", "Metro.Border");
            Alias("Text.HighContrast", "Metro.Text.HighContrast");
            Alias("Text.LowContrast", "Metro.Text.LowContrast");
            Alias("Avatar.Shadow", "Metro.Border");
        }

        private void Alias(string key, string metroKey)
        {
            if (this.TryFindResource(metroKey, out var value))
                this.Resources[key] = value;
        }


        /// <summary>Avalonia previewer constructor.</summary>
        public Home() : this(null, null) { }

        public Home(User user, List<DirectMessage> contacts, Action<DirectMessage> avatarRequested = null)
        {
            InitializeComponent();

            Loaded += (_, _) => ApplyMetroColorsOnly();

            _user = user;
            _contacts = contacts ?? new List<DirectMessage>();
            _avatarRequested = avatarRequested;

            // me
            MoodBox.Text = user?.Status ?? string.Empty;
            RefreshMyAvatar();

            // Top contacts. For now, we don't have any priority in Yggdrasil, so it's just most recent.
            foreach (DirectMessage dm in _contacts.Where(c => c?.Partner != null).Take(MaxTopContacts))
            {
                _topContacts.Add(new TopContactItem(dm));
                _avatarRequested?.Invoke(dm);
            }
            TopContactsList.ItemsSource = _topContacts;

            if (user != null)
            {
                _userAvatarHandler = (s, e) =>
                {
                    if (e.PropertyName == nameof(Metadata.Avatar) || string.IsNullOrEmpty(e.PropertyName))
                    {
                        if (Dispatcher.UIThread.CheckAccess())
                            RefreshMyAvatar();
                        else
                            Dispatcher.UIThread.Post(RefreshMyAvatar);
                    }
                };
                user.PropertyChanged += _userAvatarHandler;
            }

            Universal.Lang.PropertyChanged += RefreshText;
            RefreshText(null, null);
            UpdateContactsToggle();

            _ = LoadCommunityAd();
        }

        public void Dispose()
        {
            _adLoadCts?.Cancel();
            _adLoadCts?.Dispose();
            ClearCommunityAd();

            if (_user != null && _userAvatarHandler != null)
                _user.PropertyChanged -= _userAvatarHandler;
            Universal.Lang.PropertyChanged -= RefreshText;
            foreach (TopContactItem item in _topContacts)
                item.Dispose();
        }

        private void RefreshMyAvatar()
        {
            if (_user != null)
                MyAvatar.Source = Helpers.ImageHelper.GenerateAvatarImageFromArray(_user.Avatar);
        }

        #region Public API


        public void FireMoodUpdate(string username, string moodText, byte[] avatar)
        {
            if (_user != null && username == _user.Username)
            {
                if (moodText != null) MoodBox.Text = moodText;
                if (avatar != null) MyAvatar.Source = Helpers.ImageHelper.GenerateAvatarImageFromArray(avatar);
            }
            UpdateAvatar(username, avatar);
        }

        public void UpdateAvatar(string username, byte[] avatar)
        {
            if (avatar == null) return;
            if (_user != null && username == _user.Username)
                MyAvatar.Source = Helpers.ImageHelper.GenerateAvatarImageFromArray(avatar);

            foreach (TopContactItem item in _topContacts)
                if (item.Source.Partner.Username == username)
                    item.Avatar = Helpers.ImageHelper.GenerateAvatarImageFromArray(avatar);
        }

        #endregion
        #region UI handlers

        private async void MoodBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            await Universal.Plugin.SetMood(MoodBox.Text ?? string.Empty);
        }

        private void Contact_Tapped(object sender, TappedEventArgs e)
        {
            if ((sender as Control)?.DataContext is TopContactItem item)
                ContactClicked?.Invoke(this, item.Source);
        }

        private void HelpVideosButton_Click(object sender, RoutedEventArgs e) { }

        private void SettingsButton_Click(object sender, RoutedEventArgs e) { }

        private void ToggleContactsButton_Click(object sender, RoutedEventArgs e)
        {
            TopContactsPanel.IsVisible = !TopContactsPanel.IsVisible;
            UpdateContactsToggle();
        }

        private void UpdateContactsToggle() =>
            ToggleContactsButton.Content = TopContactsPanel.IsVisible
                ? "Hide top contacts"
                : "Show top contacts";

        private void CommunityAdImage_Tapped(object sender, TappedEventArgs e)
        {
            if (string.IsNullOrEmpty(_currentAdLink))
                return;
            Universal.OpenURL(_currentAdLink);
        }

        private void CommunityAdClose_Click(object sender, RoutedEventArgs e) =>
            ClearCommunityAd();

        private void LightboxAdOverlay_Tapped(object sender, TappedEventArgs e)
        {
            if (ReferenceEquals(e.Source, LightboxAdOverlay))
                ClearCommunityAd();
        }

        #endregion

        private async Task LoadCommunityAd()
        {
            if (Settings.EnableAdBlock)
            {
                _adLoadCts?.Cancel();
                _adLoadCts?.Dispose();
                _adLoadCts = null;
                ClearCommunityAd();
                return;
            }

            _adLoadCts?.Cancel();
            _adLoadCts?.Dispose();
            CancellationTokenSource cts = new CancellationTokenSource();
            _adLoadCts = cts;

            try
            {
                string json = await Universal.SkymuHttpClient.GetStringAsync(
                    $"{CommunityAdsManifestUrl}?v={DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}",
                    cts.Token
                ).ConfigureAwait(false);

                if (cts.IsCancellationRequested)
                    return;

                List<(string Name, string Format, string Link, List<string> Dimensions)> ads =
                    new List<(string, string, string, List<string>)>();

                using (JsonDocument doc = JsonDocument.Parse(json))
                {
                    if (doc.RootElement.ValueKind != JsonValueKind.Array)
                        return;

                    foreach (JsonElement entry in doc.RootElement.EnumerateArray())
                    {
                        if (entry.ValueKind != JsonValueKind.Object)
                            continue;
                        if (entry.TryGetProperty("Enabled", out JsonElement enabled) &&
                            (enabled.ValueKind == JsonValueKind.False || enabled.ValueKind == JsonValueKind.Null))
                            continue;

                        string name = entry.TryGetProperty("Name", out JsonElement n) && n.ValueKind == JsonValueKind.String
                            ? n.GetString()
                            : null;
                        string format = entry.TryGetProperty("Format", out JsonElement f) && f.ValueKind == JsonValueKind.String
                            ? f.GetString()
                            : null;
                        string link = entry.TryGetProperty("Link", out JsonElement l) && l.ValueKind == JsonValueKind.String
                            ? l.GetString()
                            : null;
                        if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(format) || string.IsNullOrEmpty(link))
                            continue;

                        List<string> dimensions = new List<string>();
                        if (entry.TryGetProperty("Dimensions", out JsonElement dims) && dims.ValueKind == JsonValueKind.Array)
                        {
                            foreach (JsonElement dim in dims.EnumerateArray())
                            {
                                if (dim.ValueKind == JsonValueKind.String)
                                    dimensions.Add(dim.GetString());
                            }
                        }
                        if (dimensions.Count > 0)
                            ads.Add((name, format, link, dimensions));
                    }
                }

                if (ads.Count == 0)
                    return;

                Random random = new Random();
                string[] shuffled = CommunityAdDimensions.OrderBy(_ => random.Next()).ToArray();
                string chosenDimension = null;
                List<(string Name, string Format, string Link)> eligible = null;

                foreach (string dimension in shuffled)
                {
                    List<(string Name, string Format, string Link)> matching = ads
                        .Where(ad => ad.Dimensions.Contains(dimension))
                        .Select(ad => (ad.Name, ad.Format, ad.Link))
                        .ToList();
                    if (matching.Count > 0)
                    {
                        chosenDimension = dimension;
                        eligible = matching;
                        break;
                    }
                }

                if (chosenDimension == null || eligible == null || eligible.Count == 0)
                    return;

                var chosen = eligible[random.Next(eligible.Count)];
                string slug = Regex.Replace(chosen.Name.ToLowerInvariant(), @"\s+", "-");
                string url = $"{CommunityAdsImageBaseUrl}{chosenDimension}/{slug}.{chosen.Format}";
                byte[] bytes = await Universal.SkymuHttpClient.GetByteArrayAsync(url, cts.Token).ConfigureAwait(false);

                if (cts.IsCancellationRequested)
                    return;

                await Dispatcher.UIThread.InvokeAsync(() =>
                    ShowCommunityAd(chosenDimension, chosen.Format, chosen.Link, bytes));
            }
            catch (Exception) when (!cts.IsCancellationRequested)
            {
            }
        }

        private void ShowCommunityAd(string dimension, string format, string link, byte[] bytes)
        {
            ClearCommunityAd();
            if (Settings.EnableAdBlock)
                return;

            Control host;
            Image image;
            switch (dimension)
            {
                case "650x90":
                    host = LeaderAdHost;
                    image = LeaderAdImage;
                    break;
                case "300x250":
                    host = ToasterAdHost;
                    image = ToasterAdImage;
                    break;
                case "640x420":
                    host = LightboxAdOverlay;
                    image = LightboxAdImage;
                    break;
                default:
                    return;
            }

            _adImageStream = new MemoryStream(bytes, writable: false);
            if (format.Equals("gif", StringComparison.OrdinalIgnoreCase))
            {
                Panel container = (Panel)image.Parent;
                GifImage gif = new GifImage
                {
                    Source = _adImageStream,
                    Stretch = Stretch.Fill,
                    Cursor = new Cursor(StandardCursorType.Hand)
                };
                gif.Tapped += CommunityAdImage_Tapped;
                container.Children.Add(gif);
                _activeAdGif = gif;
                image.IsVisible = false;
            }
            else
            {
                image.Source = new Bitmap(_adImageStream);
                image.IsVisible = true;
            }

            _currentAdLink = link;
            host.IsVisible = true;
        }

        private void ClearCommunityAd()
        {
            if (_activeAdGif != null)
            {
                if (_activeAdGif.Parent is Panel container)
                    container.Children.Remove(_activeAdGif);
                _activeAdGif.Tapped -= CommunityAdImage_Tapped;
                _activeAdGif = null;
            }

            LeaderAdHost.IsVisible = false;
            ToasterAdHost.IsVisible = false;
            LightboxAdOverlay.IsVisible = false;

            LeaderAdImage.Source = null;
            ToasterAdImage.Source = null;
            LightboxAdImage.Source = null;

            _adImageStream?.Dispose();
            _adImageStream = null;
            _currentAdLink = null;
        }

        private void RefreshText(object sender, PropertyChangedEventArgs e) =>
            LearnHeader.Text = $"Learn how to use {Settings.BrandingName}";

    }

    public sealed class TopContactItem : INotifyPropertyChanged, IDisposable
    {
        private Bitmap _avatar;
        private readonly PropertyChangedEventHandler _partnerHandler;

        public DirectMessage Source { get; }

        public string Name =>
            !string.IsNullOrEmpty(Source.Partner.DisplayName)
                ? Source.Partner.DisplayName
                : Source.Partner.Username;

        public Bitmap Avatar
        {
            get => _avatar;
            set
            {
                _avatar = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Avatar)));
            }
        }

        public TopContactItem(DirectMessage dm)
        {
            Source = dm;
            Avatar = Helpers.ImageHelper.GenerateAvatarImageFromArray(dm?.Partner?.Avatar);

            if (dm.Partner != null)
            {
                _partnerHandler = (s, e) =>
                {
                    if (e.PropertyName == nameof(Metadata.Avatar) || string.IsNullOrEmpty(e.PropertyName))
                    {
                        if (Dispatcher.UIThread.CheckAccess())
                            RefreshAvatar();
                        else
                            Dispatcher.UIThread.Post(RefreshAvatar);
                    }
                };
                dm.Partner.PropertyChanged += _partnerHandler;
            }
        }

        public void Dispose()
        {
            if (_partnerHandler != null && Source?.Partner != null)
                Source.Partner.PropertyChanged -= _partnerHandler;
        }

        private void RefreshAvatar() =>
            Avatar = Helpers.ImageHelper.GenerateAvatarImageFromArray(Source?.Partner?.Avatar);

        public event PropertyChangedEventHandler PropertyChanged;
    }
}
