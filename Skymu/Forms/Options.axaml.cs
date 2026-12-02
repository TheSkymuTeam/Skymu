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

using Avalonia;
using Avalonia.Controls;
using System.Linq;
using Avalonia.Controls.Templates;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Skymu.Preferences;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using Skymu.Controls;

namespace Skymu.Forms
{
    public partial class Options : Window
    {
        readonly Dictionary<SliceControl, Grid> catToGrid;
        readonly Dictionary<SliceControl, Func<UserControl>> tabDispenser;
        readonly Dictionary<SliceControl, string> tabToText;

        public Options()
        {
            InitializeComponent();

            string background_color;
            if (Universal.Theme == "Skype7" || Universal.Theme == "Skype6") background_color = "Metro.Background";
            else background_color = "Background";
            Background = (SolidColorBrush)Application.Current.FindResource(background_color);

            catToGrid = new Dictionary<SliceControl, Grid>
            {
                { HGeneral, GGeneral },
                { HSkymu, GSkymu },
                { HPrivacy, GPrivacy },
                { HNotifications, GNotifications },
                { HCalls, GCalls },
                { HChatsSMS, GChatsSMS },
                { HAdvanced, GAdvanced },
            };
            tabDispenser = new Dictionary<SliceControl, Func<UserControl>>
            {
                { Skymu_LookAndFeel, () => new OptionPages.SkymuPages.LookAndFeel() },
                { Skymu_StartupBehavior, () => new OptionPages.SkymuPages.StartupBehavior() },
                { Skymu_Account, () => new OptionPages.SkymuPages.Account() },
                { Skymu_CallsSounds, () => new OptionPages.SkymuPages.CallsSounds() },
                { Skymu_Notifications, () => new OptionPages.SkymuPages.Notifications() },
                { Skymu_PrivacyServices, () => new OptionPages.SkymuPages.PrivacyServices() },
                { Skymu_Updates, () => new OptionPages.SkymuPages.Updates() },
                { Skymu_ThemesPacks, () => new OptionPages.SkymuPages.ThemesPacks() },
                { Advanced_Debug, () => new OptionPages.Advanced.Debug() },
                { General_Main, () => new OptionPages.General.Main() }
            };
            tabToText = new Dictionary<SliceControl, string>
            {
                { General_Main, "SF_OPTIONS_GENERAL_CAPTION" },
                { General_Devices, "sF_OPTIONS_AUDIO_CAPTION" },
                { General_Sounds, "sF_OPTIONS_SOUNDS_CAPTION" },
                { General_Video, "sF_OPTIONS_LBC_VIDEO" },
                { General_Access, "sF_OPTIONS_LBC_SKYACCESS" },
                { Skymu_LookAndFeel, "<b>Look & Feel:</b> Modify the way Skymu looks and feels" },
                { Skymu_StartupBehavior, "<b>Startup & Behavior:</b> Control how Skymu starts and behaves" },
                { Skymu_Account, "<b>Account:</b> Saved credentials, login, and visual-only account details" },
                { Skymu_CallsSounds, "<b>Calls & Sounds:</b> Call interface and sound settings" },
                { Skymu_Notifications, "<b>Notifications:</b> Choose when and how Skymu notifies you" },
                { Skymu_PrivacyServices, "<b>Privacy & Services:</b> Privacy options and Skymu web services" },
                { Skymu_Updates, "<b>Updates:</b> Control how Skymu checks for updates" },
                { Skymu_ThemesPacks, "<b>Themes & Packs:</b> Skype eras, color themes, and community texture packs" },
                { Privacy_Main, "sF_OPTIONS_LBC_PRIVACY" },
                { Privacy_Blocked, "sF_OPTIONS_TNTB8" },
                { Notifications_Main, "sF_OPTIONS_NOTIFICATIONS_CAPTION" },
                { Notifications_Alerts, "sF_OPTIONS_LBC_ALERTS" },
                { Notifications_Sounds, "sF_OPTIONS_SOUNDS_CAPTION" },
                { Calls_Main, "sF_OPTIONS_SETUP_CALLS" },
                { Calls_Forwarding, "sF_OPTIONS_LBC_FORWARDING" },
                { Calls_Voicemail, "SF_OPTIONS_VOICEMAIL_CAPTION" },
                { Calls_Video, "sF_OPTIONS_LBC_VIDEO" },
                { Chats_Main, "sF_OPTIONS_LB_CHAT" },
                { Chats_Appearance, "sF_OPTIONS_CHAT_LOOKS" },
                { Chats_SMS, "sF_OPTIONS_LBC_SMS" },
                { Advanced_Main, "sF_OPTIONS_LBC_UPDATES" },
                { Advanced_Updates, "sF_OPTIONS_LBC_UPGRADES" },
                { Advanced_Connection, "sF_OPTIONS_LBC_CONNECTION" },
                { Advanced_Hotkeys, "sF_OPTIONS_LBC_HOTKEYS" },
                {
                    Advanced_Debug,
                    "<b>Debug options:</b> Options that only appears and works on \"Debug\" build variant"
                },
            };

            Opened += (s, e) =>
            {
                foreach (var cat in catToGrid)
                {
                    cat.Key.ApplyTemplate();
                    foreach (SliceControl tab in (cat.Value.Children[1] as StackPanel).Children)
                        tab.ApplyTemplate();
                }
                SelectCategory(HSkymu);
                TabSelect(Skymu_LookAndFeel, null);
            };

#if DEBUG
            Advanced_Debug.IsVisible = true;
#endif
        }

