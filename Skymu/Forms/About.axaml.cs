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
            BuildVersion.Text = "v" + Universal.BUILD_INFO.GetVersionString(false) + " " + Universal.BUILD_INFO.GetCodeName() + " " + (Universal.BUILD_INFO.IsBeta ? $"Beta {Universal.BUILD_INFO.BetaNumber}" : string.Empty);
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
