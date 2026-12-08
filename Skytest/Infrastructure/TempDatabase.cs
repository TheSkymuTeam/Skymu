/*==========================================================*/
// Copyright © The Skymu Team and other contributors.
// For any inquiries or concerns, email contact@skymu.app.
/*==========================================================*/
// Modification or redistribution of this code is governed
// by the terms set out in the GNU General Public License 3.0.
/*==========================================================*/
// License: https://www.skymu.app/licenses/gpl-3.0
// SPDX-License-Identifier: GPL-3.0-or-later
/*==========================================================*/

using System;
using System.IO;
using Skymu.Databases;

namespace Skytest
{
    internal sealed class TempDatabase : IDisposable
    {
        internal string Folder { get; }
        internal DatabaseManager Db { get; }

        internal TempDatabase()
        {
            StubApp.Ensure();
            Folder = Path.Combine(Path.GetTempPath(), "Skytest_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Folder);
            Db = new DatabaseManager(user: null, custom_db_folder: Folder);
        }

        public void Dispose()
        {
            try { Directory.Delete(Folder, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
