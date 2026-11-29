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

using Skymu.Databases;
using System.Collections.Generic;
using System.Linq;
using Yggdrasil.Models;

namespace Skymu.ViewModels
{
    public sealed class SkymuSession
    {
        public User User { get; }
        public DatabaseManager Database { get; }
        public IReadOnlyList<DirectMessage> Contacts { get; }
        public IReadOnlyList<Conversation> Conversations { get; }

        public SkymuSession(
            User user,
            DatabaseManager database,
            IList<DirectMessage> contacts,
            IList<Conversation> conversations
        )
        {
            User = user;
            Database = database;
            Contacts = contacts?.ToList() ?? new List<DirectMessage>();
            Conversations = conversations?.ToList() ?? new List<Conversation>();
        }
    }
}
