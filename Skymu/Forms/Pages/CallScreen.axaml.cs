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

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Skymu.Audio.Sounds;
using Skymu.Controls;
using Skymu.Settings;
using Skymu.UI;
using Yggdrasil;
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
		private ICallParticipants _participantsPlugin;
		private List<GroupCallTile> _tiles;
		private bool _memberJoined;

		private RowDefinition _floorRow;

		public CallScreen(Conversation conversation, CallScreen.LocationChangeEventArgs initial_location, bool is_answering_call = false)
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
				MyAvatar.Source = ImageHelper.GenerateAvatarImageFromArray(Universal.CurrentUser.Avatar);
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

			if (_conversation is Group call_group && Universal.CallPlugin is ICallParticipants participants_plugin)
			{
				_participantsPlugin = participants_plugin;
				ShowGroupMembers(call_group);
			}

			if (!SettingsManager.ShowCallWatermark)
				Logo.IsVisible = false;

			_is_answer = is_answering_call;
			if (_is_answer)
				CallStatus.Text = Universal.Lang["sF_OPTIONS_SOUNDS_CONNECTING"];
			isMuted = !_is_answer;

			string prefix = "Universal/"; // TODO make less repetitive
			rectangle = ImageHelper.Load(prefix + "call_rectangle.png");
			pill = ImageHelper.Load(prefix + "call_pill.png");
			logo_small = ImageHelper.Load(prefix + "brand_logo-call-small.png");
			logo_big = ImageHelper.Load(prefix + "brand_logo-call-big.png");
			unmuted = ImageHelper.Load(prefix + "call_btn_mic.png");
			muted = ImageHelper.Load(prefix + "call_btn_mic_off.png");
			chat_active = ImageHelper.Load(prefix + "call_btn_chat_active.png");
			chat_inactive = ImageHelper.Load(prefix + "call_btn_chat_inactive.png");
			sidebar_expand = ImageHelper.Load(prefix + "call_btn_sidebar_expand.png");
			sidebar_collapse = ImageHelper.Load(prefix + "call_btn_sidebar_collapse.png");
			screen_contract = ImageHelper.Load(prefix + "call_btn_screen_contract.png");
			screen_expand = ImageHelper.Load(prefix + "call_btn_screen_expand.png");

			isPillMode = !(this.Bounds.Width >= 1025.0);
			isLogoBig = !(this.Bounds.Width >= 700 && this.Bounds.Height >= 700);
			Resized(null, null);
			location = initial_location;

			if (SettingsManager.RoomCallUI)
			{
				bottom_gradient.Opacity = 0.6;
				_floorRow.Height = new GridLength(110);
			}
			else
				_floorRow.Height = new GridLength(0);

			MuteButton.Source = isMuted ? muted : unmuted;
			SetButtonSource(SidebarButton, location.SidebarToggle);
			SetButtonSource(ChatButton, location.ChatToggle);
			SetButtonSource(FullscreenButton, isFullscreen);
		}

		private void ShowGroupMembers(Group group)
		{
			_tiles = group
				.Members.Where(member => member.Identifier != Universal.CurrentUser.Identifier)
				.Select(member => new GroupCallTile(
					member.Identifier,
					member.DisplayName,
					member.Avatar != null ? ImageHelper.GenerateAvatarImageFromArray(member.Avatar) : Universal.AnonymousAvatar
				))
				.ToList();

			GroupMembers.ItemsSource = _tiles;
			PartnerPanel.IsVisible = false;
			GroupPanel.IsVisible = true;
		}

		private void OnCallParticipantsChanged(object sender, CallParticipantsBottle e)
		{
			if (e.ConversationId != _conversation.Identifier)
				return;
			Dispatcher.UIThread.Post(() => UpdateParticipants(e.Participants));
		}

		private void UpdateParticipants(User[] participants)
		{
			if (_hangUpRequested || participants == null)
				return;

			var connected = participants.Select(user => user.Identifier).ToHashSet();
			foreach (var tile in _tiles)
				tile.SetConnected(connected.Contains(tile.Identifier));

			if (!_memberJoined && _tiles.Any(tile => connected.Contains(tile.Identifier)))
			{
				_memberJoined = true;
				StopRinging();
				SwitchToOngoingCallUI();
			}
		}

		private void UnsubscribeFromCall()
		{
			Universal.CallPlugin.CallStateChangedTube -= OnCallStateChanged;
			if (_participantsPlugin != null)
				_participantsPlugin.CallParticipantsTube -= OnCallParticipantsChanged;
		}

		private CancellationTokenSource _ringCts;

		private void StopRinging()
		{
			var ringCts = Interlocked.Exchange(ref _ringCts, null);
			ringCts?.Cancel();
			ringCts?.Dispose();
			Sounds.StopPlayback("CALL_OUT");
			Sounds.StopPlayback("CALL_INIT");
		}

		public async Task StartCall(bool is_video)
		{
			_hangUpRequested = false;
			UnsubscribeFromCall();
			Universal.CallPlugin.CallStateChangedTube += OnCallStateChanged;
			if (_participantsPlugin != null)
				_participantsPlugin.CallParticipantsTube += OnCallParticipantsChanged;
			_call = new ActiveCall("INIT", _conversation, is_video, new User[] { Universal.CurrentUser });

			var ringCts = new CancellationTokenSource();
			var previous = Interlocked.Exchange(ref _ringCts, ringCts);
			previous?.Cancel();
			previous?.Dispose();
			var token = ringCts.Token;

			_ = Task.Run(async () =>
			{
				try
				{
					await Sounds.PlayAsync("CALL_INIT", token);
					if (_is_answer)
						return;
					while (!token.IsCancellationRequested)
					{
						await Sounds.PlayAsync(SettingsManager.CallOutToReconnectSound ? "CALL_RECONNECT_FRONT" : "CALL_OUT", token);
					}
				}
				catch (OperationCanceledException) { }
				catch { }
			});

			ActiveCall call = null;
			try
			{
				call = await Universal.CallPlugin.StartCall(_conversation, is_video, isMuted);
			}
			catch { }

			if (_participantsPlugin == null || call == null || _hangUpRequested)
				StopRinging();

			if (_hangUpRequested)
			{
				if (call != null)
					_ = Universal.CallPlugin.EndCall(call);
				UnsubscribeFromCall();
				return;
			}

			if (call == null)
			{
				Sounds.Play("CALL_ERROR1");
				UnsubscribeFromCall();
				HangUpRequested(this, EventArgs.Empty);
			}
			else
			{
				_call = call;
				if (_participantsPlugin == null)
					SwitchToOngoingCallUI();
				else
				{
					UpdateParticipants(call.Participants);
					if (_is_answer)
					{
						StopRinging();
						SwitchToOngoingCallUI();
					}
				}
			}
		}

		public void SwitchToOngoingCallUI()
		{
			if (_callTimer != null)
				return;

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
            GroupStatus.IsVisible = true;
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
				Content = this,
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
			if (_hangUpRequested)
				return;
			_hangUpRequested = true;
			StopRinging();
			UnsubscribeFromCall();
			_ = Universal.CallPlugin.EndCall(_call);
			_callTimer?.Stop();
			_callTimer = null;
			Sounds.Play("HANGUP");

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

	public class GroupCallTile : INotifyPropertyChanged
	{
		private bool _hasConnected;

		public string Identifier { get; }
		public string Name { get; }
		public IImage Avatar { get; }
		public bool IsRinging { get; private set; } = true;
		public double Opacity { get; private set; } = 1;

		public event PropertyChangedEventHandler PropertyChanged;

		public GroupCallTile(string identifier, string name, IImage avatar)
		{
			Identifier = identifier;
			Name = name;
			Avatar = avatar;
		}

		public void SetConnected(bool connected)
		{
			_hasConnected |= connected;
			IsRinging = !_hasConnected;
			Opacity = _hasConnected && !connected ? 0.4 : 1;
			PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsRinging)));
			PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Opacity)));
		}
	}

	public class CenteredWrapPanel : Panel
	{
		protected override Size MeasureOverride(Size availableSize)
		{
			foreach (var child in Children)
				child.Measure(Size.Infinity);

			var rows = GetRows(availableSize.Width);
			return new Size(
				rows.Select(row => row.Sum(child => child.DesiredSize.Width)).DefaultIfEmpty().Max(),
				rows.Sum(row => row.Max(child => child.DesiredSize.Height))
			);
		}

		protected override Size ArrangeOverride(Size finalSize)
		{
			double y = 0;
			foreach (var row in GetRows(finalSize.Width))
			{
				double x = (finalSize.Width - row.Sum(child => child.DesiredSize.Width)) / 2;
				double height = row.Max(child => child.DesiredSize.Height);
				foreach (var child in row)
				{
					child.Arrange(new Rect(x, y, child.DesiredSize.Width, height));
					x += child.DesiredSize.Width;
				}
				y += height;
			}
			return finalSize;
		}

		private List<List<Control>> GetRows(double maxWidth)
		{
			var rows = new List<List<Control>>();
			double width = 0;
			foreach (var child in Children)
			{
				if (rows.Count == 0 || width + child.DesiredSize.Width > maxWidth)
				{
					rows.Add(new List<Control>());
					width = 0;
				}
				rows[rows.Count - 1].Add(child);
				width += child.DesiredSize.Width;
			}
			return rows;
		}
	}
}
