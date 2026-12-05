using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Skymu.ViewModels;
using System;
using System.Linq;
using Yggdrasil.Models;

namespace Skymu.Forms
{
    public partial class Profile : Window
    {
        private const double ParamColumnWidth = 104;

        public string DisplayName { get; }

        public Conversation Conversation { get; }

        public Profile() : this(null) { }

        public Profile(Conversation conversation)
        {
            Conversation = conversation;
            DisplayName = conversation?.DisplayName ?? string.Empty;
            DataContext = this;
            InitializeComponent();

            Title = Universal.Lang["sF_USERPROFILE_CAPTION2"];

            try
            {
                if (closeButton != null)
                    closeButton.Content = Universal.Lang["sZAPBUTTON_CLOSE"];
            }
            catch
            {
            }

            PopulateInfoRows(conversation);
        }

        private void PopulateInfoRows(Conversation conversation)
        {
            if (conversation == null)
                return;

            avatarImage.Source = Skymu.Helpers.ImageHelper.GenerateFromArray(conversation?.Avatar);

            if (conversation is DirectMessage dm)
            {
                statusIcon.DefaultIndex = MainViewModel.GetIntFromStatus(dm.Partner.ConnectionStatus);
                PopulateDirectMessageRows(dm);
            }
            else if (conversation is Group group)
            {
                statusIcon.DefaultIndex = 21;
                PopulateGroupRows(group);
            }
            else
            {
                if (!string.IsNullOrEmpty(conversation.DisplayName))
                    AddInfoRow(Universal.Lang["sF_USERPROFILE_LB_FULLNAME"], conversation.DisplayName);
            }
        }

        private void PopulateDirectMessageRows(DirectMessage dm)
        {
            User partner = dm.Partner;

            if (partner == null)
            {
                if (!string.IsNullOrEmpty(dm.DisplayName))
                    AddInfoRow(Universal.Lang["sF_USERPROFILE_LB_FULLNAME"], dm.DisplayName);
                return;
            }

            if (!string.IsNullOrEmpty(partner.DisplayName))
                AddInfoRow(Universal.Lang["sF_USERPROFILE_LB_FULLNAME"], partner.DisplayName);

            if (!string.IsNullOrEmpty(partner.Username))
                AddInfoRow(Universal.Lang["sF_USERENTRY_LABEL_USERNAME"], partner.Username);
        }

        private void PopulateGroupRows(Group group)
        {
            if (!string.IsNullOrEmpty(group.DisplayName))
                AddInfoRow(Universal.Lang["sF_USERPROFILE_LB_FULLNAME"], group.DisplayName);

            var members = group.Members ?? Array.Empty<User>();
            foreach (User member in members.Where(m => m != null))
            {
                string memberName = member.DisplayName ?? member.Username ?? string.Empty;
                string memberValue = !string.IsNullOrEmpty(member.Username) ? member.Username : string.Empty;
                AddInfoRow(memberName, memberValue);
            }
        }

        private void AddInfoRow(string paramName, string content)
        {
            var row = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions
                {
                    new ColumnDefinition(new GridLength(ParamColumnWidth)),
                    new ColumnDefinition(GridLength.Star)
                },
                HorizontalAlignment = HorizontalAlignment.Stretch
            };

            var name = new TextBlock { Text = paramName };
            name.Classes.Add("paramName");
            Grid.SetColumn(name, 0);

            var value = new TextBlock { Text = content, TextTrimming = Avalonia.Media.TextTrimming.CharacterEllipsis };
            value.Classes.Add("paramContent");
            Grid.SetColumn(value, 1);

            row.Children.Add(name);
            row.Children.Add(value);
            infoPanel.Children.Add(row);
        }

        private void CloseButton_Click(object? sender, RoutedEventArgs e) => Close();
    }
}


