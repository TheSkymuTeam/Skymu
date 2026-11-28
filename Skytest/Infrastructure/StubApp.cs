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

using System;
using Skymu;
using Stub;
using Yggdrasil;
using Yggdrasil.Enumerations;
using Yggdrasil.Models;

namespace Skytest
{
    internal static class StubApp
    {
        private static readonly Core Instance = new Core();
        private static bool eventsWired;

        internal static Core Plugin => Instance;

        internal static SavedCredential Credential { get; } = new SavedCredential(
            new User("Saul Goodman", "sgoodman", "sgoodman", "Need an Attorney?"),
            "stub-token",
            AuthenticationMethod.Token,
            "stub"
        );

        static StubApp()
        {
            Ensure();
        }

        internal static void Ensure()
        {
            if (Universal.Plugin == null)
                Universal.Plugin = Instance;
            if (Universal.CallPlugin == null)
                Universal.CallPlugin = Instance;
            if (Universal.PluginList == null || Universal.PluginList.Length == 0)
                Universal.PluginList = new ICore[] { Instance };
            if (Universal.CurrentUser == null)
                Universal.CurrentUser = Authenticate();
        }

        internal static User Authenticate()
        {
            EnsureEvents();
            var result = Instance.Authenticate(Credential).GetAwaiter().GetResult();
            if (result != LoginResult.Success)
                throw new InvalidOperationException("stub login failed");
            return Instance.GetUserInfo().GetAwaiter().GetResult();
        }

        internal static void EnsureEvents()
        {
            if (eventsWired)
                return;
            Wire(Instance);
            eventsWired = true;
        }

        internal static Core NewPlugin()
        {
            var core = new Core();
            Wire(core);
            return core;
        }

        private static void Wire(Core core)
        {
            core.MessageTube += (sender, bottle) => { };
            core.DialogTube += (sender, bottle) => { };
            core.ListTube += (sender, bottle) => { };
            core.IncomingCallTube += (sender, bottle) => { };
            core.CallStateChangedTube += (sender, bottle) => { };
        }
    }
}
