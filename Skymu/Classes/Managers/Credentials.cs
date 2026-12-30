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
using System.Text.Json;
using System.Xml.Linq;
using Skymu.Crossplatform;
using Skymu.Settings;
using Yggdrasil.Enumerations;
using Yggdrasil.Models;

namespace Skymu.Credentials
{
    internal static class CredentialManager
    {
        private const int CurrentRevision = 1;

        private static readonly string FilePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            Universal.NAME,
#if DEBUG
            SettingsManager.SeparateCredentialsForDebug ? "credentials_debug.json" : "credentials.json"
#else
            "credentials.json"
#endif
        );

        private static readonly string LegacyFilePath = Path.ChangeExtension(FilePath, ".xml");

        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        private static readonly object Gate = new object();

        private sealed class StoredCredentialFile
        {
            public int Revision { get; set; } = CurrentRevision;
            public List<StoredCredential> Credentials { get; set; } = new List<StoredCredential>();
        }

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
            public string Avatar { get; set; }
        }

        private static List<StoredCredential> ReadFile()
        {
            if (!File.Exists(FilePath))
                return File.Exists(LegacyFilePath) ? MigrateLegacyFile() : new List<StoredCredential>();

            try
            {
                StoredCredentialFile file = JsonSerializer.Deserialize<StoredCredentialFile>(
                    File.ReadAllText(FilePath),
                    JsonOptions
                );

                if (file == null || file.Revision != CurrentRevision)
                {
                    SetAside(FilePath, "unsupported");
                    return new List<StoredCredential>();
                }

                if (file.Credentials != null)
                {
                    file.Credentials.RemoveAll(c => c == null);
                    return file.Credentials;
                }

                return new List<StoredCredential>();
            }
            catch
            {
                SetAside(FilePath, "corrupt");
                return new List<StoredCredential>();
            }
        }

        private static List<StoredCredential> MigrateLegacyFile()
        {
            List<StoredCredential> credentials;

            try
            {
                XDocument doc = XDocument.Load(LegacyFilePath);

                if (doc.Root == null || doc.Root.Name != "Credentials")
                    throw new InvalidDataException("Not a credentials file.");

                int revision;
                int.TryParse((string)doc.Root.Attribute("revision"), out revision);

                if (revision != CurrentRevision)
                    return new List<StoredCredential>();

                credentials = doc.Root.Elements("Credential")
                    .Select(FromLegacyElement)
                    .ToList();
            }
            catch
            {
                SetAside(LegacyFilePath, "corrupt");
                return new List<StoredCredential>();
            }

            try
            {
                WriteFile(credentials);
                File.Delete(LegacyFilePath);
            }
            catch { }

            return credentials;
        }

        private static StoredCredential FromLegacyElement(XElement e)
        {
            XElement tokenElement = e.Element("PasswordOrToken");

            return new StoredCredential
            {
                Plugin = (string)e.Element("Plugin"),
                Identifier = (string)e.Element("Identifier"),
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
                Avatar = (string)e.Element("Avatar"),
            };
        }

        private static void SetAside(string path, string reason)
        {
            try
            {
                File.Move(
                    path,
                    path + "." + reason + "-" + DateTime.UtcNow.ToString("yyyyMMddHHmmss"),
                    true
                );
            }
            catch { }
        }

        private static void WriteFile(List<StoredCredential> credentials)
        {
            UnixPermissions.CreateDirectory(Path.GetDirectoryName(FilePath));

            StoredCredentialFile file = new StoredCredentialFile
            {
                Revision = CurrentRevision,
                Credentials = credentials
            };

            string temp = FilePath + ".tmp";

            File.WriteAllText(temp, JsonSerializer.Serialize(file, JsonOptions));
            UnixPermissions.RestrictFile(temp);

            File.Move(temp, FilePath, true);
        }

        private static string Context(string plugin, string identifier) => plugin + "\0" + identifier;

        private static StoredCredential ToStored(SavedCredential cred)
        {
            StoredCredential stored = new StoredCredential
            {
                Plugin = cred.Plugin,
                Identifier = cred.User?.Identifier ?? string.Empty,
                Username = cred.User?.Username ?? string.Empty,
                DisplayName = cred.User?.DisplayName ?? string.Empty,
                PasswordOrToken = new StoredSecret { Value = string.Empty },
                AuthenticationType = cred.AuthenticationType.ToString(),
                AutoLogin = cred.AutoLogin,
                Avatar = cred.User?.Avatar != null ? Convert.ToBase64String(cred.User.Avatar) : null,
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
            byte[] avatar = null;

            if (!string.IsNullOrEmpty(c.Avatar))
            {
                try
                {
                    avatar = Convert.FromBase64String(c.Avatar);
                }
                catch { }
            }

            AuthenticationMethod authType = AuthenticationMethod.Password;

            if (!string.IsNullOrEmpty(c.AuthenticationType))
                Enum.TryParse(c.AuthenticationType, out authType);

            var user = new User(
                c.DisplayName,
                c.Username,
                c.Identifier,
                null,
                PresenceStatus.Offline,
                avatar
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

        private static bool Matches(StoredCredential c, string plugin, string identifier) =>
            c.Plugin == plugin && c.Identifier == (identifier ?? string.Empty);

        internal static void Save(SavedCredential credential)
        {
            lock (Gate)
            {
                List<StoredCredential> credentials = ReadFile();
                StoredCredential stored = ToStored(credential);
                Predicate<StoredCredential> isSame = c => Matches(c, stored.Plugin, stored.Identifier);

                int index = credentials.FindIndex(isSame);

                if (index >= 0)
                {
                    stored.AutoLogin = credentials[index].AutoLogin;

                    if (string.IsNullOrEmpty(stored.Avatar))
                        stored.Avatar = credentials[index].Avatar;

                    credentials.RemoveAll(isSame);
                    credentials.Insert(index, stored);
                }
                else
                {
                    credentials.Add(stored);
                }

                WriteFile(credentials);
            }
        }

        internal static void SetAutoLogin(User user, string plugin, bool enabled)
        {
            lock (Gate)
            {
                List<StoredCredential> credentials = ReadFile();
                StoredCredential c = credentials.Find(x => Matches(x, plugin, user?.Identifier));

                if (c == null)
                    return;

                c.AutoLogin = enabled;
                WriteFile(credentials);
            }
        }

        internal static void UpdateAvatar(User user, string plugin)
        {
            if (user == null)
                return;

            lock (Gate)
            {
                List<StoredCredential> credentials = ReadFile();
                StoredCredential credential = credentials.Find(
                    c => Matches(c, plugin, user.Identifier)
                );

                if (credential == null)
                    return;

                credential.Avatar = user.Avatar != null
                    ? Convert.ToBase64String(user.Avatar)
                    : null;

                WriteFile(credentials);
            }
        }

        internal static bool MoveUp(User user, string plugin) => Move(user, plugin, -1);

        internal static bool MoveDown(User user, string plugin) => Move(user, plugin, 1);

        private static bool Move(User user, string plugin, int offset)
        {
            lock (Gate)
            {
                List<StoredCredential> credentials = ReadFile();
                int index = credentials.FindIndex(x => Matches(x, plugin, user?.Identifier));
                int target = index + offset;

                if (index < 0 || target < 0 || target >= credentials.Count)
                    return false;

                StoredCredential moved = credentials[index];
                credentials[index] = credentials[target];
                credentials[target] = moved;

                WriteFile(credentials);
                return true;
            }
        }

        internal static SavedCredential Get(User user, string plugin)
        {
            lock (Gate)
            {
                StoredCredential c = ReadFile().Find(x => Matches(x, plugin, user?.Identifier));
                return c == null ? null : FromStored(c);
            }
        }

        internal static SavedCredential GetFirst(string plugin)
        {
            lock (Gate)
            {
                StoredCredential c = ReadFile().Find(x => x.Plugin == plugin);
                return c == null ? null : FromStored(c);
            }
        }

        internal static SavedCredential[] GetAll()
        {
            lock (Gate)
            {
                return ReadFile().Select(FromStored).ToArray();
            }
        }

        internal static void Purge(User user, string plugin)
        {
            lock (Gate)
            {
                List<StoredCredential> credentials = ReadFile();
                credentials.RemoveAll(c => Matches(c, plugin, user?.Identifier));
                WriteFile(credentials);
            }
        }

        internal static void PurgePlugin(string plugin)
        {
            lock (Gate)
            {
                List<StoredCredential> credentials = ReadFile();
                credentials.RemoveAll(c => c.Plugin == plugin);
                WriteFile(credentials);
            }
        }

        internal static void PurgeAll()
        {
            lock (Gate)
            {
                if (File.Exists(LegacyFilePath))
                    File.Delete(LegacyFilePath);

                if (File.Exists(FilePath))
                    File.Delete(FilePath);
            }
        }
    }
}
