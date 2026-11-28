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

using System.Reflection;
using Skymu;
using Xunit;

namespace Skytest.Utilities
{
    public class ImageHelperTests
    {
        private static string Resolve(byte[] bytes, string name)
        {
            var type = typeof(Universal).Assembly.GetType("Skymu.Helpers.ImageHelper", throwOnError: true);
            var method = type.GetMethod("ResolveExtension", BindingFlags.Public | BindingFlags.Static);
            return (string)method.Invoke(null, new object[] { bytes, name });
        }

        [Theory]
        [InlineData("photo.png")]
        [InlineData("photo.jpg")]
        [InlineData("photo.jpeg")]
        [InlineData("photo.gif")]
        [InlineData("photo.webp")]
        public void ResolveExtension_KnownExtension_IsUnchanged(string name)
        {
            var bytes = new byte[] { 0, 1, 2, 3 };
            Assert.Equal(name, Resolve(bytes, name));
        }

        [Fact]
        public void ResolveExtension_PngMagicBytes_AppendsPng()
        {
            var bytes = new byte[] { 0x89, 0x50, 0x4E, 0x47 };
            Assert.Equal("photo.png", Resolve(bytes, "photo"));
        }

        [Fact]
        public void ResolveExtension_JpegMagicBytes_AppendsJpg()
        {
            var bytes = new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 };
            Assert.Equal("photo.jpg", Resolve(bytes, "photo"));
        }

        [Fact]
        public void ResolveExtension_GifMagicBytes_AppendsGif()
        {
            var bytes = new byte[] { 0x47, 0x49, 0x46, 0x38 };
            Assert.Equal("photo.gif", Resolve(bytes, "photo"));
        }

        [Fact]
        public void ResolveExtension_WebpMagicBytes_AppendsWebp()
        {
            var bytes = new byte[] { 0x52, 0x49, 0x46, 0x46 };
            Assert.Equal("photo.webp", Resolve(bytes, "photo"));
        }

        [Fact]
        public void ResolveExtension_UnknownBytes_LeavesName()
        {
            var bytes = new byte[] { 1, 2, 3, 4 };
            Assert.Equal("photo", Resolve(bytes, "photo"));
        }

        [Fact]
        public void ResolveExtension_ShortBytes_LeavesName()
        {
            Assert.Equal("photo", Resolve(new byte[1], "photo"));
        }
    }
}