        private void CatSelect(object sender, PointerReleasedEventArgs e)
        {
            if (e.InitialPressMouseButton != MouseButton.Left)
                return;
            SelectCategory((SliceControl)sender);
        }

        private void SelectCategory(SliceControl sc)
        {
            foreach (var cat in catToGrid)
            {
                if (ReferenceEquals(cat.Key, sc))
                    continue;
                cat.Key.SetState(ButtonVisualState.Default);
                cat.Key.DefaultIndex = 0;
                cat.Key.HoverIndex = 1;
                cat.Key.PressedIndex = 2;
                cat.Value.IsVisible = false;
            }
            sc.SetState(ButtonVisualState.Pressed);
            catToGrid[sc].IsVisible = true;
            sc.DefaultIndex = 3;
            sc.HoverIndex = -1;
            sc.PressedIndex = -1;

            TabSelect((catToGrid[sc].Children[1] as StackPanel).Children[0], null);
        }

        private static SliceControl GetInnerSlice(SliceControl owner) =>
    owner.GetTemplateChildren().OfType<SliceControl>()
         .FirstOrDefault(c => c.Name == "InnerSlice");

        private void TabSelect(object sender, PointerPressedEventArgs e)
        {
            if (e != null && !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
                return;

            var sc = (SliceControl)sender;


            if (GetInnerSlice(sc) == null)
                sc = sc.Tag as SliceControl;

            if (sc == null || !(sc.Parent is StackPanel panel))
                return;

            foreach (SliceControl tab in panel.Children.OfType<SliceControl>())
            {
                if (ReferenceEquals(tab, sc))
                    continue;
                tab.SetState(ButtonVisualState.Default);
                GetInnerSlice(tab)?.SetState(ButtonVisualState.Default);
            }
            sc.SetState(ButtonVisualState.Pressed);
            GetInnerSlice(sc)?.SetState(ButtonVisualState.Pressed);

            for (int once = 1; once == 1; once++)
            {
                string title;

                if (tabToText.TryGetValue(sc, out var td))
                {
                    title = td;
                }
                else
                {
                    title =
                        "<b>Placeholder:</b> We couldn't find the settings page you were looking for. Sorry!";
                }

                if (title.ToLowerInvariant().StartsWith("s"))
                    title = Universal.Lang[title];
                var i = title.IndexOf("</b>");
                if (i == -1)
                    break;
                CTabTitle.Text = title.Substring(3, i - 3);
                CTabDescription.Text = title.Substring(i + 4);
            }

            if (!tabDispenser.TryGetValue(sc, out var pfact))
            {
                pfact = () => new OptionPages.Placeholder();
                Debug.WriteLine(
                    "Tried to access an unknown tab: " + sc.Name + ". Displaying fallback page."
                );
            }
            var page = pfact();
            PageHost.Content = page;
        }

        private void CancelButtonClick(object sender, RoutedEventArgs e)
        {
            this.Close();
        }

        private void SaveButtonClick(object sender, RoutedEventArgs e)
        {
            Settings.Save();
            this.Close();
        }

        private void RestartButtonClick(object sender, RoutedEventArgs e)
        {
            Settings.Save();
            Universal.Restart();
        }

        private void ResetButtonClick(object sender, RoutedEventArgs e)
        {
            Settings.Reset();
            Settings.Save();
        }
    }
}
