/*==========================================================*/
// Yggdrasil API copyright © OmegaAOL 2026.
/*==========================================================*/
// License: https://opensource.org/license/mit
// SPDX-License-Identifier: MIT
/*==========================================================*/

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;
using Yggdrasil.Bottles;
using Yggdrasil.Enumerations;
using Yggdrasil.Models;

namespace Yggdrasil
{
	/// <summary>
	///  For methods/variables that all plugins have to contain, e.g. plugin details, authentication.
	/// </summary>
	public interface ICore
	{
		/// <summary>
		///  Invoked when the plugin wants to show a dialog to the user.
		/// </summary>
		event EventHandler<DialogBottle> DialogTube;

		/// <summary>
		///  Invoked when an instant message is recieved, edited, or deleted.
		/// </summary>
		event EventHandler<MessageBottle> MessageTube;

		/// <summary>
		///  Invoked when an entry is added, modified, or removed from a list.
		/// </summary>
		event EventHandler<ListBottle> ListTube;

		/// <summary>
		///  Display name of the protocol or service. This will be shown directly to the user, so make it something concise, readable and recognisable (e.g. Floop)
		/// </summary>
		string Name { get; }

		/// <summary>
		///  Internal name of the plugin, ideally without any spaces, uppercase characters or special characters (e.g. skymu-floop-plugin)
		/// </summary>
		string InternalName { get; }

		/// <summary>
		///  Array of authentication types supported by the plugin. OAuth, Passwordless, and Standard (Standard is most commonly used).
		/// </summary>
		AuthTypeInfo[] AuthenticationTypes { get; }

		/// <summary>
		///  True if the plugin supports servers (most don't)
		/// </summary>
		bool SupportsServers { get; }

		/// <summary>
		///  Timeout for typing status
		/// </summary>
		int TypingTimeout { get; }

		/// <summary>
		///  Repeat interval for typing status
		/// </summary>
		int TypingRepeat { get; }

		/// <summary>
		///  Stores credential for future auto-login. This is called after a successful login, and the returned SavedCredential object is stored in the database.
		/// </summary>
		Task<SavedCredential> StoreCredential();

		/// <summary>
		///  Returns a string that can be used to generate a QR code for QR code authentication.This is only called if AuthenticationType includes QRCode.
		/// </summary>
		Task<string> GetQRCode();

		/// <summary>
		///  Step 1 of the login system, called when you click 'Sign in' on the Login window.
		/// </summary>
		Task<LoginResult> Authenticate(AuthenticationMethod auth_type, string username, string password);

		/// <summary>
		///  Authenticate with saved credentials
		/// </summary>
		Task<LoginResult> Authenticate(SavedCredential credential);

		/// <summary>
		///  Step 2 of the login system, this is used for Multi-Factor Authentication. (TOTP, QR)
		/// </summary>
		Task<LoginResult> AuthenticateTwoFA(string code);

		/// <summary>
		///  Sends a message. Returns true on success.
		/// </summary>
		Task<bool> SendMessage(
			Conversation conversation,
			string text = null,
			Attachment attachment = null,
			string parent_message_id = null,
			bool action = false,
			CancellationToken cancellationToken = default
		);

		/// <summary>
		///  Edits a message. Returns true on success.
		/// </summary>
		Task<bool> EditMessage(Conversation conversation, string message_id, string new_text);

		/// <summary>
		///  Deletes a message. Returns true on success.
		/// </summary>
		Task<bool> DeleteMessage(Conversation conversation, string message_id);

		/// <summary>
		///  Returns a User object with information about the logged-in user.
		/// </summary>
		Task<User> GetUserInfo();

		/// <summary>
		///  Fetches a list of the user's contacts.
		/// </summary>
		Task<List<DirectMessage>> FetchContacts();

		/// <summary>
		///  Fetches a list of the user's conversations.
		/// </summary>
		Task<List<Conversation>> FetchConversations();

		/// <summary>
		///  Fetches a list of servers the user is in.
		/// </summary>
		Task<List<Server>> FetchServers();

		/// <summary>
		///  Fetch an amount of messages from a particular conversation. Multiple fetch types supported.
		/// </summary>
		Task<List<ConversationItem>> FetchMessages(
			Conversation conversation,
			Fetch fetch_type = Fetch.Newest,
			int message_count = 50,
			string identifier = null
		);

		/// <summary>
		///  Disposes or cleans up static objects, fields, etc. This is called when signing out.
		/// </summary>
		void Dispose();
		Task PopulateAvatarImage(Metadata owner);

		/// <summary>
		///  Configurations for various types of clickable items (hyperlinks) in messages that correspond to protocol commands, like user profile, link to a certain channel, etc.
		/// </summary>
		ClickableConfiguration[] ClickableConfigurations { get; }

		/// <summary>
		///  Display names and ID's of users currently typing in the active conversation.
		/// </summary>
		ObservableCollection<User> TypingUsersList { get; }

		/// <summary>
		///  Sets your connection status. Examples: online, offline, away, do not disturb.
		/// </summary>
		Task<bool> SetConnectionStatus(PresenceStatus status);

		/// <summary>
		///  Sets your mood (text status), i.e. "Feeling good!" or "Please don't contact me right now..." et cetera.
		/// </summary>
		Task<bool> SetMood(string status); // sets text status

