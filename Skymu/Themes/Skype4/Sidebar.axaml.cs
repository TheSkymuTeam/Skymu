using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.VisualTree;

namespace Skymu.Skype4
{
    public partial class Sidebar : UserControl
    {
        public Sidebar()
        {
            InitializeComponent();
        }

        private Skymu.Skype4.Main Host => this.FindAncestorOfType<Skymu.Skype4.Main>();

        private void InitializeComponent()
        {
            AvaloniaXamlLoader.Load(this);
        }

        internal void CallPhones_Click(object sender, PointerReleasedEventArgs e) => Host?.CallPhones_Click(sender, e);
        internal void CloseConversationHint(object sender, PointerReleasedEventArgs e) => Host?.CloseConversationHint(sender, e);
        internal void ConversationList_ItemClicked(object sender, PointerReleasedEventArgs e) => Host?.ConversationList_ItemClicked(sender, e);
        internal void Directory_Click(object sender, PointerReleasedEventArgs e) => Host?.Directory_Click(sender, e);
        internal void NewMenuItemClick(object sender, RoutedEventArgs e) => Host?.NewMenuItemClick(sender, e);
        internal void OnContactsLink(object sender, PointerReleasedEventArgs e) => Host?.OnContactsLink(sender, e);
        internal void SBNewBtn_Click(object sender, PointerReleasedEventArgs e) => Host?.SBNewBtn_Click(sender, e);
        internal void SearchBox_Focused(object sender, GotFocusEventArgs e) => Host?.SearchBox_Focused(sender, e);
        internal void SearchBox_TextChanged(object sender, TextChangedEventArgs e) => Host?.SearchBox_TextChanged(sender, e);
        internal void SearchBox_Unfocused(object sender, RoutedEventArgs e) => Host?.SearchBox_Unfocused(sender, e);
        internal void SidebarTab_BtnDown(object sender, PointerReleasedEventArgs e) => Host?.SidebarTab_BtnDown(sender, e);
        internal void StatusArea_Click(object sender, PointerReleasedEventArgs e) => Host?.StatusArea_Click(sender, e);
    }
}
