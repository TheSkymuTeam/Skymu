using Avalonia.Controls;
using Avalonia.Interactivity;
using Skymu.AvaloniaTools;

namespace Skymu.Forms.Pages
{
    public partial class LogWindow : UserControl
    {
        public LogWindow() { InitializeComponent(); }

        public LogWindow(string text) : this()
        {
            LogBox.Text = text;
        }

        protected override void OnLoaded(RoutedEventArgs e)
        {
            base.OnLoaded(e);
            LogScroller.ScrollToEnd();
        }

        public async void CopyToClipboard()
        {
            await AvaloniaHelpers.SetClipboardText(LogBox.Text);
        }
    }
}