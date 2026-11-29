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

using Microsoft.Data.Sqlite;
using System;
using System.Diagnostics;
using System.Linq;

namespace Skymu.Databases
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
        public AvatarsTable Avatars { get; private set; }

        public class AvatarsTable
        {
            private readonly DatabaseManager _db;
            private readonly object _backfillGate = new object();
            private bool _legacyBackfilled;

            public AvatarsTable(DatabaseManager db)
            {
                _db = db;
            }

            private void EnsureLegacyBackfill()
            {
                lock (_backfillGate)
                {
                    if (_legacyBackfilled)
                        return;
                    _legacyBackfilled = true;
                    BackfillLegacy();
                }
            }

            public AvatarRecord Read(AvatarKind kind, string identity)
            {
                if (string.IsNullOrEmpty(identity))
                    return null;

                EnsureLegacyBackfill();

                using (SqliteConnection connection = _db.CreateConnection())
                using (SqliteCommand cmd = connection.CreateCommand())
                {
                    cmd.CommandText =
                        "SELECT hash, image FROM Avatars WHERE kind = @kind AND identity = @identity LIMIT 1;";
                    cmd.Parameters.Add("@kind", SqliteType.Text).Value = kind.ToString();
                    cmd.Parameters.Add("@identity", SqliteType.Text).Value = identity;

                    using (SqliteDataReader reader = cmd.ExecuteReader())
                    {
                        if (!reader.Read())
                            return null;

                        string hash = reader.IsDBNull(0) ? null : reader.GetString(0);
                        byte[] image = reader.IsDBNull(1) ? null : (byte[])reader[1];
                        return new AvatarRecord(kind, identity, hash, image);
                    }
                }
            }

            public bool Write(AvatarKind kind, string identity, string hash, byte[] image)
            {
                if (string.IsNullOrEmpty(identity))
                    return false;

                using (SqliteConnection connection = _db.CreateConnection())
                {
                    SqliteTransaction transaction = connection.BeginTransaction();
                    try
                    {
                        using (SqliteCommand cmd = connection.CreateCommand())
                        {
                            cmd.Transaction = transaction;
                            cmd.CommandText =
                                @"
                                INSERT INTO Avatars (kind, identity, hash, image)
                                VALUES (@kind, @identity, @hash, @image)
                                ON CONFLICT(kind, identity) DO UPDATE SET
                                    hash  = excluded.hash,
                                    image = excluded.image;";
                            cmd.Parameters.Add("@kind", SqliteType.Text).Value = kind.ToString();
                            cmd.Parameters.Add("@identity", SqliteType.Text).Value = identity;
                            cmd.Parameters.Add("@hash", SqliteType.Text).Value =
                                (object)hash ?? DBNull.Value;
                            cmd.Parameters.Add("@image", SqliteType.Blob).Value =
                                (object)image ?? DBNull.Value;
                            cmd.ExecuteNonQuery();
                        }

                        if (image != null && image.Length > 0)
                            MirrorToLegacyColumns(connection, transaction, kind, identity, image);

                        transaction.Commit();
                    }
                    catch (Exception)
                    {
                        transaction.Rollback();
                        throw;
                    }
                }

                return true;
            }

            public void BackfillLegacy()
            {
                try
                {
                    using (SqliteConnection connection = _db.CreateConnection())
                    {
                        ImportLegacyColumns(connection);
                    }
                }
                catch (Exception ex)
                {
                    Debug.WriteLine("Avatar cache backfill failed: " + ex.Message);
                }
            }

            private void ImportLegacyColumns(SqliteConnection connection)
            {
                ImportLegacyAvatarColumn(connection, "Accounts", "skypename", "avatar_image", AvatarKind.User, true);
                ImportLegacyAvatarColumn(connection, "Contacts", "skypename", "avatar_image", AvatarKind.User, true);
                ImportLegacyAvatarColumn(connection, "Conversations", "conversation_id", "meta_picture", AvatarKind.Group, true, "type = 2");
                ImportLegacyAvatarColumn(connection, "Servers", "identity", "icon", AvatarKind.Server, false);
            }

            private void ImportLegacyAvatarColumn(
                SqliteConnection connection,
                string table,
                string identityColumn,
                string imageColumn,
                AvatarKind kind,
                bool convertIdentity,
                string where = null
            )
            {
                string sql =
                    $"SELECT {identityColumn}, {imageColumn} FROM {table} " +
                    $"WHERE {imageColumn} IS NOT NULL AND length({imageColumn}) > 0";
                if (!string.IsNullOrEmpty(where))
                    sql += " AND " + where;

                var rows = new System.Collections.Generic.List<(string Identity, byte[] Image)>();
                using (SqliteCommand cmd = connection.CreateCommand())
                {
                    cmd.CommandText = sql;
                    using (SqliteDataReader reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            if (reader.IsDBNull(0) || reader.IsDBNull(1))
                                continue;

                            string identity = reader.GetString(0);
                            if (convertIdentity)
                                identity = UnconvertIdentifier(identity);
                            byte[] image = StripLegacyPrefix((byte[])reader[1]);
                            if (image.Length == 0)
                                continue;

                            rows.Add((identity, image));
                        }
                    }
                }

                foreach (var row in rows)
                    InsertIfMissing(connection, kind, row.Identity, null, row.Image);
            }

            private static void InsertIfMissing(
                SqliteConnection connection,
                AvatarKind kind,
                string identity,
                string hash,
                byte[] image
            )
            {
                using (SqliteCommand cmd = connection.CreateCommand())
                {
                    cmd.CommandText =
                        @"
                        INSERT INTO Avatars (kind, identity, hash, image)
                        VALUES (@kind, @identity, @hash, @image)
                        ON CONFLICT(kind, identity) DO UPDATE SET
                            hash  = CASE WHEN Avatars.hash IS NULL OR Avatars.hash = ''
                                         THEN excluded.hash ELSE Avatars.hash END,
                            image = CASE WHEN Avatars.image IS NULL OR length(Avatars.image) = 0
                                         THEN excluded.image ELSE Avatars.image END;";
                    cmd.Parameters.Add("@kind", SqliteType.Text).Value = kind.ToString();
                    cmd.Parameters.Add("@identity", SqliteType.Text).Value = identity;
                    cmd.Parameters.Add("@hash", SqliteType.Text).Value = (object)hash ?? DBNull.Value;
                    cmd.Parameters.Add("@image", SqliteType.Blob).Value = image;
                    cmd.ExecuteNonQuery();
                }
            }

            private static byte[] StripLegacyPrefix(byte[] image)
            {
                if (image == null || image.Length == 0 || image[0] != 0x00)
                    return image;
                return image.Skip(1).ToArray();
            }

            private void MirrorToLegacyColumns(
                SqliteConnection connection,
                SqliteTransaction transaction,
                AvatarKind kind,
                string identity,
                byte[] image
            )
            {
                byte[] legacyImage = PrepareAvatarBytes(image);
                string converted = ConvertIdentifier(identity);

                using (SqliteCommand cmd = connection.CreateCommand())
                {
                    cmd.Transaction = transaction;
                    cmd.Parameters.Add("@image", SqliteType.Blob).Value = legacyImage;
                    cmd.Parameters.Add("@identity", SqliteType.Text).Value = converted;
                    cmd.Parameters.Add("@rawIdentity", SqliteType.Text).Value = identity;

                    switch (kind)
                    {
                        case AvatarKind.User:
                            cmd.CommandText =
                                @"
                                UPDATE Accounts
                                SET avatar_image = COALESCE(@image, avatar_image)
                                WHERE skypename = @identity;
                                UPDATE Contacts
                                SET avatar_image = COALESCE(@image, avatar_image)
                                WHERE skypename = @identity;
                                UPDATE Conversations
                                SET meta_picture = COALESCE(@image, meta_picture)
                                WHERE dialog_partner = @identity AND type = 1;";
                            break;
                        case AvatarKind.Group:
                            cmd.CommandText =
                                @"
                                UPDATE Conversations
                                SET meta_picture = COALESCE(@image, meta_picture)
                                WHERE conversation_id = @identity AND type = 2;";
                            break;
                        case AvatarKind.Server:
                            cmd.CommandText =
                                @"
                                UPDATE Servers
                                SET icon = COALESCE(@image, icon)
                                WHERE identity = @rawIdentity;";
                            break;
                        default:
                            return;
                    }

                    cmd.ExecuteNonQuery();
                }
            }
        }
    }
}
