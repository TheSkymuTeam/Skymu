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
// Modern database format for Skymu. This replaces the legacy
// Skype-compatible database used in older versions. You can
// still export a Skype-compatible database from Settings.
/*==========================================================*/

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Microsoft.Data.Sqlite;
using Skymu.Forms;
using Skymu.Forms.Pages;
using Skymu.Settings;
using Skymu.UI;
using Yggdrasil.Enumerations;
using Yggdrasil.Models;

namespace Skymu.Database
{
    public enum AvatarKind
    {
        User,
        Group,
        Server,
    }

    public sealed class AvatarRecord
    {
        public AvatarKind Kind { get; }
        public string Identity { get; }
        public string Hash { get; }
        public byte[] Image { get; }

        public AvatarRecord(AvatarKind kind, string identity, string hash, byte[] image)
        {
            Kind = kind;
            Identity = identity;
            Hash = hash;
            Image = image;
        }
    }

    public partial class DatabaseManager
    {
        #region Definitions

        // Bump on breaking schema changes. This is stored in the database and used to detect incompatible versions.
        private const int SchemaVersion = 1;

        private enum ConversationType
        {
            Direct = 1,
            Group = 2,
            Channel = 3,
        }

        private enum MessageKind
        {
            Text = 1,
            Action = 2,
            CallStarted = 3,
            CallEnded = 4,
        }

        private enum AttachmentKind
        {
            Image = 1,
            File = 2,
        }

        internal string DbPath;
        public AccountsTable Accounts { get; private set; }
        public ContactsTable Contacts { get; private set; }
        public ConversationsTable Conversations { get; private set; }
        public ParticipantsTable Participants { get; private set; }
        public MessagesTable Messages { get; private set; }
        public ServersTable Servers { get; private set; }
        public AvatarsTable Avatars { get; private set; }

        internal Dictionary<string, User> _contactMap;

        public DatabaseManager(User user, string custom_db_folder = null)
        {
            string folderPath = string.IsNullOrEmpty(custom_db_folder)
                ? Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    Universal.NAME,
                    Universal.Plugin.InternalName,
                    SanitizeFolderName(user.Identifier)
                )
                : custom_db_folder;

            Directory.CreateDirectory(folderPath);
            DbPath = Path.Combine(folderPath, "skymu.db");

            Accounts = new AccountsTable(this);
            Contacts = new ContactsTable(this);
            Conversations = new ConversationsTable(this);
            Participants = new ParticipantsTable(this);
            Messages = new MessagesTable(this);
            Servers = new ServersTable(this);
            Avatars = new AvatarsTable(this);

            EnsureSchema(folderPath, user);
        }

        #endregion

        #region Schema

        private const string Schema =
            @"
			CREATE TABLE users (
				id              TEXT NOT NULL PRIMARY KEY,
				username        TEXT,
				display_name    TEXT,
				status_text     TEXT
			) WITHOUT ROWID;

			CREATE TABLE accounts (
				user_id         TEXT NOT NULL PRIMARY KEY REFERENCES users(id)
			) WITHOUT ROWID;

			CREATE TABLE contacts (
				user_id         TEXT NOT NULL PRIMARY KEY REFERENCES users(id)
			) WITHOUT ROWID;

			CREATE TABLE servers (
				id              TEXT NOT NULL PRIMARY KEY,
				name            TEXT,
				description     TEXT,
				invite          TEXT,
				member_count    INTEGER,
				position        INTEGER
			) WITHOUT ROWID;

			CREATE TABLE conversations (
				id              TEXT NOT NULL PRIMARY KEY,
				type            INTEGER NOT NULL,
				title           TEXT,
				partner_id      TEXT REFERENCES users(id),
				server_id       TEXT,
				last_message_at INTEGER,
				unread_count    INTEGER NOT NULL DEFAULT 0
			) WITHOUT ROWID;

			CREATE TABLE participants (
				conversation_id TEXT NOT NULL REFERENCES conversations(id) ON DELETE CASCADE,
				user_id         TEXT NOT NULL REFERENCES users(id),
				PRIMARY KEY (conversation_id, user_id)
			) WITHOUT ROWID;

			CREATE TABLE messages (
				seq              INTEGER PRIMARY KEY,
				conversation_id  TEXT NOT NULL REFERENCES conversations(id) ON DELETE CASCADE,
				message_id       TEXT,
				kind             INTEGER NOT NULL,
				author_id        TEXT REFERENCES users(id),
				author_name      TEXT,
				sent_at          INTEGER NOT NULL,
				body             TEXT,
				reply_to_id      TEXT,
				call_duration_ms INTEGER,
				UNIQUE (conversation_id, message_id)
			);
			CREATE INDEX ix_messages_time ON messages (conversation_id, sent_at, seq);

			CREATE TABLE attachments (
				message_seq     INTEGER NOT NULL REFERENCES messages(seq) ON DELETE CASCADE,
				position        INTEGER NOT NULL,
				kind            INTEGER NOT NULL,
				name            TEXT NOT NULL,
				url             TEXT,
				size            INTEGER NOT NULL DEFAULT 0,
				local_path      TEXT,
				PRIMARY KEY (message_seq, position)
			) WITHOUT ROWID;

			CREATE TABLE reactions (
				message_seq     INTEGER NOT NULL REFERENCES messages(seq) ON DELETE CASCADE,
				position        INTEGER NOT NULL,
				emoji           TEXT,
				emoji_id        TEXT,
				emoji_name      TEXT,
				is_custom       INTEGER NOT NULL,
				count           INTEGER NOT NULL,
				me              INTEGER NOT NULL,
				PRIMARY KEY (message_seq, position)
			) WITHOUT ROWID;

			CREATE TABLE avatars (
				kind            TEXT NOT NULL,
				owner_id        TEXT NOT NULL,
				hash            TEXT,
				image           BLOB,
				PRIMARY KEY (kind, owner_id)
			) WITHOUT ROWID;";

