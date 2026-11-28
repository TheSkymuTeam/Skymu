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
using System.Threading;

namespace Skytest
{
    internal static class Sta
    {
        internal static T Run<T>(Func<T> func)
        {
            StubApp.Ensure();
            if (!OperatingSystem.IsWindows())
                return func();

            T result = default;
            Exception failure = null;
            var thread = new Thread(() =>
            {
                try { result = func(); }
                catch (Exception ex) { failure = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (failure != null)
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
            return result;
        }

        internal static void Run(Action action) => Run<int>(() => { action(); return 0; });
    }
}
