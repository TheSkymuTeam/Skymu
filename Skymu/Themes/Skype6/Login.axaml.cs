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