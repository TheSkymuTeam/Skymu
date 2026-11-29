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
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Skymu.Helpers;
using Skymu.Preferences;
using Skymu.Sounds;
using System;
using Skymu.Controls;
using System.Threading;
using System.Threading.Tasks;
using Yggdrasil.Bottles;
using Yggdrasil.Enumerations;
using Yggdrasil.Models;

namespace Skymu.Forms
{
    public partial class CallScreen : UserControl
    {
        private Bitmap pill,
            rectangle,
            logo_small,
            logo_big,
            unmuted,
            muted,
            chat_active,
            chat_inactive,
            sidebar_expand,
            sidebar_collapse,
            screen_contract,
            screen_expand;
        private bool isPillMode;
        private bool isLogoBig;
        private bool isMuted;
        private bool isFullscreen = false;
        private bool _is_answer;
        private bool _hangUpRequested = false;
        private ActiveCall _call;
        private LocationChangeEventArgs location;
        private DispatcherTimer _callTimer;
        private TimeSpan _callElapsed;
        private ContentControl _originalFrame;
        private Conversation _conversation;

        private RowDefinition _floorRow;
        public CallScreen(
            Conversation conversation,
            CallScreen.LocationChangeEventArgs initial_location,
            bool is_answering_call = false
        )
        {
            InitializeComponent();
            _floorRow = CallLayoutGrid.RowDefinitions[2];
            _conversation = conversation;
            byte[] partner_avatar;

            if (_conversation is DirectMessage dm)
            {
                partner_avatar = dm.Partner.Avatar;
                PartnerDisplayName.Text = dm.Partner.DisplayName;
            }
            else if (_conversation is Group group)
            {
                partner_avatar = group.Avatar;
                PartnerDisplayName.Text = string.Format("{0} ({1} members)", group.DisplayName, group.Members.Length);
            }
            else if (conversation is ServerChannel channel && channel.ChannelType == ChannelType.Voice)
            {
                is_answering_call = true;
                partner_avatar = null; // take care of this 
                PartnerDisplayName.Text = string.Format("{0} (voice channel)", channel.DisplayName);
            }
            else
            {
                return;
            }

            if (Universal.CurrentUser.Avatar != null)
                MyAvatar.Source = ImageHelper.GenerateAvatarImageFromArray(
                    Universal.CurrentUser.Avatar
                );
            else
                MyAvatar.Source = Universal.AnonymousAvatar;
            if (partner_avatar != null)
                PartnerAvatar.Source = ImageHelper.GenerateAvatarImageFromArray(partner_avatar);
            else
            {
                if (_conversation is ServerChannel channel)
                    PartnerAvatar.Source = Universal.GroupAvatar;
                else
                    PartnerAvatar.Source = Universal.AnonymousAvatar;
            }

            if (!Settings.Watermark) Logo.IsVisible = false;

            _is_answer = is_answering_call;
            if (_is_answer)
                CallStatus.Text = Universal.Lang["sF_OPTIONS_SOUNDS_CONNECTING"];
            isMuted = true;

            string prefix = "Universal/"; // TODO make less repetitive
            rectangle = ImageHelper.Load(prefix + "Call Screen/rectangle.png");
            pill = ImageHelper.Load(prefix + "Call Screen/pill.png");
            logo_small = ImageHelper.Load(prefix + "Branding/logo-call-small.png");
            logo_big = ImageHelper.Load(prefix + "Branding/logo-call-big.png");
            unmuted = ImageHelper.Load(prefix + "Call Screen/btn_mic.png");
            muted = ImageHelper.Load(prefix + "Call Screen/btn_mic_off.png");
            chat_active = ImageHelper.Load(prefix + "Call Screen/btn_chat_active.png");
            chat_inactive = ImageHelper.Load(prefix + "Call Screen/btn_chat_inactive.png");
            sidebar_expand = ImageHelper.Load(prefix + "Call Screen/btn_sidebar_expand.png");
            sidebar_collapse = ImageHelper.Load(
                prefix + "Call Screen/btn_sidebar_collapse.png"
            );
            screen_contract = ImageHelper.Load(prefix + "Call Screen/btn_screen_contract.png");
            screen_expand = ImageHelper.Load(prefix + "Call Screen/btn_screen_expand.png");


            isPillMode = !(this.Bounds.Width >= 1025.0);
            isLogoBig = !(this.Bounds.Width >= 700 && this.Bounds.Height >= 700);
            Resized(null, null);
            location = initial_location;

            if (Settings.RoomCallUI)
            {
                bottom_gradient.Opacity = 0.6;
                _floorRow.Height = new GridLength(110);
            }

            SetButtonSource(SidebarButton, location.SidebarToggle);
            SetButtonSource(ChatButton, location.ChatToggle);
            SetButtonSource(FullscreenButton, isFullscreen);
        }

