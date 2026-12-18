using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.VisualTree;
using Skymu.Theming;

namespace Skymu.Skype5
{
    public partial class Home : UserControl
    {
        public Home()
        {
            InitializeComponent();
        }

        private Skymu.Skype5.Main Host => this.FindAncestorOfType<Skymu.Skype5.Main>();

        private void InitializeComponent()
        {
            AvaloniaXamlLoader.Load(this);
        }

        internal void OnFeedbackClick(object sender, PointerReleasedEventArgs e) => Host?.OnFeedbackClick(sender, e);
    }
}