        private void EnsureSchema(string folderPath, User user)
        {
            var messages = new List<string>();

            // legacy database path
            if (File.Exists(Path.Combine(folderPath, "main.db")) && File.Exists(Path.Combine(folderPath, "config.xml")))
            {
                try
                {
                    SqliteConnection.ClearAllPools();
                    string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                    string name = SanitizeFileName($"{Universal.NAME}-legacybackup-{Universal.Plugin?.Name}-{user?.Identifier}", "legacybackup");
                    string target = Path.Combine(desktop, name);
                    if (File.Exists(target) || Directory.Exists(target))
                        target = Path.Combine(desktop, name + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
                    Directory.Move(folderPath, target);
                    Directory.CreateDirectory(folderPath);
                    messages.Add(
                        $"{Universal.NAME} found a legacy Skype-style database for this account. It was moved to your desktop as \"{Path.GetFileName(target)}\", and a new, empty database has been created.");
                }
                catch (Exception ex)
                {
                    Trace.WriteLine($"[DATABASE] Failed to move legacy folder {folderPath}: {ex.Message}");
                    try { Directory.CreateDirectory(folderPath); } catch { }
                }
            }

            long version = ReadSchemaVersion();
            string backupRoot = Path.Combine(folderPath, "skymu_db_backup");
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");

            if (version != 0 && version != SchemaVersion) // older database path
            {
                string backupDir = Path.Combine(backupRoot, $"v{version}-{stamp}");
                SqliteConnection.ClearAllPools();
                MoveDatabase(folderPath, "skymu.db", backupDir);

                Trace.WriteLine($"[DATABASE] Incompatible database set aside in {backupDir}");
                messages.Add(
                    $"{Universal.NAME} found a database for this account made by an incompatible version of the database manager " +
                    $"(v{version}, while this version uses v{SchemaVersion}). A new, empty database has been created for you.\n\n" +
                    $"Your old database is backed up at\n{backupDir}");
                version = 0; 
            }

            using (SqliteConnection connection = CreateConnection())
            {
                Execute(connection, null, "PRAGMA journal_mode=WAL;");

                if (version != SchemaVersion)
                {
                    using (SqliteTransaction transaction = connection.BeginTransaction())
                    {
                        Execute(connection, transaction, Schema + $"PRAGMA user_version = {SchemaVersion};");
                        transaction.Commit();
                    }
                }
            }

            if (messages.Count > 0)
                Universal.ShowMessage(string.Join("\n\n", messages), "Database reset");
        }

        private static void MoveDatabase(string folderPath, string fileName, string backupDir)
        {
            Directory.CreateDirectory(backupDir);

            foreach (string suffix in new[] { "", "-wal", "-shm" })
            {
                string source = Path.Combine(folderPath, fileName + suffix);
                if (File.Exists(source))
                    File.Move(source, Path.Combine(backupDir, fileName + suffix));
            }
        }

        private long ReadSchemaVersion()
        {
            if (!File.Exists(DbPath))
                return 0;
            using (SqliteConnection connection = CreateConnection())
                return Convert.ToInt64(Scalar(connection, null, "PRAGMA user_version;"));
        }

        #endregion

        #region Helper methods

        public static string SanitizeFolderName(string name, string replacement = "_")
        {
            if (string.IsNullOrEmpty(name))
                return "GenericAccount";

            var invalidChars = Path.GetInvalidFileNameChars();
            string sanitized = string.Concat(name.Select(c => invalidChars.Contains(c) ? replacement[0] : c));
            sanitized = sanitized.TrimEnd(' ', '.');

            return string.IsNullOrEmpty(sanitized) ? "GenericAccount" : sanitized;
        }

        private static string SanitizeFileName(string name, string fallback)
        {
            if (string.IsNullOrWhiteSpace(name))
                return fallback;
            return string.Concat(name.Split(Path.GetInvalidFileNameChars()));
        }

        private SqliteConnection CreateConnection()
        {
            var builder = new SqliteConnectionStringBuilder { DataSource = DbPath, ForeignKeys = true };
            var connection = new SqliteConnection(builder.ToString());
            connection.Open();
            return connection;
        }

        private static SqliteCommand Command(
            SqliteConnection connection,
            SqliteTransaction transaction,
            string sql,
            params (string Name, object Value)[] parameters
        )
        {
            SqliteCommand cmd = connection.CreateCommand();
            cmd.Transaction = transaction;
            cmd.CommandText = sql;
            foreach (var (name, value) in parameters)
                cmd.Parameters.AddWithValue(name, value ?? DBNull.Value);
            return cmd;
        }

        private static int Execute(
            SqliteConnection connection,
            SqliteTransaction transaction,
            string sql,
            params (string Name, object Value)[] parameters
        )
        {
            using (SqliteCommand cmd = Command(connection, transaction, sql, parameters))
                return cmd.ExecuteNonQuery();
        }

        private static object Scalar(
            SqliteConnection connection,
            SqliteTransaction transaction,
            string sql,
            params (string Name, object Value)[] parameters
        )
        {
            using (SqliteCommand cmd = Command(connection, transaction, sql, parameters))
            {
                object result = cmd.ExecuteScalar();
                return result == DBNull.Value ? null : result;
            }
        }

        private static List<T> Query<T>(
            SqliteConnection connection,
            string sql,
            Func<SqliteDataReader, T> map,
            params (string Name, object Value)[] parameters
        )
        {
            var result = new List<T>();
            using (SqliteCommand cmd = Command(connection, null, sql, parameters))
            using (SqliteDataReader reader = cmd.ExecuteReader())
                while (reader.Read())
                    result.Add(map(reader));
            return result;
        }

        private void InTransaction(Action<SqliteConnection, SqliteTransaction> action)
        {
            using (SqliteConnection connection = CreateConnection())
            using (SqliteTransaction transaction = connection.BeginTransaction())
            {
                action(connection, transaction); 
                transaction.Commit();
            }
        }

        private static string Text(SqliteDataReader reader, int i) => reader.IsDBNull(i) ? null : reader.GetString(i);

        private static long Number(SqliteDataReader reader, int i) => reader.IsDBNull(i) ? 0 : reader.GetInt64(i);

        private static byte[] Blob(SqliteDataReader reader, int i) => reader.IsDBNull(i) ? null : (byte[])reader[i];

        private static long ToUnixMs(DateTime time) =>
            time == DateTime.MinValue ? 0 : new DateTimeOffset(time).ToUnixTimeMilliseconds();

        private static DateTime FromUnixMs(long ms) =>
            ms == 0 ? DateTime.MinValue : DateTimeOffset.FromUnixTimeMilliseconds(ms).LocalDateTime;

        #endregion

        #region Users

        private static void UpsertUser(SqliteConnection connection, SqliteTransaction transaction, User user, bool authoritative)
        {
            if (string.IsNullOrEmpty(user?.Identifier))
                return;

            string update = authoritative
                ? @"username     = COALESCE(excluded.username, users.username),
				    display_name = COALESCE(excluded.display_name, users.display_name),
				    status_text  = excluded.status_text"
                : @"username     = COALESCE(users.username, excluded.username),
				    display_name = COALESCE(users.display_name, excluded.display_name),
				    status_text  = COALESCE(users.status_text, excluded.status_text)";

            Execute(
                connection,
                transaction,
                @"INSERT INTO users (id, username, display_name, status_text)
				  VALUES (@id, @username, @display_name, @status_text)
				  ON CONFLICT(id) DO UPDATE SET " + update,
                ("@id", user.Identifier),
                ("@username", user.Username),
                ("@display_name", user.DisplayName),
                ("@status_text", user.Status)
            );

            WriteAvatar(connection, transaction, AvatarKind.User, user.Identifier, user.AvatarHash, user.Avatar);
        }

        private User WithCachedAvatar(User user)
        {
            AvatarRecord cached = Avatars.Read(AvatarKind.User, user?.Identifier);
            if (cached != null)
            {
                if (cached.Image != null && cached.Image.Length > 0)
                    user.Avatar = cached.Image;
                user.AvatarHash = cached.Hash;
            }
            return user;
        }

        private User StubUser(string identifier) => WithCachedAvatar(new User(identifier, identifier, identifier));

        private User UserFromReader(SqliteDataReader reader) =>
            WithCachedAvatar(new User(Text(reader, 2), Text(reader, 1), Text(reader, 0), Text(reader, 3)));

        private void BuildContactMap()
        {
            if (_contactMap != null)
                return;
            var map = new Dictionary<string, User>(StringComparer.Ordinal);
            foreach (User user in Contacts.Read())
                map[user.Identifier] = user;
            _contactMap = map;
        }

        // The contact if known, otherwise whatever we have seen of this user.
        private User FindUser(SqliteConnection connection, string id, Dictionary<string, User> cache)
        {
            if (string.IsNullOrEmpty(id))
                return null;
            if (_contactMap.TryGetValue(id, out User user) || cache.TryGetValue(id, out user))
                return user;

            user = Query(
                    connection,
                    "SELECT id, username, display_name, status_text FROM users WHERE id = @id;",
                    UserFromReader,
                    ("@id", id)
                )
                .FirstOrDefault()
                ?? StubUser(id);
            cache[id] = user;
            return user;
        }

        #endregion

        #region Avatars

        private static void WriteAvatar(
            SqliteConnection connection,
            SqliteTransaction transaction,
            AvatarKind kind,
            string ownerId,
            string hash,
            byte[] image
        )
        {
            if (string.IsNullOrEmpty(ownerId) || image == null || image.Length == 0)
                return;

            Execute(
                connection,
                transaction,
                @"INSERT INTO avatars (kind, owner_id, hash, image) VALUES (@kind, @owner_id, @hash, @image)
				  ON CONFLICT(kind, owner_id) DO UPDATE SET
				      hash  = COALESCE(excluded.hash, avatars.hash),
				      image = excluded.image;",
                ("@kind", kind.ToString()),
                ("@owner_id", ownerId),
                ("@hash", string.IsNullOrEmpty(hash) ? null : hash),
                ("@image", image)
            );
        }

        public class AvatarsTable
        {
            private readonly DatabaseManager _db;

            public AvatarsTable(DatabaseManager db)
            {
                _db = db;
            }

            public AvatarRecord Read(AvatarKind kind, string identity)
            {
                if (string.IsNullOrEmpty(identity))
                    return null;

                using (SqliteConnection connection = _db.CreateConnection())
                    return Query(
                            connection,
                            "SELECT hash, image FROM avatars WHERE kind = @kind AND owner_id = @owner_id;",
                            r => new AvatarRecord(kind, identity, Text(r, 0), Blob(r, 1)),
                            ("@kind", kind.ToString()),
                            ("@owner_id", identity)
                        )
                        .FirstOrDefault();
            }

            public bool Write(AvatarKind kind, string identity, string hash, byte[] image)
            {
                if (string.IsNullOrEmpty(identity))
                    return false;

                using (SqliteConnection connection = _db.CreateConnection())
                    Execute(
                        connection,
                        null,
                        @"INSERT INTO avatars (kind, owner_id, hash, image) VALUES (@kind, @owner_id, @hash, @image)
						  ON CONFLICT(kind, owner_id) DO UPDATE SET hash = excluded.hash, image = excluded.image;",
                        ("@kind", kind.ToString()),
                        ("@owner_id", identity),
                        ("@hash", hash),
                        ("@image", image)
                    );
                return true;
            }
        }

        #endregion

        #region Accounts

        public class AccountsTable
        {
            private readonly DatabaseManager _db;

            public AccountsTable(DatabaseManager db)
            {
                _db = db;
            }

            public bool Write(User user)
            {
                if (string.IsNullOrEmpty(user?.Identifier))
                    return false;

                _db.InTransaction(
                    (connection, transaction) =>
                    {
                        UpsertUser(connection, transaction, user, authoritative: true);
                        Execute(
                            connection,
                            transaction,
                            "INSERT OR IGNORE INTO accounts (user_id) VALUES (@id);",
                            ("@id", user.Identifier)
                        );
                    }
                );
                return true;
            }

            public User Read()
            {
                using (SqliteConnection connection = _db.CreateConnection())
                    return Query(
                            connection,
                            @"SELECT u.id, u.username, u.display_name, u.status_text
				  FROM accounts a
				  JOIN users u ON u.id = a.user_id
				  LIMIT 1;",
                            _db.UserFromReader
                        )
                        .FirstOrDefault();
            }
        }

        #endregion

        #region Contacts

        public class ContactsTable
        {
            private const string Select =
                "SELECT u.id, u.username, u.display_name, u.status_text FROM contacts c JOIN users u ON u.id = c.user_id";

            private readonly DatabaseManager _db;

            public ContactsTable(DatabaseManager db)
            {
                _db = db;
            }

            public User[] Read()
            {
                using (SqliteConnection connection = _db.CreateConnection())
                    return Query(connection, Select + ";", _db.UserFromReader).ToArray();
            }

            public User Read(string identifier)
            {
                using (SqliteConnection connection = _db.CreateConnection())
                    return Query(connection, Select + " WHERE u.id = @id;", _db.UserFromReader, ("@id", identifier))
                        .FirstOrDefault();
            }

            public bool Write(IEnumerable<DirectMessage> contacts)
            {
                _db.InTransaction(
                    (connection, transaction) =>
                    {
                        foreach (DirectMessage contact in contacts)
                        {
                            if (string.IsNullOrEmpty(contact?.Partner?.Identifier))
                                continue;
                            UpsertUser(connection, transaction, contact.Partner, authoritative: true);
                            Execute(
                                connection,
                                transaction,
                                "INSERT OR IGNORE INTO contacts (user_id) VALUES (@id);",
                                ("@id", contact.Partner.Identifier)
                            );
                        }
                    }
                );
                _db._contactMap = null;
                return true;
            }
        }

        #endregion

        #region Conversations

        private static void UpsertConversation(SqliteConnection connection, SqliteTransaction transaction, Conversation conversation)
        {
            ConversationType type =
                conversation is DirectMessage ? ConversationType.Direct
                : conversation is ServerChannel ? ConversationType.Channel
                : ConversationType.Group;

            User partner = (conversation as DirectMessage)?.Partner;
            UpsertUser(connection, transaction, partner, authoritative: false);

            Execute(
                connection,
                transaction,
                @"INSERT INTO conversations (id, type, title, partner_id, server_id, last_message_at)
				  VALUES (@id, @type, @title, @partner_id, @server_id, @last_message_at)
				  ON CONFLICT(id) DO UPDATE SET
				      type            = excluded.type,
				      title           = COALESCE(excluded.title, conversations.title),
				      partner_id      = COALESCE(excluded.partner_id, conversations.partner_id),
				      server_id       = COALESCE(excluded.server_id, conversations.server_id),
				      last_message_at = NULLIF(MAX(IFNULL(conversations.last_message_at, 0), IFNULL(excluded.last_message_at, 0)), 0);",
                ("@id", conversation.Identifier),
                ("@type", (int)type),
                ("@title", conversation.DisplayName),
                ("@partner_id", string.IsNullOrEmpty(partner?.Identifier) ? null : partner.Identifier),
                ("@server_id", (conversation as ServerChannel)?.ParentServerID),
                ("@last_message_at", ToUnixMs(conversation.LastMessageTime))
            );

            if (conversation is Group group)
            {
                WriteAvatar(connection, transaction, AvatarKind.Group, group.Identifier, group.AvatarHash, group.Avatar);

                if (group.Members != null && group.Members.Length > 0)
                    Execute(
                        connection,
                        transaction,
                        "DELETE FROM participants WHERE conversation_id = @id;",
                        ("@id", conversation.Identifier)
                    );
            }
        }

        public class ConversationsTable
        {
            private const string Select =
                "SELECT id, type, title, partner_id, last_message_at, unread_count FROM conversations";

            private sealed class Row
            {
                public string Id;
                public ConversationType Type;
                public string Title;
                public string PartnerId;
                public long LastMessageAt;
                public int Unread;
            }

            private readonly DatabaseManager _db;

            public ConversationsTable(DatabaseManager db)
            {
                _db = db;
            }

            private static Row ReadRow(SqliteDataReader r) =>
                new Row
                {
                    Id = Text(r, 0),
                    Type = (ConversationType)Number(r, 1),
                    Title = Text(r, 2),
                    PartnerId = Text(r, 3),
                    LastMessageAt = Number(r, 4),
                    Unread = (int)Number(r, 5),
                };
            public Conversation[] Read()
            {
                _db.BuildContactMap();
                using (SqliteConnection connection = _db.CreateConnection())
                {
                    var cache = new Dictionary<string, User>(StringComparer.Ordinal);
                    return Query(
                            connection,
                            Select + " WHERE type <> @channel ORDER BY last_message_at DESC;",
                            ReadRow,
                            ("@channel", (int)ConversationType.Channel)
                        )
                        .Select(row => Build(connection, row, cache))
                        .ToArray();
                }
            }

            public Conversation Read(string skymu_conversation_id)
            {
                _db.BuildContactMap();
                using (SqliteConnection connection = _db.CreateConnection())
                {
                    Row row = Query(connection, Select + " WHERE id = @id;", ReadRow, ("@id", skymu_conversation_id))
                        .FirstOrDefault();
                    return row == null ? null : Build(connection, row, new Dictionary<string, User>(StringComparer.Ordinal));
                }
            }

            private Conversation Build(SqliteConnection connection, Row row, Dictionary<string, User> cache)
            {
                DateTime lastTime = FromUnixMs(row.LastMessageAt);

                if (row.Type == ConversationType.Direct)
                {
                    User partner = _db.FindUser(connection, row.PartnerId ?? row.Id, cache);
                    return new DirectMessage(partner, row.Unread, row.Id, lastTime);
                }

                User[] members = Query(
                        connection,
                        "SELECT user_id FROM participants WHERE conversation_id = @id;",
                        r => Text(r, 0),
                        ("@id", row.Id)
                    )
                    .Select(id => _db.FindUser(connection, id, cache))
                    .ToArray();

                AvatarRecord avatar = _db.Avatars.Read(AvatarKind.Group, row.Id);
                return new Group(row.Title, row.Id, row.Unread, members, avatar?.Image, lastTime, avatar?.Hash);
            }

            public bool SetUnread(string conversationIdentifier, int count)
            {
                if (string.IsNullOrEmpty(conversationIdentifier))
                    return false;

                using (SqliteConnection connection = _db.CreateConnection())
                    return Execute(
                            connection,
                            null,
                            "UPDATE conversations SET unread_count = @count WHERE id = @id;",
                            ("@count", Math.Max(0, count)),
                            ("@id", conversationIdentifier)
                        ) > 0;
            }

            public Dictionary<string, int> ReadUnreadCounts()
            {
                using (SqliteConnection connection = _db.CreateConnection())
                    return Query(connection, "SELECT id, unread_count FROM conversations;", r => (Id: Text(r, 0), Count: (int)Number(r, 1)))
                        .ToDictionary(x => x.Id, x => x.Count, StringComparer.Ordinal);
            }

            public bool Write(IEnumerable<Conversation> conversations)
            {
                List<Conversation> list = conversations?.Where(c => !string.IsNullOrEmpty(c?.Identifier)).ToList();
                if (list == null)
                    return false;

                _db.InTransaction(
                    (connection, transaction) =>
                    {
                        foreach (Conversation conversation in list)
                        {
                            UpsertConversation(connection, transaction, conversation);
                            ParticipantsTable.Write(connection, transaction, conversation);
                        }
                    }
                );
                return true;
            }
        }

        #endregion

        #region Participants

        public class ParticipantsTable
        {
            private readonly DatabaseManager _db;

            public ParticipantsTable(DatabaseManager db)
            {
                _db = db;
            }

            public bool Write(IEnumerable<Conversation> conversations)
            {
                _db.InTransaction(
                    (connection, transaction) =>
                    {
                        foreach (Conversation conversation in conversations)
                            Write(connection, transaction, conversation);
                    }
                );
                return true;
            }

            internal static void Write(SqliteConnection connection, SqliteTransaction transaction, Conversation conversation)
            {
                User[] members = null;
                if (conversation is Group group)
                    members = group.Members;
                else if (conversation is DirectMessage dm)
                    members = new[] { dm.Partner };

                if (members == null)
                    return;

                foreach (User member in members)
                {
                    if (string.IsNullOrEmpty(member?.Identifier))
                        continue;
                    UpsertUser(connection, transaction, member, authoritative: false);
                    Execute(
                        connection,
                        transaction,
                        @"INSERT OR IGNORE INTO participants (conversation_id, user_id)
						  SELECT id, @user_id FROM conversations WHERE id = @conversation_id;",
                        ("@conversation_id", conversation.Identifier),
                        ("@user_id", member.Identifier)
                    );
                }
            }
        }

        #endregion

        #region Servers

        public class ServersTable
        {
            private readonly DatabaseManager _db;

            public ServersTable(DatabaseManager db)
            {
                _db = db;
            }

            public List<Server> Read()
            {
                using (SqliteConnection connection = _db.CreateConnection())
                    return Query(
                        connection,
                        "SELECT id, name, description, invite, member_count, position FROM servers ORDER BY position;",
                        r =>
                        {
                            AvatarRecord icon = _db.Avatars.Read(AvatarKind.Server, Text(r, 0));
                            return new Server(
                                Text(r, 1) ?? string.Empty,
                                Text(r, 0),
                                null,
                                null,
                                null,
                                icon?.Image,
                                null,
                                (int)Number(r, 4),
                                Text(r, 2) ?? string.Empty,
                                (int)Number(r, 5),
                                Text(r, 3) ?? string.Empty,
                                icon?.Hash
                            );
                        }
                    );
            }

            public bool Write(IEnumerable<Server> servers)
            {
                _db.InTransaction(
                    (connection, transaction) =>
                    {
                        foreach (Server server in servers)
                        {
                            if (string.IsNullOrEmpty(server?.Identifier))
                                continue;
                            Execute(
                                connection,
                                transaction,
                                @"INSERT INTO servers (id, name, description, invite, member_count, position)
								  VALUES (@id, @name, @description, @invite, @member_count, @position)
								  ON CONFLICT(id) DO UPDATE SET
								      name         = excluded.name,
								      description  = excluded.description,
								      invite       = excluded.invite,
								      member_count = excluded.member_count,
								      position     = excluded.position;",
                                ("@id", server.Identifier),
                                ("@name", server.DisplayName),
                                ("@description", server.Description),
                                ("@invite", server.Invite),
                                ("@member_count", server.MemberCount),
                                ("@position", server.Position)
                            );
                            WriteAvatar(
                                connection,
                                transaction,
                                AvatarKind.Server,
                                server.Identifier,
                                server.AvatarHash,
                                server.Avatar
                            );
                        }
                    }
                );
                return true;
            }
        }

        #endregion

        #region Messages

        public class MessagesTable
        {
            private const string Select =
                @"SELECT seq, message_id, kind, author_id, author_name, sent_at, body, reply_to_id, call_duration_ms
				  FROM messages";

            private sealed class Row
            {
                public long Seq;
                public string Id;
                public MessageKind Kind;
                public string AuthorId;
                public string AuthorName;
                public long SentAt;
                public string Body;
                public string ReplyToId;
                public long CallDurationMs;
            }

            private readonly DatabaseManager _db;

            private string MediaFolder => Path.Combine(Path.GetDirectoryName(Path.GetFullPath(_db.DbPath)), "pictures");

            public MessagesTable(DatabaseManager db)
            {
                _db = db;
            }

            private static Row ReadRow(SqliteDataReader r) =>
                new Row
                {
                    Seq = Number(r, 0),
                    Id = Text(r, 1),
                    Kind = (MessageKind)Number(r, 2),
                    AuthorId = Text(r, 3),
                    AuthorName = Text(r, 4),
                    SentAt = Number(r, 5),
                    Body = Text(r, 6),
                    ReplyToId = Text(r, 7),
                    CallDurationMs = Number(r, 8),
                };

            public List<ConversationItem> Read(Conversation conversation, int limit = 0)
            {
                return Read(conversation, limit, beforeTimestampMs: null);
            }

            public List<ConversationItem> Read(Conversation conversation, int limit, long? beforeTimestampMs)
            {
                _db.BuildContactMap();

                using (SqliteConnection connection = _db.CreateConnection())
                {
                    List<Row> rows = Query(
                        connection,
                        Select
                            + @" WHERE conversation_id = @conversation_id AND (@before IS NULL OR sent_at < @before)
							     ORDER BY sent_at DESC, seq DESC LIMIT @limit;",
                        ReadRow,
                        ("@conversation_id", conversation.Identifier),
                        ("@before", beforeTimestampMs),
                        ("@limit", limit > 0 ? limit : -1)
                    );
                    rows.Reverse();

                    var cache = new Dictionary<string, User>(StringComparer.Ordinal);
                    ILookup<long, ReactionData> reactions = ReadReactions(connection, rows);
                    return rows.Select(row => Build(connection, conversation.Identifier, row, cache, reactions, withParent: true))
                        .Where(item => item != null)
                        .ToList();
                }
            }

            private ConversationItem Build(
                SqliteConnection connection,
                string conversationId,
                Row row,
                Dictionary<string, User> cache,
                ILookup<long, ReactionData> reactions,
                bool withParent
            )
            {
                User author = null;
                if (row.AuthorId != null && !_db._contactMap.TryGetValue(row.AuthorId, out author))
                {
                    author = _db.FindUser(connection, row.AuthorId, cache);
                    if (row.AuthorName != null && row.AuthorName != author.DisplayName)
                        author = _db.WithCachedAvatar(new User(row.AuthorName, author.Username, row.AuthorId));
                }

                DateTime time = FromUnixMs(row.SentAt);

                switch (row.Kind)
                {
                    case MessageKind.CallStarted:
                        return new CallStartedNotice(author, is_video_call: false, time);

                    case MessageKind.CallEnded:
                        return new CallEndedNotice(author, TimeSpan.FromMilliseconds(row.CallDurationMs), is_video_call: false, time);

                    case MessageKind.Text:
                    case MessageKind.Action:
                        Message message =
                            row.Kind == MessageKind.Action
                                ? new ActionMessage(row.Id, author, time, row.Body, null, null)
                                : new Message(row.Id, author, time, row.Body, null, null);
                        message.Reactions = new ObservableCollection<MessageReaction>(
                            reactions[row.Seq].Select(r => new MessageReaction
                            {
                                Emoji = r.Emoji,
                                EmojiId = r.EmojiId,
                                EmojiName = r.EmojiName,
                                IsCustom = r.IsCustom,
                                Count = r.Count,
                                Me = r.Me,
                            })
                        );

                        Attachment[] attachments = ReadAttachments(connection, row.Seq, row.Id);
                        if (attachments.Length > 0)
                            message.Attachments = attachments;

                        if (withParent && row.ReplyToId != null)
                        {
                            Row parent = Query(
                                    connection,
                                    Select + " WHERE conversation_id = @conversation_id AND message_id = @message_id;",
                                    ReadRow,
                                    ("@conversation_id", conversationId),
                                    ("@message_id", row.ReplyToId)
                                )
                                .FirstOrDefault();
                            if (parent != null)
                                message.ParentMessage =
                                    Build(connection, conversationId, parent, cache, reactions, withParent: false) as Message;
                        }
                        return message;

                    default:
                        return null;
                }
            }

            private Attachment[] ReadAttachments(SqliteConnection connection, long seq, string messageId)
            {
                return Query(
                        connection,
                        "SELECT kind, name, url, size, local_path FROM attachments WHERE message_seq = @seq ORDER BY position;",
                        r =>
                        {
                            var kind = (AttachmentKind)Number(r, 0);
                            string name = Text(r, 1);
                            string url = Text(r, 2);
                            string stored = Text(r, 4);
                            string path = string.IsNullOrEmpty(stored) ? null : Path.Combine(MediaFolder, stored);
                            bool onDisk = !string.IsNullOrEmpty(path) && File.Exists(path);

                            Attachment attachment;
                            if (kind == AttachmentKind.Image)
                            {
                                if (!onDisk)
                                    return null;
                                attachment = new Attachment(
                                    File.ReadAllBytes(path),
                                    name,
                                    url,
                                    url == null ? AttachmentType.Image : AttachmentType.ThumbnailImage
                                );
                            }
                            else
                            {
                                attachment = new Attachment(url, name, AttachmentType.File, Number(r, 3));
                            }

                            attachment.FilePath = onDisk ? path : null;
                            attachment.IsDownloaded = onDisk;
                            attachment.MessageIdentifier = messageId;
                            return attachment;
                        },
                        ("@seq", seq)
                    )
                    .Where(a => a != null)
                    .ToArray();
            }

            private sealed class ReactionData
            {
                public long Seq;
                public string Emoji;
                public string EmojiId;
                public string EmojiName;
                public bool IsCustom;
                public int Count;
                public bool Me;
            }

            private static ILookup<long, ReactionData> ReadReactions(SqliteConnection connection, List<Row> rows)
            {
                string seqs = "[" + string.Join(",", rows.Select(row => row.Seq)) + "]";

                return Query(
                        connection,
                        @"SELECT message_seq, emoji, emoji_id, emoji_name, is_custom, count, me
                          FROM reactions
                          WHERE message_seq IN (
                              SELECT value FROM json_each(@seqs)
                              UNION
                              SELECT parent.seq
                              FROM messages child
                              JOIN messages parent
                                ON parent.conversation_id = child.conversation_id
                               AND parent.message_id = child.reply_to_id
                              WHERE child.seq IN (SELECT value FROM json_each(@seqs))
                          )
                          ORDER BY message_seq, position;",
                        r => new ReactionData
                        {
                            Seq = Number(r, 0),
                            Emoji = Text(r, 1),
                            EmojiId = Text(r, 2),
                            EmojiName = Text(r, 3),
                            IsCustom = Number(r, 4) != 0,
                            Count = (int)Number(r, 5),
                            Me = Number(r, 6) != 0,
                        },
                        ("@seqs", seqs)
                    )
                    .ToLookup(r => r.Seq);
            }

            private static void ReplaceReactions(
                SqliteConnection connection,
                SqliteTransaction transaction,
                long seq,
                IEnumerable<MessageReaction> reactions
            )
            {
                Execute(connection, transaction, "DELETE FROM reactions WHERE message_seq = @seq;", ("@seq", seq));
                if (reactions == null)
                    return;

                int position = 0;
                foreach (MessageReaction r in reactions.Where(r => r != null))
                    Execute(
                        connection,
                        transaction,
                        @"INSERT INTO reactions (message_seq, position, emoji, emoji_id, emoji_name, is_custom, count, me)
						  VALUES (@seq, @position, @emoji, @emoji_id, @emoji_name, @is_custom, @count, @me);",
                        ("@seq", seq),
                        ("@position", position++),
                        ("@emoji", r.Emoji),
                        ("@emoji_id", r.EmojiId),
                        ("@emoji_name", r.EmojiName),
                        ("@is_custom", r.IsCustom),
                        ("@count", r.Count),
                        ("@me", r.Me)
                    );
            }

            private string ToStoredPath(string path)
            {
                string fullPath = Path.GetFullPath(path);
                return string.Equals(Path.GetDirectoryName(fullPath), MediaFolder, StringComparison.OrdinalIgnoreCase)
                    ? Path.GetFileName(fullPath)
                    : fullPath;
            }

            private static string ContentHash(byte[] data)
            {
                using (var sha = System.Security.Cryptography.SHA256.Create())
                    return BitConverter.ToString(sha.ComputeHash(data), 0, 16).Replace("-", "");
            }

            private void WriteAttachments(SqliteConnection connection, SqliteTransaction transaction, long seq, Message message)
            {
                if (message.Attachments == null)
                    return;

                int position = 0;
                foreach (Attachment attachment in message.Attachments)
                {
                    if (attachment == null)
                        continue;

                    bool isImage = attachment.Type == AttachmentType.Image || attachment.Type == AttachmentType.ThumbnailImage;
                    bool hasBytes = attachment.File != null && attachment.File.Length > 0;
                    if (!hasBytes && string.IsNullOrWhiteSpace(attachment.Url))
                        continue;

                    string name = SanitizeFileName(attachment.Name, isImage ? "image" : "file");
                    long size = attachment.Size;
                    string storedName = null;
                    attachment.MessageIdentifier = message.Identifier;

                    if (hasBytes)
                    {
                        if (isImage)
                            name = ImageHelper.ResolveExtension(attachment.File, name);
                        Directory.CreateDirectory(MediaFolder);
                        storedName = ContentHash(attachment.File) + Path.GetExtension(name);
                        string path = Path.Combine(MediaFolder, storedName);
                        File.WriteAllBytes(path, attachment.File);
                        size = attachment.File.Length;
                        attachment.FilePath = path;
                        attachment.IsDownloaded = true;
                    }

                    Execute(
                        connection,
                        transaction,
                        @"INSERT INTO attachments (message_seq, position, kind, name, url, size, local_path)
						  VALUES (@seq, @position, @kind, @name, @url, @size, @path)
						  ON CONFLICT(message_seq, position) DO UPDATE SET
						      kind       = excluded.kind,
						      name       = excluded.name,
						      url        = excluded.url,
						      size       = excluded.size,
						      local_path = COALESCE(excluded.local_path,
						                            CASE WHEN attachments.name = excluded.name THEN attachments.local_path END);",
                        ("@seq", seq),
                        ("@position", position++),
                        ("@kind", (int)(isImage ? AttachmentKind.Image : AttachmentKind.File)),
                        ("@name", name),
                        ("@url", string.IsNullOrWhiteSpace(attachment.Url) ? null : attachment.Url),
                        ("@size", size),
                        ("@path", storedName)
                    );
                }

                Execute(
                    connection,
                    transaction,
                    "DELETE FROM attachments WHERE message_seq = @seq AND position >= @count;",
                    ("@seq", seq),
                    ("@count", position)
                );
            }

            public bool MarkAttachmentDownloaded(Attachment attachment, string path)
            {
                if (attachment == null || string.IsNullOrWhiteSpace(path))
                    return false;

                using (SqliteConnection connection = _db.CreateConnection())
                    return Execute(
                            connection,
                            null,
                            @"UPDATE attachments SET local_path = @path
							  WHERE kind = @kind AND url IS @url AND name = @name
							    AND (@message_id IS NULL
							         OR message_seq IN (SELECT seq FROM messages WHERE message_id = @message_id));",
                            ("@path", ToStoredPath(path)),
                            ("@kind", (int)AttachmentKind.File),
                            ("@url", attachment.Url),
                            ("@name", SanitizeFileName(attachment.Name, "file")),
                            ("@message_id", string.IsNullOrEmpty(attachment.MessageIdentifier) ? null : attachment.MessageIdentifier)
                        ) > 0;
            }

            private void WriteItem(
                SqliteConnection connection,
                SqliteTransaction transaction,
                string conversationId,
                ConversationItem item,
                bool overwrite
            )
            {
                Message message = item as Message;
                MessageKind kind;
                User author;
                long? duration = null;

                if (message != null)
                {
                    kind = message is ActionMessage ? MessageKind.Action : MessageKind.Text;
                    author = message.Author;
                }
                else if (item is CallStartedNotice started)
                {
                    kind = MessageKind.CallStarted;
                    author = started.StartedBy;
                }
                else if (item is CallEndedNotice ended)
                {
                    kind = MessageKind.CallEnded;
                    author = ended.StartedBy;
                    duration = (long)ended.Duration.TotalMilliseconds;
                }
                else
                {
                    return;
                }

                UpsertUser(connection, transaction, author, authoritative: false);
                long sentAt = ToUnixMs(item.Time);
                string messageId = string.IsNullOrEmpty(item.Identifier) ? null : item.Identifier;
                string authorId = string.IsNullOrEmpty(author?.Identifier) ? null : author.Identifier;

                object existing = messageId != null
                    ? Scalar(
                        connection,
                        transaction,
                        "SELECT seq FROM messages WHERE conversation_id = @c AND message_id = @id;",
                        ("@c", conversationId),
                        ("@id", messageId)
                    )
                    : Scalar(
                        connection,
                        transaction,
                        @"SELECT seq FROM messages WHERE conversation_id = @c AND message_id IS NULL
						  AND kind = @kind AND sent_at = @sent_at AND author_id IS @author;",
                        ("@c", conversationId),
                        ("@kind", (int)kind),
                        ("@sent_at", sentAt),
                        ("@author", authorId)
                    );

                if (existing != null && !overwrite)
                    return;

                var values = new (string, object)[]
                {
                    ("@seq", existing),
                    ("@c", conversationId),
                    ("@id", messageId),
                    ("@kind", (int)kind),
                    ("@author", authorId),
                    ("@author_name", author?.DisplayName),
                    ("@sent_at", sentAt),
                    ("@body", message?.Text),
                    ("@reply_to", message?.ParentMessage?.Identifier),
                    ("@duration", duration),
                };

                long seq;
                if (existing == null)
                {
                    seq = Convert.ToInt64(
                        Scalar(
                            connection,
                            transaction,
                            @"INSERT INTO messages (conversation_id, message_id, kind, author_id, author_name,
							                        sent_at, body, reply_to_id, call_duration_ms)
							  VALUES (@c, @id, @kind, @author, @author_name, @sent_at, @body, @reply_to, @duration)
							  RETURNING seq;",
                            values
                        )
                    );
                }
                else
                {
                    seq = Convert.ToInt64(existing);
                    Execute(
                        connection,
                        transaction,
                        @"UPDATE messages SET kind = @kind, author_id = @author, author_name = @author_name,
						      sent_at = @sent_at, body = @body, reply_to_id = @reply_to, call_duration_ms = @duration
						  WHERE seq = @seq;",
                        values
                    );
                }

                if (message != null)
                {
                    ReplaceReactions(connection, transaction, seq, message.Reactions);
                    WriteAttachments(connection, transaction, seq, message);
                }
            }

            public bool Write(IEnumerable<ConversationItem> items, Conversation conversation)
            {
                if (items == null || string.IsNullOrEmpty(conversation?.Identifier))
                    return false;

                List<ConversationItem> list = items.Where(i => i != null).ToList();
                if (list.Count == 0)
                    return true;

                _db.InTransaction(
                    (connection, transaction) =>
                    {
                        UpsertConversation(connection, transaction, conversation);
                        ParticipantsTable.Write(connection, transaction, conversation);

                        foreach (ConversationItem item in list)
                        {
                            if (item is Message reply && !string.IsNullOrEmpty(reply.ParentMessage?.Identifier))
                                WriteItem(connection, transaction, conversation.Identifier, reply.ParentMessage, overwrite: false);
                            WriteItem(connection, transaction, conversation.Identifier, item, overwrite: true);
                        }

                        Execute(
                            connection,
                            transaction,
                            @"UPDATE conversations SET last_message_at =
							      MAX(IFNULL(last_message_at, 0),
							          IFNULL((SELECT MAX(sent_at) FROM messages WHERE conversation_id = @id), 0))
							  WHERE id = @id;",
                            ("@id", conversation.Identifier)
                        );
                    }
                );
                return true;
            }

            public bool WriteRow(ConversationItem item, Conversation conversation)
            {
                return Write(new[] { item }, conversation);
            }

            public bool UpdateReactions(string messageId, Conversation conversation, ObservableCollection<MessageReaction> reactions)
            {
                if (string.IsNullOrEmpty(messageId) || conversation == null)
                    return false;

                bool found = false;
                _db.InTransaction(
                    (connection, transaction) =>
                    {
                        object seq = Scalar(
                            connection,
                            transaction,
                            "SELECT seq FROM messages WHERE conversation_id = @c AND message_id = @id;",
                            ("@c", conversation.Identifier),
                            ("@id", messageId)
                        );
                        if (seq == null)
                            return;
                        found = true;
                        ReplaceReactions(connection, transaction, Convert.ToInt64(seq), reactions);
                    }
                );
                return found;
            }
        }

        #endregion
    }
}