        private CancellationTokenSource _ringCts;

        private void StopRinging()
        {
            var ringCts = Interlocked.Exchange(ref _ringCts, null);
            ringCts?.Cancel();
            ringCts?.Dispose();
            SoundManager.StopPlayback("CALL_OUT");
            SoundManager.StopPlayback("CALL_INIT");
        }

        public async Task StartCall(bool is_video)
        {
            _hangUpRequested = false;
            Universal.CallPlugin.CallStateChangedTube -= OnCallStateChanged;
            Universal.CallPlugin.CallStateChangedTube += OnCallStateChanged;
            _call = new ActiveCall(
                "INIT",
                _conversation,
                is_video,
                new User[] { Universal.CurrentUser }
            );

            var ringCts = new CancellationTokenSource();
            var previous = Interlocked.Exchange(ref _ringCts, ringCts);
            previous?.Cancel();
            previous?.Dispose();
            var token = ringCts.Token;

            _ = Task.Run(async () =>
            {
                try
                {
                    await SoundManager.PlayAsync("CALL_INIT", token);
                    if (_is_answer)
                        return;
                    while (!token.IsCancellationRequested)
                    {
                        await SoundManager.PlayAsync(Settings.CallOutToReconnectSound ? "CALL_RECONNECT_FRONT" : "CALL_OUT", token);
                    }
                }
                catch (OperationCanceledException) { }
                catch { }
            });

            ActiveCall call = null;
            try
            {
                call = await Universal.CallPlugin.StartCall(
                    _conversation,
                    is_video,
                    true
                );
            }
            catch { }

            StopRinging();

            if (_hangUpRequested)
            {
                if (call != null)
                    _ = Universal.CallPlugin.EndCall(call);
                Universal.CallPlugin.CallStateChangedTube -= OnCallStateChanged;
                return;
            }

            if (call == null)
            {
                SoundManager.Play("CALL_ERROR1");
                Universal.CallPlugin.CallStateChangedTube -= OnCallStateChanged;
                HangUpRequested(this, EventArgs.Empty);
            }
            else
            {
                SwitchToOngoingCallUI();
                _call = call;
            }
        }

        public void SwitchToOngoingCallUI()
        {
            MyAvatar.IsVisible = false;
            MyAvatar = null;
            ConnectionAnimation.IsVisible = false;
            ConnectionAnimation = null;

            _callElapsed = TimeSpan.Zero;
            CallStatus.Text = "00:00";

            _callTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _callTimer.Tick += (s, e) =>
            {
                _callElapsed = _callElapsed.Add(TimeSpan.FromSeconds(1));
                CallStatus.Text = _callElapsed.ToString(@"mm\:ss");
            };
            _callTimer.Start();
        }

        #region Events / event handlers

        public event EventHandler HangUpRequested;
        public event EventHandler<LocationChangeEventArgs> LocationChangeRequested;

        public class LocationChangeEventArgs : EventArgs
        {
            public bool SidebarToggle;
            public bool ChatToggle;

            public LocationChangeEventArgs(bool sidebar, bool chat)
            {
                SidebarToggle = sidebar;
                ChatToggle = chat;
            }
        }

        private void OnCallStateChanged(object sender, CallBottle e)
        {
            if (e.State == CallState.Ended)
            {
                Dispatcher.UIThread.Invoke(() =>
                {
                    OnHangUp(null, null);
                });
            }
        }

        private async void OnMuteToggled(object sender, PointerReleasedEventArgs e)
        {
            if (e.InitialPressMouseButton != MouseButton.Left)
                return;
            isMuted = !isMuted;
            if (isMuted)
                MuteButton.Source = muted;
            else
                MuteButton.Source = unmuted;
            await Universal.CallPlugin.SetMuted(_call, isMuted);
        }

        private void OnSidebarToggled(object sender, PointerReleasedEventArgs e)
        {
            if (e.InitialPressMouseButton != MouseButton.Left)
                return;
            location.SidebarToggle = !location.SidebarToggle;
            SetButtonSource(SidebarButton, location.SidebarToggle);
            if (isFullscreen)
                ExitFullscreen();
            if (LocationChangeRequested != null)
                LocationChangeRequested(this, location);
        }

