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

using Skymu.ViewModels;
using Avalonia;
using Skymu.Theming;

namespace Skymu.Skype6
{
    public partial class Login : LoginWindowBase
    {
        public Login() 
        {
            InitializeComponent();
            //ThemeManager.Load("default"); // TODO themes login
            InitializeLoginWindow(new LoginViewModel(session => new Main(session)));
        }

        protected override void OnLoginButtonUpdated(bool enabled)
        {
            LoginButton.Opacity = enabled ? 1 : 0.4;
        }
    }
}