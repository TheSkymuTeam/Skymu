using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.VisualTree;
using Skymu.Theming;

namespace Skymu.Skype7
{
    public partial class Chat : UserControl
    {
        public Chat()
        {
            InitializeComponent();
        }

        private Skymu.Skype7.Main Host => this.FindAncestorOfType<Skymu.Skype7.Main>();

        private void InitializeComponent()
        {
            AvaloniaXamlLoader.Load(this);
        }

        internal void AddButtonClick(object sender, PointerReleasedEventArgs e) => Host?.AddButtonClick(sender, e);
        internal void CallButtonClick(object sender, PointerReleasedEventArgs e) => Host?.CallButtonClick(sender, e);
        internal void ChatTopBarSplitter_PointerMoved(object sender, PointerEventArgs e) => Host?.ChatTopBarSplitter_PointerMoved(sender, e);
        internal void ChatTopBarSplitter_Press(object sender, PointerPressedEventArgs e) => Host?.ChatTopBarSplitter_Press(sender, e);
        internal void ChatTopbarAvatar_PointerReleased(object sender, PointerReleasedEventArgs e) => Host?.ChatTopbarAvatar_PointerReleased(sender, e);
        internal void ComposerEdge_Down(object sender, PointerPressedEventArgs e) => Host?.ComposerEdge_Down(sender, e);
        internal void ComposerEdge_Move(object sender, PointerEventArgs e) => Host?.ComposerEdge_Move(sender, e);
        internal void ComposerEdge_Up(object sender, PointerReleasedEventArgs e) => Host?.ComposerEdge_Up(sender, e);
        internal void ConversationItemsList_Loaded(object sender, RoutedEventArgs e) => Host?.ConversationItemsList_Loaded(sender, e);
        internal void EmojiButton_Open(object sender, PointerReleasedEventArgs e) => Host?.EmojiButton_Open(sender, e);
        internal void EmojiTabAll_Click(object sender, PointerReleasedEventArgs e) => Host?.EmojiTabAll_Click(sender, e);
        internal void EmojiTabRecent_Click(object sender, PointerReleasedEventArgs e) => Host?.EmojiTabRecent_Click(sender, e);
        internal void FilterAll_Click(object sender, PointerReleasedEventArgs e) => Host?.FilterAll_Click(sender, e);
        internal void HeaderAvatar_Click(object sender, PointerReleasedEventArgs e) => Host?.HeaderAvatar_Click(sender, e);
        internal void MessageTextBox_Focused(object sender, GotFocusEventArgs e) => Host?.MessageTextBox_Focused(sender, e);
        internal void MessageTextBox_PreviewKeyDown(object sender, KeyEventArgs e) => Host?.MessageTextBox_PreviewKeyDown(sender, e);
        internal void MessageTextBox_TextChanged(object sender, TextChangedEventArgs e) => Host?.MessageTextBox_TextChanged(sender, e);
        internal void MessageTextBox_Unfocused(object sender, RoutedEventArgs e) => Host?.MessageTextBox_Unfocused(sender, e);
        internal void OnMsgSendClickButton(object sender, PointerReleasedEventArgs e) => Host?.OnMsgSendClickButton(sender, e);
        internal void Participants_Click(object sender, PointerReleasedEventArgs e) => Host?.Participants_Click(sender, e);
        internal void SendHover_Enter(object sender, PointerEventArgs e) => Host?.SendHover_Enter(sender, e);
        internal void SendHover_Leave(object sender, PointerEventArgs e) => Host?.SendHover_Leave(sender, e);
        internal void StripHover_Enter(object sender, PointerEventArgs e) => Host?.StripHover_Enter(sender, e);
        internal void StripHover_Leave(object sender, PointerEventArgs e) => Host?.StripHover_Leave(sender, e);
        internal void TitleWash_Enter(object sender, PointerEventArgs e) => Host?.TitleWash_Enter(sender, e);
        internal void TitleWash_Leave(object sender, PointerEventArgs e) => Host?.TitleWash_Leave(sender, e);
    }
}