        private void OnChatToggled(object sender, PointerReleasedEventArgs e)
        {
            if (e.InitialPressMouseButton != MouseButton.Left)
                return;
            location.ChatToggle = !location.ChatToggle;
            SetButtonSource(ChatButton, location.ChatToggle);
            if (isFullscreen)
                ExitFullscreen();
            if (LocationChangeRequested != null)
                LocationChangeRequested(this, location);
        }

        private Window _fullscreenWindow;

        private void OnFullscreenToggled(object sender, PointerReleasedEventArgs e)
        {
            if (e.InitialPressMouseButton != MouseButton.Left)
                return;
            isFullscreen = !isFullscreen;
            SetButtonSource(FullscreenButton, isFullscreen);

            if (isFullscreen)
                EnterFullscreen();
            else
                ExitFullscreen();
        }

        private void EnterFullscreen()
        {
            _originalFrame = GetFrameParent();

            // Detach from the old host first: a control can't have two parents.
            if (_originalFrame != null)
                _originalFrame.Content = null;

            _fullscreenWindow = new Window
            {
                SystemDecorations = SystemDecorations.None,
                WindowState = WindowState.FullScreen,
                CanResize = false,
                Content = this
            };

            _fullscreenWindow.Closed += (s, e) =>
            {
                if (isFullscreen)
                    ExitFullscreen();
            };

            SetButtonSource(FullscreenButton, isFullscreen);
            _fullscreenWindow.Show();
        }

        private void ExitFullscreen()
        {
            isFullscreen = false;
            SetButtonSource(FullscreenButton, isFullscreen);

            _fullscreenWindow.Content = null;
            if (_originalFrame != null)
                _originalFrame.Content = this;

            _fullscreenWindow?.Close();
            _fullscreenWindow = null;
        }

        private ContentControl GetFrameParent()
        {
            Visual parent = this.GetVisualParent();
            while (parent != null)
            {
                if (parent is ContentControl frame)
                    return frame;
                parent = parent.GetVisualParent();
            }
            return null;
        }

        private void SetButtonSource(SliceControl button, bool active)
        {
            if (button == SidebarButton)
            {
                button.Source = active ? sidebar_collapse : sidebar_expand;
            }
            else if (button == ChatButton)
            {
                button.Source = active ? chat_active : chat_inactive;
            }
            else if (button == FullscreenButton)
            {
                button.Source = active ? screen_contract : screen_expand;
            }
        }

        private void OnHangUp(object sender, PointerReleasedEventArgs e)
        {
            if (e != null && e.InitialPressMouseButton != MouseButton.Left)
                return;
            _hangUpRequested = true;
            StopRinging();
            Universal.CallPlugin.CallStateChangedTube -= OnCallStateChanged;
            var call = _call;
            if (call != null && call.CallId != "INIT")
                _ = Universal.CallPlugin.EndCall(call);
            _callTimer?.Stop();
            _callTimer = null;
            SoundManager.Play("HANGUP");

            if (isFullscreen)
            {
                ExitFullscreen();
            }

            HangUpRequested(this, EventArgs.Empty);
        }

        #endregion

        private void Resized(object sender, SizeChangedEventArgs e)
        {
            bool newPillMode = this.Bounds.Width >= 1025.0;
            if (newPillMode != isPillMode)
            {
                if (newPillMode) // pill
                {
                    ActionBar.Margin = new Thickness(0, 0, 0, 16);
                    ActionBar.HorizontalAlignment = HorizontalAlignment.Center;
                    ActionBarContainer.Source = pill;
                    ActionBarContainer.SliceMode = 1;
                    ActionBarContainer.ClearValue(HeightProperty);
                }
                else // rectangle
                {
                    ActionBar.Margin = new Thickness(0);
                    ActionBar.HorizontalAlignment = HorizontalAlignment.Stretch;
                    ActionBarContainer.Source = rectangle;
                    ActionBarContainer.SliceMode = 2;
                    ActionBarContainer.Height = 88;
                }

                isPillMode = newPillMode;
            }

            bool newLogoBig = this.Bounds.Width >= 700 && this.Bounds.Height >= 700;
            if (newLogoBig != isLogoBig)
            {
                if (newLogoBig) // big logo
                {
                    Logo.Width = 169;
                    Logo.Source = logo_big;
                }
                else // small logo
                {
                    Logo.Width = 52;
                    Logo.Source = logo_small;
                }

                isLogoBig = newLogoBig;
            }
        }
    }
}
