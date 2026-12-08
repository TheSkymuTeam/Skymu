/*==========================================================*/
// Copyright © The Skymu Team and other contributors.
// For any inquiries or concerns, email contact@skymu.app.
/*==========================================================*/
// Modification or redistribution of this code is governed
// by the terms set out in the GNU AGPL, version 3.0.
/*==========================================================*/
// License: https://www.gnu.org/licenses/agpl-3.0.html
// SPDX-License-Identifier: AGPL-3.0-or-later
/*==========================================================*/

namespace Skymu
{
    internal class DebugConfig
    {
        internal static bool TestMode = false; // disables plugin login, signs you directly into stub
        internal static bool DisableAutoLogin = false; // disables plugin auto login for testing
        internal static bool LocalizeDesigner = false; // localize the XAML designer
    }
}
