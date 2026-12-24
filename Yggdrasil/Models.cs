/*==========================================================*/
// Yggdrasil API copyright � OmegaAOL 2026.
/*==========================================================*/
// License: https://opensource.org/license/mit
// SPDX-License-Identifier: MIT
/*==========================================================*/

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Xml.Linq;
using Yggdrasil.Enumerations;

namespace Yggdrasil.Models
{
    public abstract class Metadata : INotifyPropertyChanged
    {
        private string _displayName;
        private string _description;
        private byte[] _avatar;
        private string _avatarHash;

        public string Identifier { get; set; }

        public string DisplayName
        {
            get => _displayName;
            set => Set(ref _displayName, value, nameof(DisplayName));
        }

        public byte[] Avatar
        {
            get => _avatar;
            set => Set(ref _avatar, value, nameof(Avatar));
        }

        public string AvatarHash
        {
            get => _avatarHash;
            set => Set(ref _avatarHash, value, nameof(AvatarHash));
        }

        public string Description
        {
            get => _description;
            set => Set(ref _description, value, nameof(Description));
        }

        protected Metadata(
            string displayName,
            string identifier,
            byte[] avatar = null,
            string description = null,
            string avatar_hash = null
        )
        {
            _displayName = displayName;
            Identifier = identifier;
            _avatar = avatar;
            _avatarHash = avatar_hash;
            _description = description;
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected void Set<T>(ref T field, T value, string name)
        {
            if (Equals(field, value))
                return;
            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }

    public abstract class Participant : Metadata
    {
        protected Participant(string displayName, string identifier, byte[] avatar = null, string avatar_hash = null)
            : base(displayName, identifier, avatar, null, avatar_hash) { }
    }

    public class Role : Metadata
    {
        private uint _hex_color;
        private bool _hoist;
        private bool _mentionable;
        private int _position;
        private ulong _permissions;

        public uint HexColor
        {
            get => _hex_color;
            set => Set(ref _hex_color, value, nameof(HexColor));
        }

        public bool Hoist
        {
            get => _hoist;
            set => Set(ref _hoist, value, nameof(Hoist));
        }

        public bool Mentionable
        {
            get => _mentionable;
            set => Set(ref _mentionable, value, nameof(Mentionable));
        }

        /// <summary>
        /// Role priority. Higher values take precedence when several roles have colors.
        /// </summary>
        public int Position
        {
            get => _position;
            set => Set(ref _position, value, nameof(Position));
        }

        /// <summary>
        /// Raw permission bits for the role (kept as 64-bit for Discord's permission set).
        /// </summary>
        public ulong Permissions
        {
            get => _permissions;
            set => Set(ref _permissions, value, nameof(Permissions));
        }

        public Role(
            string title,
            string identifier,
            uint hex_color = 0,
            byte[] avatar = null,
            bool hoist = false,
            bool mentionable = false,
            int position = 0,
            ulong permissions = 0,
            string avatar_hash = null
        ) : base(title, identifier, avatar, null, avatar_hash)
        {
            _hex_color = hex_color;
            _hoist = hoist;
            _mentionable = mentionable;
            _position = position;
            _permissions = permissions;
        }

        /// <summary>
        /// Returns the color of the highest-priority colored role, or 0 when none of the
        /// supplied roles defines a color. Ties are broken by taking the later role in
        /// the supplied order (server APIs normally list roles in ascending priority).
        /// </summary>
        public static uint GetHighestColor(IEnumerable<Role> roles)
        {
            if (roles == null)
                return 0;

            Role best = null;
            foreach (Role role in roles)
            {
                if (role == null || role.HexColor == 0)
                    continue;

                if (best == null || role.Position >= best.Position)
                    best = role;
            }

            return best == null ? 0 : best.HexColor;
        }
    }

    public class User : Participant
    {
        private string _status;
        private string _username;
        private PresenceStatus _presence_status;
        private string _pronouns;
        private DateTime? _creationDate;
        private string _bio;
        private int _mutualFriends;
        private int _mutualServers;
        private List<KeyValuePair<string, string>> _additionalInfo;
        private bool _hasRichProfile;

        public string Status
        {
            get => _status;
            set => Set(ref _status, value, nameof(Status));
        }

        public string Username
        {
            get => _username;
            set => Set(ref _username, value, nameof(Username));
        }

        public PresenceStatus ConnectionStatus
        {
            get => _presence_status;
            set => Set(ref _presence_status, value, nameof(ConnectionStatus));
        }

        public string Pronouns
        {
            get => _pronouns;
            set => Set(ref _pronouns, value, nameof(Pronouns));
        }

        public DateTime? CreationDate
        {
            get => _creationDate;
            set => Set(ref _creationDate, value, nameof(CreationDate));
        }

        public string Biography
        {
            get => _bio;
            set => Set(ref _bio, value, nameof(Biography));
        }

        public int MutualFriends
        {
            get => _mutualFriends;
            set => Set(ref _mutualFriends, value, nameof(MutualFriends));
        }

        public int MutualServers
        {
            get => _mutualServers;
            set => Set(ref _mutualServers, value, nameof(MutualServers));
        }

        public List<KeyValuePair<string, string>> AdditionalInfo
        {
            get => _additionalInfo;
            set => Set(ref _additionalInfo, value, nameof(AdditionalInfo));
        }

        public bool HasRichProfile
        {
            get => _hasRichProfile;
            set => Set(ref _hasRichProfile, value, nameof(HasRichProfile));
        }

        public User(
            string display_name,
            string username,
            string identifier,
            string status = null,
            PresenceStatus presence_status = PresenceStatus.Offline,
            byte[] avatar = null,
            string avatar_hash = null,
            string pronouns = null,
            DateTime? creation_date = null,
            string bio = null,
            int mutual_friends = 0,
            int mutual_servers = 0,
            List<KeyValuePair<string, string>> additional_info = null,
            bool has_rich_profile = false
        )
            : base(display_name, identifier, avatar, avatar_hash)
        {
            _username = username;
            _status = status;
            _presence_status = presence_status;
            _pronouns = pronouns;
            _creationDate = creation_date;
            _bio = bio;
            _mutualFriends = mutual_friends;
            _mutualServers = mutual_servers;
            _additionalInfo = additional_info;
            _hasRichProfile = has_rich_profile;
        }
    }

    public abstract class Conversation : Metadata
    {
        private int _unreadCount;
        private DateTime _lastMessageTime;

        public int UnreadCount
        {
            get => _unreadCount;
            set => Set(ref _unreadCount, value, nameof(UnreadCount));
        }

        public DateTime LastMessageTime
        {
            get => _lastMessageTime;
            set => Set(ref _lastMessageTime, value, nameof(LastMessageTime));
        }

        protected Conversation(
            string display_name,
            string identifier,
            int unread_count,
            byte[] profile_picture = null,
            DateTime? last_message_time = null,
            string description = null,
            string avatar_hash = null
        )
            : base(display_name, identifier, profile_picture, description, avatar_hash)
        {
            _unreadCount = unread_count;
            _lastMessageTime = last_message_time ?? DateTime.Now;
        }
    }

    public class DirectMessage : Conversation
    {
        public User Partner { get; }

        public DirectMessage(
            User partner,
            int unread_count,
            string identifier,
            DateTime? last_message_time = null
        )
            : base(
                partner.DisplayName,
                identifier,
                unread_count,
                partner.Avatar,
                last_message_time,
                null,
                partner.AvatarHash
            )
        {
            Partner = partner;
        }
    }

    public class Group : Conversation
    {
        private User[] _members;

        public User[] Members
        {
            get => _members;
            set => Set(ref _members, value, nameof(Members));
        }

        public Group(
            string name,
            string identifier,
            int unread_count,
            User[] members,
            byte[] profile_picture = null,
            DateTime? last_message_time = null,
            string avatar_hash = null
        )
            : base(name, identifier, unread_count, profile_picture, last_message_time, null, avatar_hash)
        {
            _members = members;
        }
    }

    public class Server : Metadata
    {
        private List<ServerMember> _members;
        private List<Role> _roles;
        private List<ServerChannel> _channels;
        private ObservableCollection<object> _groupedChannels;
        private int _memberCount;
        private int _position;
        private string _invite;

        public List<ServerMember> Members
        {
            get => _members;
            set => Set(ref _members, value, nameof(Members));
        }

        public List<Role> Roles
        {
            get => _roles;
            set => Set(ref _roles, value, nameof(Roles));
        }

        public List<ServerChannel> Channels
        {
            get => _channels;
            set => Set(ref _channels, value, nameof(Channels));
        }

        public ObservableCollection<object> GroupedChannels
        {
            get => _groupedChannels;
            set => Set(ref _groupedChannels, value, nameof(GroupedChannels));
        }

        public int MemberCount
        {
            get => _memberCount;
            set => Set(ref _memberCount, value, nameof(MemberCount));
        }

        public int Position
        {
            get => _position;
            set => Set(ref _position, value, nameof(Position));
        }

        public string Invite
        {
            get => _invite;
            set => Set(ref _invite, value, nameof(Invite));
        }

        public Dictionary<string, string> CategoryMap { get; set; }

        public Server(
            string name,
            string identifier,
            List<ServerMember> members,
            List<Role> roles,
            List<ServerChannel> channels,
            byte[] profile_picture = null,
            Dictionary<string, string> category_map = null,
            int member_count = 0,
            string description = null,
            int position = 0,
            string invite = null,
            string avatar_hash = null
        )
            : base(name, identifier, profile_picture, description, avatar_hash)
        {
            _members = members;
            _roles = roles;
            _channels = channels;
            CategoryMap = category_map ?? new Dictionary<string, string>();
            _groupedChannels = new ObservableCollection<object>();
            _memberCount = member_count == 0 && members != null ? members.Count : member_count;
            _invite = invite;
            _position = position;
        }
    }

    public class ServerChannel : Conversation
    {
        public string ParentServerID { get; }
        public ChannelType ChannelType { get; }
        public string CategoryID { get; }
        public int Position { get; }

        public ServerChannel(
            string name,
            string identifier,
            string parent_server_id,
            int unread_count,
            ChannelType channel_type,
            string category_id = null,
            int position = 0,
            string description = null
        )
            : base(name, identifier, unread_count, null, null, description)
        {
            ParentServerID = parent_server_id;
            Description = description;
            ChannelType = channel_type;
            CategoryID = category_id;
            Position = position;
        }
    }

    public class ForumPost : ServerChannel
    {
        public string ForumChannelID { get; }
        public DateTime CreatedAt { get; }
        public int MessageCount { get; set; }

        public ForumPost(
            string name,
            string identifier,
            string parent_server_id,
            string forum_channel_id,
            int unread_count,
            string category_id = null,
            int position = 0,
            string description = null,
            DateTime? created_at = null,
            DateTime? last_message_time = null,
            int message_count = 0
        )
            : base(name, identifier, parent_server_id, unread_count, ChannelType.Standard, category_id, position, description)
        {
            ForumChannelID = forum_channel_id;
            CreatedAt = created_at ?? DateTime.MinValue;
            LastMessageTime = last_message_time ?? CreatedAt;
            MessageCount = message_count;
        }
    }

    public class ServerMember
    {
        public User User { get; }
        public List<Role> Roles { get; }
        public string Nickname { get; set; }
        public DateTime? JoinDate { get; }

        public ServerMember(User user, List<Role> roles = null, string nickname = null, DateTime? join_date = null)
        {
            User = user;
            Roles = roles ?? new List<Role>();
            Nickname = nickname;
            JoinDate = join_date;
        }

        /// <summary>
        /// Color of this member's highest-priority colored role, or 0 when no role sets a color.
        /// </summary>
        public uint GetRoleColor() => Role.GetHighestColor(Roles);

    }

    public class Attachment : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        private bool _isUploading;
        private double _uploadProgress;

        public string Name { get; set; }
        public byte[] File { get; set; }
        public string Url { get; set; }
        public AttachmentType Type { get; set; }
        public long Size { get; set; }
        public bool IsDownloaded { get; set; }
        public string FilePath { get; set; }
        public string MessageIdentifier { get; set; }
        public Action CancelUpload { get; set; }

        public bool IsUploading
        {
            get => _isUploading;
            set
            {
                if (_isUploading == value) return;
                _isUploading = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsUploading)));
            }
        }

        public double UploadProgress
        {
            get => _uploadProgress;
            set
            {
                double clamped = Math.Max(0, Math.Min(100, value));
                if (_uploadProgress == clamped) return;
                _uploadProgress = clamped;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(UploadProgress)));
            }
        }

        public Attachment(byte[] file, string name)
        {
            File = file;
            Name = name;
            Type = AttachmentType.File;
            Size = file?.Length ?? 0;
            IsDownloaded = file != null && file.Length > 0;
        }

        public Attachment(byte[] file, string name, string url, AttachmentType type)
            : this(file, name, url, type, file?.Length ?? 0) { }

        public Attachment(byte[] file, string name, string url, AttachmentType type, long size)
        {
            File = file;
            Name = name;
            Url = url;
            Type = type;
            Size = size > 0 ? size : (file?.Length ?? 0);
            IsDownloaded = file != null && file.Length > 0;
        }

        public Attachment(string location_url, string name)
        {
            Url = location_url;
            Name = name;
            Size = 0;
            IsDownloaded = false;
        }

        public Attachment(string location_url, string name, AttachmentType type, long size = 0)
        {
            Url = location_url;
            Name = name;
            Type = type;
            Size = size;
            IsDownloaded = false;
        }
    }

    public class AuthTypeInfo
    {
        public AuthenticationMethod AuthType { get; set; }
        public string CustomTextUsername { get; set; }
        public string CustomTextPassword { get; set; }
        public string CustomTextAuthType { get; set; }
        public string Url { get; set; }

        public AuthTypeInfo(
            AuthenticationMethod type,
            string custom_text_username_field = null,
            string custom_text_auth_type = null,
            string custom_text_password_field = null
        )
        {
            AuthType = type;
            CustomTextAuthType = custom_text_auth_type;
            CustomTextUsername = custom_text_username_field;
            CustomTextPassword = custom_text_password_field;
        }
    }

    public class SavedCredential
    {
        public User User { get; }
        public string PasswordOrToken { get; }
        public string Plugin { get; }
        public bool AutoLogin { get; set; }
        public AuthenticationMethod AuthenticationType { get; }

        public SavedCredential(
            User user,
            string password_or_token,
            AuthenticationMethod authentication_type,
            string plugin,
            bool auto_login = true
        )
        {
            User = user;
            PasswordOrToken = password_or_token;
            AuthenticationType = authentication_type;
            Plugin = plugin;
            AutoLogin = auto_login;
        }
    }

    public abstract class ConversationItem
    {
        public DateTime Time { get; set; } // Time when the item was sent. If your server API returns send_started and send_completed (for example) use send_completed.
        public string Identifier { get; set; } // Unique identifier for the item
        public string ConversationId { get; set; } // Identifier of the conversation that the item is in
    }

    public class PollAnswer : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        private int _id;
        private string _text;
        private int _votes;
        private bool _meVoted;

        public int Id
        {
            get => _id;
            set
            {
                if (_id == value) return;
                _id = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Id)));
            }
        }

        public string Text
        {
            get => _text;
            set
            {
                if (_text == value) return;
                _text = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Text)));
            }
        }

        public int Votes
        {
            get => _votes;
            set
            {
                if (_votes == value) return;
                _votes = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Votes)));
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(VoteLabel)));
            }
        }

        public bool MeVoted
        {
            get => _meVoted;
            set
            {
                if (_meVoted == value) return;
                _meVoted = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(MeVoted)));
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(VoteLabel)));
            }
        }

        public string VoteLabel
        {
            get
            {
                if (MeVoted)
                    return Votes == 1 ? "1 vote, including me" : Votes + " votes, including me";
                return Votes == 1 ? "1 vote" : Votes + " votes";
            }
        }
    }

    public class Poll : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        private string _question;
        private bool _isClosed;
        private bool _allowMultiselect;
        private ObservableCollection<PollAnswer> _answers = new ObservableCollection<PollAnswer>();

        public string Question
        {
            get => _question;
            set
            {
                if (_question == value) return;
                _question = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Question)));
            }
        }

        public bool IsClosed
        {
            get => _isClosed;
            set
            {
                if (_isClosed == value) return;
                _isClosed = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsClosed)));
            }
        }

        public bool AllowMultiselect
        {
            get => _allowMultiselect;
            set
            {
                if (_allowMultiselect == value) return;
                _allowMultiselect = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(AllowMultiselect)));
            }
        }

        public ObservableCollection<PollAnswer> Answers
        {
            get => _answers;
            set
            {
                _answers = value ?? new ObservableCollection<PollAnswer>();
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Answers)));
            }
        }
    }

    public class MessageReaction : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        private int _count;
        private bool _me;
        private string _emoji;
        private string _emojiId;
        private string _emojiName;
        private bool _isCustom;

        public string Emoji
        {
            get => _emoji;
            set
            {
                if (_emoji == value) return;
                _emoji = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Emoji)));
            }
        }

        public string EmojiId
        {
            get => _emojiId;
            set
            {
                if (_emojiId == value) return;
                _emojiId = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(EmojiId)));
            }
        }

        public string EmojiName
        {
            get => _emojiName;
            set
            {
                if (_emojiName == value) return;
                _emojiName = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(EmojiName)));
            }
        }

        public bool IsCustom
        {
            get => _isCustom;
            set
            {
                if (_isCustom == value) return;
                _isCustom = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsCustom)));
            }
        }

        public int Count
        {
            get => _count;
            set
            {
                if (_count == value) return;
                _count = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Count)));
            }
        }

        public bool Me
        {
            get => _me;
            set
            {
                if (_me == value) return;
                _me = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Me)));
            }
        }
    }

    public class Message : ConversationItem
    {
        public User Author { get; set; } // Who sent the message
        public string Text { get; set; } // Message body
        public Attachment[] Attachments { get; set; } // Media or files attached to the message
        public Message ParentMessage { get; set; } // Parent message, if applicable (e.g. this message is a reply to another message)
        public bool IsForwarded { get; set; }

        // Role color of the author in the server this message came from; 0 means no role color.
        public uint RoleColor { get; set; }

        public ObservableCollection<MessageReaction> Reactions { get; set; }
        public Poll Poll { get; set; }

        public string PreviousMessageIdentifier { get; set; } // TODO: TO BE REMOVED!!
        public bool PreviousMessageIsAction { get; set; } // TODO: REMOVE THIS TOO!!!

        public Message(
            string identifier,
            User author,
            DateTime time,
            string text = null,
            Attachment[] attachments = null,
            Message parent_message = null,
            bool is_forwarded = false,
            uint role_color = 0,
            ObservableCollection<MessageReaction> reactions = null,
            Poll poll = null
        )
        {
            Identifier = identifier;
            Author = author;
            Text = text;
            Time = time;
            Attachments = attachments;
            ParentMessage = parent_message;
            IsForwarded = is_forwarded;
            RoleColor = role_color;
            Reactions = reactions ?? new ObservableCollection<MessageReaction>();
            Poll = poll;
        }
    }

    public class ActionMessage : Message
    {
        public ActionMessage(
            string identifier,
            User sender,
            DateTime time,
            string text = null,
            Attachment[] attachments = null,
            Message parent_message = null,
            bool is_forwarded = false,
            uint role_color = 0,
            ObservableCollection<MessageReaction> reactions = null,
            Poll poll = null
        )
            : base(identifier, sender, time, text, attachments, parent_message, is_forwarded, role_color, reactions, poll) { }
    }

    public class CallStartedNotice : ConversationItem
    {
        public User StartedBy { get; set; }
        public bool IsVideoCall { get; set; } // Set to true if the call is video

        public CallStartedNotice(User started_by, bool is_video_call, DateTime time)
        {
            StartedBy = started_by;
            Time = time;
            IsVideoCall = is_video_call;
        }
    }

    public class CallEndedNotice : ConversationItem
    {
        public User StartedBy { get; set; }
        public TimeSpan Duration { get; set; } // Length of call
        public bool IsVideoCall { get; set; } // Set to true if the call was video

        public CallEndedNotice(
            User started_by,
            TimeSpan duration,
            bool is_video_call,
            DateTime time
        ) // time here is when the "Call ended" notification was sent, not when call started
        {
            StartedBy = started_by;
            Duration = duration;
            Time = time;
            IsVideoCall = is_video_call;
        }
    }

    public class PollClosedNotice : ConversationItem
    {
        public User Author { get; set; }
        public string PollName { get; set; }
        public string WinningAnswer { get; set; }
        public int WinningPercentage { get; set; }

        public PollClosedNotice(User author, string poll_name, string winning_answer, int winning_percentage, DateTime time)
        {
            Author = author;
            PollName = poll_name;
            WinningAnswer = winning_answer;
            WinningPercentage = winning_percentage;
            Time = time;
        }
    }

    public class ClickableConfiguration
    {
        public string DelimiterLeft { get; set; } // left delimiter for clickable item, e.g. '<@', '@'.
        public string DelimiterRight { get; set; } // right delimiter for clickable item, e.g. '>'. Space means left-only delimitation in practice.
        public ClickableItemType Type { get; set; } // items that are clickable within the clickability delimiter range

        public ClickableConfiguration(
            ClickableItemType type,
            string delimiter_left,
            string delimiter_right
        )
        {
            DelimiterLeft = delimiter_left;
            DelimiterRight = delimiter_right;
            Type = type;
        }
    }

    public class ExtraConfiguration
    {
        public string title { get; set; }
        public string description { get; set; }
        public Action onRun { get; set;  }

        public ExtraConfiguration(
            string title,
            Action onRun,
            string description = null
        )
        {
            this.title = title;
            this.description = description;
            this.onRun = onRun;
        }
    }

    public class CaptchaRequest
    {
        public string SiteKey { get; set; }
        public string RqData { get; set; }
        public string RqToken { get; set; }
        public string Service { get; set; }
        public string Host { get; set; }
    }

    public class ActiveCall
    {
        public string CallId { get; }
        public Conversation Conversation { get; }
        public bool IsVideo { get; }
        public CallState State { get; set; }
        public DateTime StartedAt { get; }
        public User[] Participants { get; set; }

        public ActiveCall(
            string call_id,
            Conversation conversation,
            bool is_video,
            User[] participants
        )
        {
            CallId = call_id;
            Conversation = conversation;
            IsVideo = is_video;
            StartedAt = DateTime.UtcNow;
            Participants = participants;
            State = CallState.Ringing;
        }
    }
}