		/// <summary>
		///  Sets your typing status to true (you are typing) or false (you are not typing)
		/// </summary>
		Task<bool> SetTyping(string idenfitier, bool typing);
	}

	/// <summary>
	///  This interface is dedicated to voice and video calling. Implement it if your plugin supports calls.
	/// </summary>
	public interface ICall
	{
		/// <summary>
		///  True if the plugin supports video calls, otherwise false.
		/// </summary>
		bool SupportsVideoCalls { get; }

		/// <summary>
		///  Invoke when there is an incoming call.
		/// </summary>
		event EventHandler<CallBottle> IncomingCallTube;

		/// <summary>
		///  Invoke when the call state changes (i.e. remote user declined, accepted, or hung up)
		/// </summary>
		event EventHandler<CallBottle> CallStateChangedTube;

		/// <summary>
		///  Start a new voice call in the specified conversation.
		/// </summary>
		Task<ActiveCall> StartCall(Conversation conversation, bool is_video_call, bool start_muted);

		/// <summary>
		///  Answer an incoming call from the specified conversation.
		/// </summary>
		Task<ActiveCall> AnswerCall(Conversation conversation);

		/// <summary>
		///  Decline an incoming call from the specified conversation.
		/// </summary>
		Task<bool> DeclineCall(Conversation conversation);

		/// <summary>
		///  End an ongoing call from the specified conversation.
		/// </summary>
		Task<bool> EndCall(ActiveCall call);

		/// <summary>
		///  Signal to the plugin that you're muted or unmuted. Some platforms use this to display a microphone status icon next to your profile while in call.
		/// </summary>
		Task<bool> SetMuted(ActiveCall call, bool muted);

		/// <summary>
		///  Signal to the plugin that your video has been turned on/off.
		/// </summary>
		Task<bool> SetVideoEnabled(ActiveCall call, bool enabled);
	}

	/// <summary>
	///  Optional interface for plugins whose protocol tracks unread state on the server.
	///  Implement this in addition to ICore. Plugins that do not implement it keep the
	///  host's local unread behaviour (increment on receive, clear when opened).
	/// </summary>
	public interface IUnread
	{
		/// <summary>
		///  Asks the service to mark a conversation as read. seenUpToMessageId is the last
		///  message the user has actually seen, for protocols that need an explicit id.
		///  Returns true when the service accepted the update.
		/// </summary>
		Task<bool> MarkAsRead(Conversation conversation, string seenUpToMessageId = null);

		/// <summary>
		///  Invoked when the service reports an authoritative unread count for a conversation.
		///  The host treats the count as an absolute value, not an increment.
		/// </summary>
		event EventHandler<UnreadBottle> UnreadTube;
	}

	/// <summary>
	///  Methods related to CAPTCHA solving.
	/// </summary>
	public interface ICaptcha
	{
		/// <summary>
		///  Returns the solved token, or null if the user cancelled.
		/// </summary>
		Func<CaptchaRequest, Task<string>> CaptchaSolver { get; set; }
	}

	/// <summary>
	///  Methods related to contacts, conversations and servers
	/// </summary>
	public interface IListManagement
	{
		/// <summary>
		///  Step 1 of 2, find for contacts. return a dummy one, like "Add me!" if your protocol does not support finding
		/// </summary>
		Task<Metadata[]> FindNewContact(string query);

		/// <summary>
		///  Step 2 of 2, actually add the contact
		/// </summary>
		Task<bool> AddContact(Metadata metadatas, string message);
	}

	public interface IExtras
	{
		/// <summary>
		///  Extras can be invoked through a dedicated "extras" menu of your application, or other ways if you wish.
		/// </summary>
		ObservableCollection<ExtraConfiguration> ExtraConfigurations { get; }
	}

	public interface IForum
	{
		Task<List<ForumPost>> FetchForumPosts(ServerChannel forumChannel);
	}

	public interface IProfile
	{
		Task PopulateProfileData(User user);
	}

	public interface IReactions
	{
		Task<bool> AddReaction(Conversation conversation, string message_id, MessageReaction reaction);
		Task<bool> RemoveReaction(Conversation conversation, string message_id, MessageReaction reaction);
	}

    /// <summary>
    /// If your plugin saves and reads back any form of preferences or settings, it is highly recommended you implement this interface.
    /// </summary>
    public interface IPluginSettingsStore
    {
        string GetString(string pluginInternalName, PluginSettingScope scope, string key, string defaultValue, string userIdentifier);
        void SetString(string pluginInternalName, PluginSettingScope scope, string key, string value, string userIdentifier);
        bool GetBool(string pluginInternalName, PluginSettingScope scope, string key, bool defaultValue, string userIdentifier);
        void SetBool(string pluginInternalName, PluginSettingScope scope, string key, bool value, string userIdentifier);
        int GetInt(string pluginInternalName, PluginSettingScope scope, string key, int defaultValue, string userIdentifier);
        void SetInt(string pluginInternalName, PluginSettingScope scope, string key, int value, string userIdentifier);
    }

    /// <summary>
    ///  If your plugin supports group calling with a list of participants (e.g. Tom and Jerry are 
	///  in this call, instead of just "Connected to group call"), which most SHOULD, implement this.
    /// </summary>
    public interface ICallParticipants
    {
        /// <summary>
        ///  Invoke with the full list of connected users whenever someone joins or leaves.
        /// </summary>
        event EventHandler<CallParticipantsBottle> CallParticipantsTube;
    }
}
