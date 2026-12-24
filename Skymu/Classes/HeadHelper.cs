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

// Why the fuck is this called head helper? head of what? jim named this file, I guess when a mans hungry he thinks of bread(sticks)??

// YO AND THERES NOT EVEN A CLASS CALLED HEADHELPER???

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using Yggdrasil.Models;

namespace Skymu
{
    public class DateHeaderItem
    {
        public string DateText { get; set; }
        public string BoldText { get; set; }
        public string NormalText { get; set; }
        public override string ToString() => DateText ?? string.Empty;
    }

    public class CategoryHeaderItem
    {
        public string CategoryName { get; set; }

        public override string ToString() => CategoryName ?? string.Empty;
    }

    public class CompactRecentsHelper
    {
        public static ObservableCollection<object> GroupByDate(
            IEnumerable<Conversation> conversations,
            bool preserveOrder = false
        )
        {
            var result = new ObservableCollection<object>();

            if (conversations == null)
                return result;

            var list = conversations.ToList();

            if (list.Count == 0)
                return result;

            var sorted = preserveOrder
                ? list
                : list.OrderByDescending(c => c.LastMessageTime).ToList();

            var groups = sorted
                .GroupBy(c => GetDateKey(c.LastMessageTime))
                .ToDictionary(g => g.Key, g => g.ToList());

            var reference = list.Max(c => c.LastMessageTime);

            var sortedKeys = groups
                .Keys.OrderByDescending(k => ParseDateKey(k, reference))
                .ToList();

            foreach (var key in sortedKeys)
            {
                var sample = groups[key][0].LastMessageTime;
                var full = sample.ToString("dddd, MMMM d, yyyy", CultureInfo.CurrentCulture);
                var relative =
                    key == Universal.Lang["sTODAY"] || key == Universal.Lang["sYESTERDAY"];

                result.Add(
                    new DateHeaderItem
                    {
                        DateText = key,
                        BoldText = relative ? key : full,
                        NormalText = relative ? " " + full : string.Empty,
                    }
                );

                foreach (var convo in groups[key])
                    result.Add(convo);
            }

            return result;
        }

        private static string GetDateKey(DateTime dt)
        {
            var today = DateTime.Today;

            var dateOnly = dt.Date;

            if (dateOnly == today)
                return Universal.Lang["sTODAY"];

            if (dateOnly == today.AddDays(-1))
                return Universal.Lang["sYESTERDAY"];

            return dt.ToString("dddd, MMMM d, yyyy", CultureInfo.CurrentCulture);
        }

        private static DateTime ParseDateKey(string key, DateTime reference)
        {
            var today = DateTime.Today;

            if (key == Universal.Lang["sTODAY"])
                return today;

            if (key == Universal.Lang["sYESTERDAY"])
                return today.AddDays(-1);

            if (
                DateTime.TryParseExact(
                    key,
                    "dddd, MMMM d, yyyy",
                    CultureInfo.CurrentCulture,
                    DateTimeStyles.None,
                    out DateTime parsed
                )
            )
                return parsed;

            return reference;
        }
    }

    public class ServerChannelHelper
    {
        public static ObservableCollection<object> GroupByCategory(
            List<ServerChannel> channels,
            Dictionary<string, string> categoryMap
        )
        {
            var result = new ObservableCollection<object>();

            if (channels == null || channels.Count == 0)
                return result;

            var uncategorized = channels
                .Where(c => string.IsNullOrEmpty(c.CategoryID))
                .OrderBy(c => c.Position);

            foreach (var channel in uncategorized)
                result.Add(channel);

            var categorized = channels
                .Where(c => !string.IsNullOrEmpty(c.CategoryID))
                .GroupBy(c => c.CategoryID)
                .Select(g => new
                {
                    CategoryId = g.Key,

                    Channels = g.OrderBy(c => c.Position).ToList(),

                    Position = g.Min(c => c.Position),
                })
                .OrderBy(g => g.Position);

            foreach (var group in categorized)
            {
                string categoryName =
                    categoryMap != null && categoryMap.TryGetValue(group.CategoryId, out var name)
                        ? name
                        : "Unknown Category";

                result.Add(new CategoryHeaderItem { CategoryName = categoryName });

                foreach (var channel in group.Channels)
                    result.Add(channel);
            }

            return result;
        }
    }
}
