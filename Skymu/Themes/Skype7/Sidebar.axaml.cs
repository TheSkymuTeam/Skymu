using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.VisualTree;
using Skymu.Theming;

namespace Skymu.Skype7
{
    public partial class Sidebar : UserControl
    {
        public Sidebar()
        {
            InitializeComponent();
        }

        private Skymu.Skype7.Main Host => this.FindAncestorOfType<Skymu.Skype7.Main>();

        private void InitializeComponent()
        {
            AvaloniaXamlLoader.Load(this);
        }

        internal void AddContact_Click(object sender, PointerReleasedEventArgs e) => Host?.AddContact_Click(sender, e);
        internal void AddContact_Close(object sender, PointerReleasedEventArgs e) => Host?.AddContact_Close(sender, e);
        internal void CallPhones_Click(object sender, PointerReleasedEventArgs e) => Host?.CallPhones_Click(sender, e);
        internal void ConversationList_ItemClicked(object sender, PointerReleasedEventArgs e) => Host?.ConversationList_ItemClicked(sender, e);
        internal void FilterAll_Click(object sender, PointerReleasedEventArgs e) => Host?.FilterAll_Click(sender, e);
        internal void GlobalUserCount_Click(object sender, PointerReleasedEventArgs e) => Host?.GlobalUserCount_Click(sender, e);
        internal void HomeButton_Click(object sender, PointerReleasedEventArgs e) => Host?.HomeButton_Click(sender, e);
        internal void Pill_Enter(object sender, PointerEventArgs e) => Host?.Pill_Enter(sender, e);
        internal void Pill_Leave(object sender, PointerEventArgs e) => Host?.Pill_Leave(sender, e);
        internal void SearchBox_Focused(object sender, GotFocusEventArgs e) => Host?.SearchBox_Focused(sender, e);
        internal void SearchBox_Unfocused(object sender, RoutedEventArgs e) => Host?.SearchBox_Unfocused(sender, e);
        internal void SidebarTab_BtnDown(object sender, PointerReleasedEventArgs e) => Host?.SidebarTab_BtnDown(sender, e);
        internal void SidebarTab_Hover(object sender, PointerEventArgs e) => Host?.SidebarTab_Hover(sender, e);
        internal void SidebarTab_Leave(object sender, PointerEventArgs e) => Host?.SidebarTab_Leave(sender, e);
        internal void StatusArea_Click(object sender, PointerReleasedEventArgs e) => Host?.StatusArea_Click(sender, e);
        internal void StatusArea_MouseEnter(object sender, PointerEventArgs e) => Host?.StatusArea_MouseEnter(sender, e);
        internal void StatusArea_MouseLeave(object sender, PointerEventArgs e) => Host?.StatusArea_MouseLeave(sender, e);
        internal void Wash_Enter(object sender, PointerEventArgs e) => Host?.Wash_Enter(sender, e);
        internal void Wash_Leave(object sender, PointerEventArgs e) => Host?.Wash_Leave(sender, e);
    }
}
