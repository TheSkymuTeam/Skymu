using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.VisualTree;
using Skymu.Theming;

namespace Skymu.Skype6
{
    public partial class Sidebar : UserControl
    {
        public Sidebar()
        {
            InitializeComponent();
        }

        private Skymu.Skype6.Main Host => this.FindAncestorOfType<Skymu.Skype6.Main>();

        private void InitializeComponent()
        {
            AvaloniaXamlLoader.Load(this);
        }

        internal void AddContact_Click(object sender, PointerReleasedEventArgs e) => Host?.AddContact_Click(sender, e);
        internal void AddContact_Close(object sender, PointerReleasedEventArgs e) => Host?.AddContact_Close(sender, e);
        internal void CallPhones_Click(object sender, PointerReleasedEventArgs e) => Host?.CallPhones_Click(sender, e);
        internal void ConversationList_ItemClicked(object sender, PointerReleasedEventArgs e) => Host?.ConversationList_ItemClicked(sender, e);
        internal void GlobalUserCount_Click(object sender, PointerReleasedEventArgs e) => Host?.GlobalUserCount_Click(sender, e);
        internal void HomeButton_Click(object sender, PointerReleasedEventArgs e) => Host?.HomeButton_Click(sender, e);
        internal void SearchBox_Focused(object sender, GotFocusEventArgs e) => Host?.SearchBox_Focused(sender, e);
        internal void SearchBox_TextChanged(object sender, TextChangedEventArgs e) => Host?.SearchBox_TextChanged(sender, e);
        internal void SearchBox_Unfocused(object sender, RoutedEventArgs e) => Host?.SearchBox_Unfocused(sender, e);
        internal void SidebarTab_BtnDown(object sender, PointerReleasedEventArgs e) => Host?.SidebarTab_BtnDown(sender, e);
        internal void StatusArea_Click(object sender, PointerReleasedEventArgs e) => Host?.StatusArea_Click(sender, e);
    }
}
