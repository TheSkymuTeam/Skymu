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

// Misc methods for Jim's compact sidebar la !

using Avalonia.Controls;
using Avalonia.Controls.Templates;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using Yggdrasil.Models;

namespace Skymu.UI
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

    public class CompactRecentsTemplateSelector : IDataTemplate
    {
        public IDataTemplate DateHeaderTemplate { get; set; }
        public IDataTemplate CompactDirectMessageTemplate { get; set; }
        public IDataTemplate CompactGroupTemplate { get; set; }

        public bool Match(object data) =>
            data is DateHeaderItem || data is DirectMessage || data is Group;

        public Control Build(object data)
        {
            IDataTemplate template = null;

            if (data is DateHeaderItem)
                template = DateHeaderTemplate;
            else if (data is DirectMessage)
                template = CompactDirectMessageTemplate;
            else if (data is Group)
                template = CompactGroupTemplate;

            return template?.Build(data);
        }
    }

}
