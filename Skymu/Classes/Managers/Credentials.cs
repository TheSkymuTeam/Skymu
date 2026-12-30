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
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Data.Sqlite;
using Skymu.Crossplatform;
using Skymu.Settings;
using Yggdrasil.Enumerations;
using Yggdrasil.Models;

namespace Skymu.Credentials
{
    internal static class CredentialManager
    {
        private const int CurrentRevision = 1;

        private const int SqliteCorrupt = 11;
        private const int SqliteNotADatabase = 26;

        private static readonly string FilePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            Universal.NAME,
#if DEBUG
            SettingsManager.SeparateCredentialsForDebug ? "credentials_debug.db" : "credentials.db"
#else
            "credentials.db"
#endif
        );

        private static readonly string LegacyFilePath = Path.ChangeExtension(FilePath, ".xml");

        private static readonly object Gate = new object();

        private sealed class StoredSecret
        {
            public string Value { get; set; }
            public string Protection { get; set; }
            public string KeyId { get; set; }
        }

        private sealed class StoredCredential
        {
            public string Plugin { get; set; }
            public string Identifier { get; set; }
            public string Username { get; set; }
            public string DisplayName { get; set; }
            public StoredSecret PasswordOrToken { get; set; }
            public string AuthenticationType { get; set; }
            public bool AutoLogin { get; set; } = true;
            public byte[] Avatar { get; set; }
        }

        private sealed class UnsupportedRevisionException : Exception { }

        private static T Run<T>(Func<SqliteConnection, T> operation)
        {
            lock (Gate)
            {
                try
                {
                    return RunOnce(operation);
                }
                catch (UnsupportedRevisionException)
                {
                    SetAsideDatabase("unsupported");
                }
                catch (SqliteException e)
                    when (e.SqliteErrorCode == SqliteCorrupt || e.SqliteErrorCode == SqliteNotADatabase)
                {
                    SetAsideDatabase("corrupt");
                }

                return RunOnce(operation);
            }
        }

        private static void Run(Action<SqliteConnection> operation) =>
            Run(connection =>
            {
                operation(connection);
                return true;
            });

        private static T RunOnce<T>(Func<SqliteConnection, T> operation)
        {
            using (SqliteConnection connection = Open())
                return operation(connection);
        }

        private static SqliteConnection Open()
        {
            UnixPermissions.CreateDirectory(Path.GetDirectoryName(FilePath));

            using (new FileStream(FilePath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.ReadWrite)) { }
            UnixPermissions.RestrictFile(FilePath);

            var connection = new SqliteConnection(
                new SqliteConnectionStringBuilder
                {
                    DataSource = FilePath,
                    Pooling = false,
                }.ToString()
            );

            try
            {
                connection.Open();
                Execute(connection, "PRAGMA secure_delete = ON");
                Initialize(connection);
                return connection;
            }
            catch
            {
                connection.Dispose();
                throw;
            }
        }

        private static void Initialize(SqliteConnection connection)
        {
            long revision = GetRevision(connection);

            if (revision == CurrentRevision)
                return;

            bool migrated = false;

            using (SqliteTransaction transaction = connection.BeginTransaction())
            {
                revision = GetRevision(connection, transaction);

                if (revision == CurrentRevision)
                    return;

                if (revision != 0)
                    throw new UnsupportedRevisionException();

                Execute(
                    connection,
                    @"CREATE TABLE credentials (
                        plugin       TEXT    NOT NULL,
                        identifier   TEXT    NOT NULL,
                        username     TEXT,
                        display_name TEXT,
                        secret       TEXT,
                        protection   TEXT,
                        key_id       TEXT,
                        auth_type    TEXT,
                        auto_login   INTEGER NOT NULL DEFAULT 1,
                        avatar       BLOB,
                        position     INTEGER NOT NULL,
                        PRIMARY KEY (plugin, identifier)
                    )",
                    transaction
                );

                List<StoredCredential> legacy = ReadLegacyFile();

                if (legacy != null)
                {
                    foreach (StoredCredential credential in legacy)
                        Upsert(connection, transaction, credential);

                    migrated = true;
                }

                Execute(connection, "PRAGMA user_version = " + CurrentRevision, transaction);
                transaction.Commit();
            }

