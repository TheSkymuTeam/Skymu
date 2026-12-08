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

using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Yggdrasil;
using Skymu.Forms.Pages;

namespace Skymu.Forms.OptionPages.General
{
    public partial class Main : UserControl
    {
        public Main()
        {
            InitializeComponent();
        }

        private void OnLanguageSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            ComboBox comboBox = (ComboBox)sender;

            // Prevent accidental triggers on window loading
            if (comboBox == null || !comboBox.IsLoaded)
                return;

            Dialog dialog = new Dialog(
                                    type: SkinnedWindow.IconType.Question,
                                    content: "Changing this option requires restarting Skymu to apply properly.",
                                    header: "Would you like to restart Skymu?",
                                    brText: "No",
                                    blEnabled: true,
                                    blText: "Yes"
                                );
            dialog.window.ButtonRightAction = () =>
            {
                dialog.Close();
            };
            dialog.window.ButtonLeftAction = () =>
            {
                dialog.Close();
                Process.Start(Process.GetCurrentProcess().MainModule.FileName);
                Universal.Terminate();
            };
            dialog.Show();
        }
    }
}