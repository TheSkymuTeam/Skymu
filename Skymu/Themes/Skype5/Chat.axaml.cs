using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.VisualTree;
using Skymu.Theming;

namespace Skymu.Skype5
{
    public partial class Chat : UserControl
    {
        public Chat()
        {
            InitializeComponent();
        }

        private Skymu.Skype5.Main Host => this.FindAncestorOfType<Skymu.Skype5.Main>();

        private void InitializeComponent()
        {
            AvaloniaXamlLoader.Load(this);
        }

        internal void AddButtonClick(object sender, PointerReleasedEventArgs e) => Host?.AddButtonClick(sender, e);
        internal void CallButtonClick(object sender, PointerReleasedEventArgs e) => Host?.CallButtonClick(sender, e);
        internal void CancelReply_Click(object sender, PointerReleasedEventArgs e) => Host?.CancelReply_Click(sender, e);
        internal void ChatTopBarSplitter_PointerMoved(object sender, PointerEventArgs e) => Host?.ChatTopBarSplitter_PointerMoved(sender, e);
        internal void ChatTopBarSplitter_Press(object sender, PointerPressedEventArgs e) => Host?.ChatTopBarSplitter_Press(sender, e);
        internal void ChatTopbarAvatar_PointerReleased(object sender, PointerReleasedEventArgs e) => Host?.ChatTopbarAvatar_PointerReleased(sender, e);
        internal void Chat_Close(object sender, PointerReleasedEventArgs e) => Host?.Chat_Close(sender, e);
        internal void ConversationItemsList_Loaded(object sender, RoutedEventArgs e) => Host?.ConversationItemsList_Loaded(sender, e);
        internal void EmojiButton_Click(object sender, PointerReleasedEventArgs e) => Host?.EmojiButton_Click(sender, e);
        internal void MessageTextBox_Focused(object sender, GotFocusEventArgs e) => Host?.MessageTextBox_Focused(sender, e);
        internal void MessageTextBox_TextChanged(object sender, TextChangedEventArgs e) => Host?.MessageTextBox_TextChanged(sender, e);
        internal void MessageTextBox_Unfocused(object sender, RoutedEventArgs e) => Host?.MessageTextBox_Unfocused(sender, e);
        internal void OnMsgSendClickButton(object sender, PointerReleasedEventArgs e) => Host?.OnMsgSendClickButton(sender, e);
    }
}
