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

namespace Skymu.Enumerations
{
    public enum WindowChrome
    {
        SkypeAero,
        SkypeXP,
        Native,
        Acrylic,
        Unselected
    };

    public enum Soundpack
    {
        Enhanced,
        Skype2,
        Skype7,
        Skype8,
    };

    public enum NotificationTriggerType
    {
        ALL = 1,
        PING = 2,
        DM = 4,
        PDM = PING | DM,
    }
}
