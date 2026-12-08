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

using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using System.Collections.Generic;

namespace Skymu.Forms
{
    public partial class About : Window
    {
        private bool _closing;
        public About()
        {
            InitializeComponent();
            BuildVersion.Text = "Version " + Universal.BUILD_INFO.GetVersionString() + " " + Universal.BUILD_INFO.GetCodeName() + (Universal.BUILD_INFO.IsBeta ? $" Beta {Universal.BUILD_INFO.BetaNumber}" : string.Empty);
            AddHandler(PointerPressedEvent, (_, __) => RequestClose(), RoutingStrategies.Tunnel);
            Deactivated += (_, __) => RequestClose();
        }

        private void RequestClose()
        {
            if (_closing)
                return;

            _closing = true;
            Close();
        }
    }
}
