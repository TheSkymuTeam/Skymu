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
using System.Collections.Generic;
using Skymu;
using Skymu.Preferences;
using Skymu.ViewModels;
using Xunit;
using global::Yggdrasil.Enumerations;

namespace Skytest.ViewModels
{
    public class LoginViewModelTests : IDisposable
    {
        private readonly bool originalSwsOptOutShown = Settings.SWSOptOutShown;

        public LoginViewModelTests()
        {
            StubApp.Ensure();
            Settings.SWSOptOutShown = true;
        }

        public void Dispose()
        {
            Settings.SWSOptOutShown = originalSwsOptOutShown;
            StubApp.Ensure();
        }

        private static LoginViewModel NewViewModel()
            => new LoginViewModel(() => null);

        private static LoginViewModel.PluginListing Listing(
            string name,
            int index,
            AuthenticationMethod auth = AuthenticationMethod.Token)
            => new LoginViewModel.PluginListing(name, index, name.ToLowerInvariant(), auth, null, null);

        [Fact]
        public void Constructor_InitializesCollections()
        {
            var vm = NewViewModel();
            Assert.NotNull(vm.PluginItems);
            Assert.Empty(vm.PluginItems);
        }

        [Fact]
        public void GetPreferredDefaultListing_EmptyCollection_ReturnsNull()
        {
            Assert.Null(NewViewModel().GetPreferredDefaultListing());
        }

        [Fact]
        public void GetPreferredDefaultListing_ReturnsFirstItem()
        {
            var vm = NewViewModel();
            var first = Listing("stub", 0);
            vm.PluginItems.Add(first);
            vm.PluginItems.Add(Listing("other", 1));
            Assert.Same(first, vm.GetPreferredDefaultListing());
        }

        [Fact]
        public void GetPreferredDefaultListing_PrefersDiscordQrCode()
        {
            var vm = NewViewModel();
            vm.PluginItems.Add(Listing("stub", 0));
            var qr = Listing("discord", 1, AuthenticationMethod.QRCode);
            vm.PluginItems.Add(qr);
            vm.PluginItems.Add(Listing("discord", 2, AuthenticationMethod.Password));
            Assert.Same(qr, vm.GetPreferredDefaultListing());
        }

        [Fact]
        public void GetPreferredDefaultListing_PrefersDiscordPasswordWhenNoQr()
        {
            var vm = NewViewModel();
            vm.PluginItems.Add(Listing("stub", 0));
            var password = Listing("discord", 1, AuthenticationMethod.Password);
            vm.PluginItems.Add(password);
            Assert.Same(password, vm.GetPreferredDefaultListing());
        }

        [Fact]
        public void HandleProtocolSelected_SetsUniversalPluginAndRaisesEvent()
        {
            var vm = NewViewModel();
            Universal.PluginList = new[] { (global::Yggdrasil.ICore)StubApp.Plugin };
            var listing = Listing("stub", 0);
            var raised = new List<LoginViewModel.PluginListing>();
            vm.PluginSelectionUpdated += item => raised.Add(item);

            vm.HandleProtocolSelected(listing);

            Assert.Same(StubApp.Plugin, Universal.Plugin);
            Assert.Same(StubApp.Plugin, Universal.CallPlugin);
            Assert.Same(listing, vm.SelectedListing);
            Assert.Same(listing, Assert.Single(raised));
            StubApp.Ensure();
        }

        [Fact]
        public void SelectedListing_Setter_HandlesProtocolSelection()
        {
            var vm = NewViewModel();
            Universal.PluginList = new[] { (global::Yggdrasil.ICore)StubApp.Plugin };
            var listing = Listing("stub", 0);
            vm.SelectedListing = listing;
            Assert.Same(listing, vm.SelectedListing);
            Assert.Same(StubApp.Plugin, Universal.Plugin);
            StubApp.Ensure();
        }

        [Fact]
        public void ClearPendingAutoLogin_DoesNotThrow()
        {
            var vm = NewViewModel();
            var ex = Record.Exception(() => vm.ClearPendingAutoLogin());
            Assert.Null(ex);
            Assert.Null(vm.PendingAutoLogin);
        }
    }
}
