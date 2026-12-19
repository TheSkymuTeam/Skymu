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

using System;
using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace Skymu.Controls
{
    public partial class QuickLTB : UserControl
    {
        public string Key
        {
            get { return (string)GetValue(KeyProperty); }
            set { SetValue(KeyProperty, value); }
        }
        public static readonly StyledProperty<string> KeyProperty =
            AvaloniaProperty.Register<QuickLTB, string>(nameof(Key), "");
        public TextWrapping TextWrapping
        {
            get { return GetValue(TextWrappingProperty); }
            set { SetValue(TextWrappingProperty, value); }
        }
        public static readonly StyledProperty<TextWrapping> TextWrappingProperty =
            AvaloniaProperty.Register<QuickLTB, TextWrapping>(nameof(TextWrapping), TextWrapping.NoWrap);

        public ObservableCollection<IBinding> Bindings { get; } =
            new ObservableCollection<IBinding>();

        static QuickLTB()
        {
            KeyProperty.Changed.AddClassHandler<QuickLTB>(OnKeyChange);
            TextWrappingProperty.Changed.AddClassHandler<QuickLTB>((q, _) => q.ApplyWrapping());
        }

        public QuickLTB()
        {
            InitializeComponent();
            ContentCtrl.PropertyChanged += (_, e) =>
            {
                if (e.Property == ContentControl.ContentProperty)
                    ApplyWrapping();
            };
            UpdateBinding();
            Bindings.CollectionChanged += (_, __) => UpdateBinding();
        }

        public static void OnKeyChange(AvaloniaObject d, AvaloniaPropertyChangedEventArgs e)
        {
            if (d is QuickLTB qltb)
                qltb.UpdateBinding();
        }

        private void ApplyWrapping()
        {
            if (TextWrapping != TextWrapping.NoWrap && ContentCtrl.Content is TextBlock tb)
                tb.TextWrapping = TextWrapping;
        }

        private void UpdateBinding()
        {
            var converter = (IMultiValueConverter)this.FindResource("SkyLangParseConverter");

            if (Bindings == null || Bindings.Count == 0)
            {
                if (string.IsNullOrEmpty(Key))
                    return;
                ContentCtrl.Content = converter.Convert(
                    Array.Empty<object>(), typeof(object), Key, CultureInfo.CurrentCulture);
                return;
            }

            var multiBinding = new MultiBinding
            {
                Converter = converter,
                ConverterParameter = Key
            };

            foreach (var binding in Bindings)
                multiBinding.Bindings.Add(binding);

            ContentCtrl.Bind(ContentControl.ContentProperty, multiBinding);
        }
    }
}