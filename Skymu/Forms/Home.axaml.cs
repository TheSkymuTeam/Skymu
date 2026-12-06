/*==========================================================*/
// Copyright © The Skymu Team and other contributors.
// For any inquiries or concerns, email contact@skymu.app.
/*==========================================================*/
// Modification or redistribution of this code is governed
// by the terms set out in the project license agreement.
// If you do not comply with those terms, you may not
// modify or distribute any original code from the project.
/*==========================================================*/
// License: https://skymu.app/legal/license
// SPDX-License-Identifier: AGPL-3.0-or-later
/*==========================================================*/

using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Skymu.Preferences;
using Skymu;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Yggdrasil.Models;

namespace Skymu.Forms
{
    // Native recreation of the Skype Home page, which was formerly an incredibly messy, bloated COM-controlled ActiveX web applet from Skype
    public partial class Home : UserControl, IDisposable
    {
        private const int MaxTopContacts = 10;

        private readonly User _user;
        private readonly List<DirectMessage> _contacts;
        private readonly List<TopContactItem> _topContacts = new List<TopContactItem>();
        private readonly Action<DirectMessage> _avatarRequested;
        private PropertyChangedEventHandler _userAvatarHandler;

        // EVENTS TO HOOK INTO TODO(omega): Hook into these in MainWindow base class


        /// <summary>Raised when a top contact is clicked, so the host can open that conversation.</summary>
        public event EventHandler<DirectMessage> ContactClicked;

        private void ApplyMetroColorsOnly()
        {
            if (Universal.Theme != "Skype6" && Universal.Theme != "Skype7")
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
        }

        public void Dispose()
        {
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

        #endregion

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
