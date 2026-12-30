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

using Skymu.ViewModels;
using Avalonia;
using Skymu.Managers.Themes;

namespace Skymu.Skype5
{
    public partial class Login : LoginWindowBase
    {
        public Login() 
        {
            InitializeComponent();
            InitializeLoginWindow(new LoginViewModel(session => new Main(session)));
        }
    }
}