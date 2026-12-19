using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Input;
using System.Linq;
using Yggdrasil.Models;

namespace Skymu.Skype7
{
    public partial class GroupProfileWindow : Window
    {
        public GroupProfileWindow()
        {
            InitializeComponent();
        }

        public GroupProfileWindow(Group group) : this()
        {
            TitleText.Text = group.DisplayName;
            int count = group.Members?.Length ?? 0;
            CountText.Text = count + (count == 1 ? " participant" : " participants");
            AdminText.Text = group.Members?.FirstOrDefault()?.DisplayName ?? "";
        }

        private void WorkInProgress_Click(object sender, RoutedEventArgs e)
        {
            Universal.ShowMessage("This part of the group profile is still being built.", "Group profile");
        }

        private void ChangePicture_Released(object sender, PointerReleasedEventArgs e)
        {
            Universal.ShowMessage("This part of the group profile is still being built.", "Group profile");
        }
    }
}