            if (migrated)
            {
                try
                {
                    File.Delete(LegacyFilePath);
                }
                catch { }
            }
        }

        private static long GetRevision(SqliteConnection connection, SqliteTransaction transaction = null)
        {
            using (SqliteCommand command = Command(connection, "PRAGMA user_version", transaction))
                return (long)command.ExecuteScalar();
        }

        private static List<StoredCredential> ReadLegacyFile()
        {
            if (!File.Exists(LegacyFilePath))
                return null;

            try
            {
                XDocument doc = XDocument.Load(LegacyFilePath);

                if (doc.Root == null || doc.Root.Name != "Credentials")
                    throw new InvalidDataException("Not a credentials file.");

                int revision;
                int.TryParse((string)doc.Root.Attribute("revision"), out revision);

                if (revision != 1)
                    return null;

                return doc.Root.Elements("Credential").Select(FromLegacyElement).ToList();
            }
            catch (Exception e) when (e is XmlException || e is InvalidDataException)
            {
                SetAside(LegacyFilePath, "corrupt");
                return null;
            }
        }

        private static StoredCredential FromLegacyElement(XElement e)
        {
            XElement tokenElement = e.Element("PasswordOrToken");

            byte[] avatar = null;

            try
            {
                avatar = Convert.FromBase64String((string)e.Element("Avatar") ?? string.Empty);
            }
            catch (FormatException) { }

            return new StoredCredential
            {
                Plugin = (string)e.Element("Plugin") ?? string.Empty,
                Identifier = (string)e.Element("Identifier") ?? string.Empty,
                Username = (string)e.Element("Username"),
                DisplayName = (string)e.Element("DisplayName"),
                PasswordOrToken = new StoredSecret
                {
                    Value = (string)tokenElement,
                    Protection = (string)tokenElement?.Attribute("Protection"),
                    KeyId = (string)tokenElement?.Attribute("KeyId"),
                },
                AuthenticationType = (string)e.Element("AuthenticationType"),
                AutoLogin = !bool.TryParse((string)e.Element("AutoLogin"), out bool autoLogin) || autoLogin,
                Avatar = avatar,
            };
        }

        private static void SetAside(string path, string reason)
        {
            try
            {
                File.Move(
                    path,
                    path + "." + reason + "-" + DateTime.UtcNow.ToString("yyyyMMddHHmmssfff"),
                    true
                );
            }
            catch { }
        }

        private static void SetAsideDatabase(string reason)
        {
            foreach (string suffix in new[] { "-journal", "-wal", "-shm", "" })
            {
                if (File.Exists(FilePath + suffix))
                    SetAside(FilePath + suffix, reason);
            }
        }

        private static SqliteCommand Command(
            SqliteConnection connection,
            string sql,
            SqliteTransaction transaction,
            params (string Name, object Value)[] parameters
        )
        {
            SqliteCommand command = connection.CreateCommand();
            command.CommandText = sql;
            command.Transaction = transaction;

            foreach (var (name, value) in parameters)
                command.Parameters.AddWithValue(name, value ?? DBNull.Value);

            return command;
        }

        private static int Execute(
            SqliteConnection connection,
            string sql,
            SqliteTransaction transaction = null,
            params (string Name, object Value)[] parameters
        )
        {
            using (SqliteCommand command = Command(connection, sql, transaction, parameters))
                return command.ExecuteNonQuery();
        }

        private static void Upsert(
            SqliteConnection connection,
            SqliteTransaction transaction,
            StoredCredential c
        )
        {
            Execute(
                connection,
                @"INSERT INTO credentials (
                    plugin, identifier, username, display_name, secret, protection,
                    key_id, auth_type, auto_login, avatar, position)
                VALUES (
                    $plugin, $identifier, $username, $displayName, $secret, $protection,
                    $keyId, $authType, $autoLogin, $avatar,
                    (SELECT COALESCE(MAX(position), -1) + 1 FROM credentials))
                ON CONFLICT (plugin, identifier) DO UPDATE SET
                    username     = excluded.username,
                    display_name = excluded.display_name,
                    secret       = excluded.secret,
                    protection   = excluded.protection,
                    key_id       = excluded.key_id,
                    auth_type    = excluded.auth_type,
                    avatar       = COALESCE(excluded.avatar, avatar)",
                transaction,
                ("$plugin", c.Plugin),
                ("$identifier", c.Identifier),
                ("$username", c.Username),
                ("$displayName", c.DisplayName),
                ("$secret", c.PasswordOrToken?.Value),
                ("$protection", c.PasswordOrToken?.Protection),
                ("$keyId", c.PasswordOrToken?.KeyId),
                ("$authType", c.AuthenticationType),
                ("$autoLogin", c.AutoLogin),
                ("$avatar", c.Avatar?.Length > 0 ? c.Avatar : null)
            );
        }

        private static List<StoredCredential> Query(
            string where = "",
            params (string Name, object Value)[] parameters
        ) =>
            Run(connection =>
            {
                string sql =
                    @"SELECT plugin, identifier, username, display_name, secret, protection,
                             key_id, auth_type, auto_login, avatar
                      FROM credentials " + where + " ORDER BY position";

                var result = new List<StoredCredential>();

                using (SqliteCommand command = Command(connection, sql, null, parameters))
                using (SqliteDataReader reader = command.ExecuteReader())
                {
                    string Text(int i) => reader.IsDBNull(i) ? null : reader.GetString(i);

                    while (reader.Read())
                    {
                        result.Add(new StoredCredential
                        {
                            Plugin = Text(0),
                            Identifier = Text(1),
                            Username = Text(2),
                            DisplayName = Text(3),
                            PasswordOrToken = new StoredSecret
                            {
                                Value = Text(4),
                                Protection = Text(5),
                                KeyId = Text(6),
                            },
                            AuthenticationType = Text(7),
                            AutoLogin = reader.GetBoolean(8),
                            Avatar = reader.IsDBNull(9) ? null : reader.GetFieldValue<byte[]>(9),
                        });
                    }
                }

                return result;
            });

        private static string Context(string plugin, string identifier) => plugin + "\0" + identifier;

        private static StoredCredential ToStored(SavedCredential cred)
        {
            StoredCredential stored = new StoredCredential
            {
                Plugin = cred.Plugin ?? string.Empty,
                Identifier = cred.User?.Identifier ?? string.Empty,
                Username = cred.User?.Username ?? string.Empty,
                DisplayName = cred.User?.DisplayName ?? string.Empty,
                PasswordOrToken = new StoredSecret { Value = string.Empty },
                AuthenticationType = cred.AuthenticationType.ToString(),
                AutoLogin = cred.AutoLogin,
                Avatar = cred.User?.Avatar,
            };

            if (
                cred.PasswordOrToken != null
                && SecretProtection.TryProtect(
                    cred.PasswordOrToken,
                    Context(cred.Plugin, cred.User?.Identifier),
                    out string protection,
                    out string value,
                    out string keyId
                )
            )
            {
                stored.PasswordOrToken = new StoredSecret
                {
                    Value = value,
                    Protection = protection,
                    KeyId = keyId,
                };
            }

            return stored;
        }

        private static SavedCredential FromStored(StoredCredential c)
        {
            AuthenticationMethod authType = AuthenticationMethod.Password;

            if (!string.IsNullOrEmpty(c.AuthenticationType))
                Enum.TryParse(c.AuthenticationType, out authType);

            var user = new User(
                c.DisplayName,
                c.Username,
                c.Identifier,
                null,
                PresenceStatus.Offline,
                c.Avatar
            );

            string token = SecretProtection.TryUnprotect(
                c.PasswordOrToken?.Protection,
                c.PasswordOrToken?.Value,
                c.PasswordOrToken?.KeyId,
                Context(c.Plugin, c.Identifier)
            );

            return new SavedCredential(user, token, authType, c.Plugin)
            {
                AutoLogin = c.AutoLogin
            };
        }

        private const string MatchClause = "WHERE plugin = $plugin AND identifier = $identifier";

        private static (string, object)[] Key(string plugin, string identifier) =>
            new (string, object)[]
            {
                ("$plugin", plugin),
                ("$identifier", identifier ?? string.Empty),
            };

        internal static void Save(SavedCredential credential)
        {
            StoredCredential stored = ToStored(credential);
            Run(connection => Upsert(connection, null, stored));
        }

        internal static void SetAutoLogin(User user, string plugin, bool enabled)
        {
            Run(connection =>
                Execute(
                    connection,
                    "UPDATE credentials SET auto_login = $enabled " + MatchClause,
                    null,
                    ("$enabled", enabled),
                    ("$plugin", plugin),
                    ("$identifier", user?.Identifier ?? string.Empty)
                )
            );
        }

        internal static void UpdateAvatar(User user, string plugin)
        {
            if (user == null)
                return;

            Run(connection =>
                Execute(
                    connection,
                    "UPDATE credentials SET avatar = $avatar " + MatchClause,
                    null,
                    ("$avatar", user.Avatar),
                    ("$plugin", plugin),
                    ("$identifier", user.Identifier ?? string.Empty)
                )
            );
        }

        internal static bool MoveUp(User user, string plugin) => Move(user, plugin, -1);

        internal static bool MoveDown(User user, string plugin) => Move(user, plugin, 1);

        private static bool Move(User user, string plugin, int offset)
        {
            string identifier = user?.Identifier ?? string.Empty;

            return Run(connection =>
            {
                using (SqliteTransaction transaction = connection.BeginTransaction())
                {
                    var rows = new List<(string Plugin, string Identifier, long Position)>();

                    using (SqliteCommand command = Command(
                        connection,
                        "SELECT plugin, identifier, position FROM credentials ORDER BY position",
                        transaction
                    ))
                    using (SqliteDataReader reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                            rows.Add((reader.GetString(0), reader.GetString(1), reader.GetInt64(2)));
                    }

                    int index = rows.FindIndex(r => r.Plugin == plugin && r.Identifier == identifier);
                    int target = index + offset;

                    if (index < 0 || target < 0 || target >= rows.Count)
                        return false;

                    void SetPosition((string Plugin, string Identifier, long Position) row, long position) =>
                        Execute(
                            connection,
                            "UPDATE credentials SET position = $position " + MatchClause,
                            transaction,
                            ("$position", position),
                            ("$plugin", row.Plugin),
                            ("$identifier", row.Identifier)
                        );

                    SetPosition(rows[index], rows[target].Position);
                    SetPosition(rows[target], rows[index].Position);

                    transaction.Commit();
                    return true;
                }
            });
        }

        internal static SavedCredential Get(User user, string plugin)
        {
            StoredCredential c = Query(MatchClause, Key(plugin, user?.Identifier)).FirstOrDefault();
            return c == null ? null : FromStored(c);
        }

        internal static SavedCredential GetFirst(string plugin)
        {
            StoredCredential c = Query("WHERE plugin = $plugin", ("$plugin", plugin)).FirstOrDefault();
            return c == null ? null : FromStored(c);
        }

        internal static SavedCredential[] GetAll() => Query().Select(FromStored).ToArray();

        internal static void Purge(User user, string plugin)
        {
            Run(connection =>
                Execute(connection, "DELETE FROM credentials " + MatchClause, null, Key(plugin, user?.Identifier))
            );
        }

        internal static void PurgePlugin(string plugin)
        {
            Run(connection =>
                Execute(connection, "DELETE FROM credentials WHERE plugin = $plugin", null, ("$plugin", plugin))
            );
        }

        internal static void PurgeAll()
        {
            lock (Gate)
            {
                string directory = Path.GetDirectoryName(FilePath);

                if (!Directory.Exists(directory))
                    return;

                foreach (string path in new[] { LegacyFilePath, FilePath })
                {
                    foreach (string file in Directory.GetFiles(directory, Path.GetFileName(path) + "*"))
                        File.Delete(file);
                }
            }
        }
    }
}