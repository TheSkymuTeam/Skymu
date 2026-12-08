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

using System;
using System.Linq;

namespace Skymu.Formatting
{
    public static class InlineGifUrlResolver
    {
        public static bool TryResolve(string url, out Uri mediaUrl)
        {
            mediaUrl = null;
            if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url, UriKind.Absolute, out var uri))
                return false;
            return TryResolve(uri, out mediaUrl);
        }

        public static bool TryResolve(Uri uri, out Uri mediaUrl)
        {
            mediaUrl = null;
            if (uri == null || !uri.IsAbsoluteUri)
                return false;
            if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
                return false;
            if (!string.IsNullOrEmpty(uri.UserInfo) || uri.Port != 443)
                return false;
            if (!uri.AbsolutePath.EndsWith(".gif", StringComparison.OrdinalIgnoreCase))
                return false;

            string host = uri.Host.ToLowerInvariant();
            if (!IsTenorHost(host) && !IsGiphyHost(host) && !IsKlipyHost(host))
                return false;

            var builder = new UriBuilder(uri) { Fragment = string.Empty };
            mediaUrl = builder.Uri;
            return true;
        }

        private static bool IsTenorHost(string host)
        {
            return host == "media.tenor.com"
                || host == "c.tenor.com"
                || IsNumberedHost(host, "media", "tenor.com");
        }

        private static bool IsGiphyHost(string host)
        {
            return host == "media.giphy.com"
                || host == "i.giphy.com"
                || IsNumberedHost(host, "media", "giphy.com");
        }

        private static bool IsKlipyHost(string host)
        {
            return host == "static.klipy.com"
                || host == "media.klipy.com"
                || IsNumberedHost(host, "static", "klipy.com")
                || IsNumberedHost(host, "media", "klipy.com");
        }

        private static bool IsNumberedHost(string host, string prefix, string domain)
        {
            string domainPart = "." + domain;
            if (!host.StartsWith(prefix, StringComparison.Ordinal)
                || !host.EndsWith(domainPart, StringComparison.Ordinal))
                return false;

            string number = host.Substring(
                prefix.Length,
                host.Length - prefix.Length - domainPart.Length
            );
            return number.Length > 0 && number.All(char.IsDigit);
        }
    }
}
