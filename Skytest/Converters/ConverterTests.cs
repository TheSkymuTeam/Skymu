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
using System.Globalization;
using Avalonia;
using Avalonia.Data;
using Avalonia.Media;
using Skymu.Converters;
using Skymu.ViewModels;
using Xunit;
using Yggdrasil.Enumerations;
using Yggdrasil.Models;

namespace Skytest.Converters
{
    public class ConverterTests
    {
        private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

        [Fact]
        public void BoolInverterConverter_InvertsBooleans()
        {
            var converter = new BoolInverterConverter();
            Assert.Equal(false, converter.Convert(true, typeof(bool), null, Culture));
            Assert.Equal(true, converter.Convert(false, typeof(bool), null, Culture));
            Assert.Equal(true, converter.ConvertBack(false, typeof(bool), null, Culture));
        }

        [Fact]
        public void BoolInverterConverter_UnsupportedValue_IsDoNothing()
        {
            Assert.Same(BindingOperations.DoNothing, new BoolInverterConverter().Convert("x", typeof(bool), null, Culture));
        }

        [Fact]
        public void BoolToDoubleConverter_UsesConfiguredValues()
        {
            var converter = new BoolToDoubleConverter { TrueValue = 12, FalseValue = 4 };
            Assert.Equal(12.0, converter.Convert(true, typeof(double), null, Culture));
            Assert.Equal(4.0, converter.Convert(false, typeof(double), null, Culture));
        }

        [Fact]
        public void HalfValueConverter_HalvesAndClamps()
        {
            var converter = new HalfValueConverter();
            Assert.Equal(70.0, converter.Convert(200.0, typeof(double), null, Culture));
            Assert.Equal(0.0, converter.Convert(20.0, typeof(double), null, Culture));
            Assert.Equal(0.0, converter.Convert("x", typeof(double), null, Culture));
        }

        [Fact]
        public void StringToUpperConverter_UppercasesUsingCulture()
        {
            var converter = new StringToUpperConverter();
            Assert.Equal("HELLO", converter.Convert("hello", typeof(string), null, Culture));
            Assert.Equal(string.Empty, converter.Convert(null, typeof(string), null, Culture));
        }

        [Fact]
        public void StringToIntegerConverter_RoundTrips()
        {
            var converter = new StringToIntegerConverter();
            Assert.Equal("42", converter.Convert(42, typeof(string), null, Culture));
            Assert.Equal("0", converter.Convert("x", typeof(string), null, Culture));
            Assert.Equal(42, converter.ConvertBack("42", typeof(int), null, Culture));
            Assert.Equal(0, converter.ConvertBack("x", typeof(int), null, Culture));
        }

        [Fact]
        public void StringToDoubleConverter_RoundTrips()
        {
            var converter = new StringToDoubleConverter();
            Assert.Equal("1.5", converter.Convert(1.5, typeof(string), null, Culture));
            Assert.Equal("30", converter.Convert("x", typeof(string), null, Culture));
            Assert.Equal(1.5, converter.ConvertBack("1.5", typeof(double), null, Culture));
            Assert.Equal(30.0, converter.ConvertBack("x", typeof(double), null, Culture));
        }

        [Fact]
        public void ConnectionStatusConverter_MapsStatusToIconIndex()
        {
            var converter = new ConnectionStatusConverter();
            Assert.Equal(2, converter.Convert(PresenceStatus.Online, typeof(int), null, Culture));
            Assert.Equal(0, converter.Convert("x", typeof(int), null, Culture));
        }

        [Fact]
        public void ChannelTypeConverter_MapsTypeToIconIndex()
        {
            var converter = new ChannelTypeConverter();
            Assert.Equal(1, converter.Convert(ChannelType.Voice, typeof(int), null, Culture));
            Assert.Equal(0, converter.Convert("x", typeof(int), null, Culture));
        }

        [Fact]
        public void EnumToBooleanConverter_ComparesEnumNames()
        {
            var converter = new EnumToBooleanConverter();
            Assert.Equal(true, converter.Convert(ChannelType.Voice, typeof(bool), "voice", Culture));
            Assert.Equal(false, converter.Convert(ChannelType.Voice, typeof(bool), "standard", Culture));
            Assert.Equal(ChannelType.Voice, converter.ConvertBack(true, typeof(ChannelType), "Voice", Culture));
        }

        [Fact]
        public void SkyLangParseConverter_FormatsLanguageEntry()
        {
            var converter = new SkyLangParseConverter();
            var result = Sta.Run(() => converter.Convert(
                new object[] { "unused", 7 },
                typeof(string),
                "sCALLP2_USERS_ONLINE",
                Culture
            ));
            Assert.IsType<Avalonia.Controls.TextBlock>(result);
        }

        [Fact]
        public void SenderToColorConverter_UsesRoleColorWhenPresent()
        {
            var converter = new SenderToColorConverter();
            var brush = Assert.IsType<SolidColorBrush>(converter.Convert(
                new object[] { "u1", false, 0x336699u },
                typeof(SolidColorBrush),
                null,
                Culture
            ));

            Assert.Equal(Color.FromRgb(0x33, 0x66, 0x99), brush.Color);
        }

        [Fact]
        public void SenderToColorConverter_UsesMeColorForServerWithoutRoleColor()
        {
            StubApp.Ensure();
            var vm = new MainViewModel();
            vm.SelectedConversation = new ServerChannel("general", "c1", "s1", 0, ChannelType.Standard);
            var me = new SolidColorBrush(Color.FromRgb(1, 2, 3));
            var other = new SolidColorBrush(Color.FromRgb(4, 5, 6));
            Application.Current.Resources["Message.Author.Me"] = me;
            Application.Current.Resources["Message.Author.Other"] = other;

            var brush = Sta.Run(() => new SenderToColorConverter().Convert(
                new object[] { "u2", false, 0u },
                typeof(SolidColorBrush),
                null,
                Culture
            ));

            Assert.Same(me, brush);
        }

        [Fact]
        public void SenderToColorConverter_UsesOtherColorOutsideServerWithoutRoleColor()
        {
            StubApp.Ensure();
            var vm = new MainViewModel();
            vm.SelectedConversation = Make.DM();
            var me = new SolidColorBrush(Color.FromRgb(1, 2, 3));
            var other = new SolidColorBrush(Color.FromRgb(4, 5, 6));
            Application.Current.Resources["Message.Author.Me"] = me;
            Application.Current.Resources["Message.Author.Other"] = other;

            var brush = Sta.Run(() => new SenderToColorConverter().Convert(
                new object[] { "u3", false, 0u },
                typeof(SolidColorBrush),
                null,
                Culture
            ));

            Assert.Same(other, brush);
        }
    }
}
