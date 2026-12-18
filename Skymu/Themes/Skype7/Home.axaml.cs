using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.VisualTree;
using Skymu.Theming;

namespace Skymu.Skype7
{
    public partial class Home : UserControl
    {
        public Home()
        {
            InitializeComponent();
        }

        private Skymu.Skype7.Main Host => this.FindAncestorOfType<Skymu.Skype7.Main>();

        private void InitializeComponent()
        {
            AvaloniaXamlLoader.Load(this);
        }

    }
}
