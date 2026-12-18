using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.VisualTree;
using Skymu.Theming;

namespace Skymu.Skype6
{
    public partial class Home : UserControl
    {
        public Home()
        {
            InitializeComponent();
        }

        private Skymu.Skype6.Main Host => this.FindAncestorOfType<Skymu.Skype6.Main>();

        private void InitializeComponent()
        {
            AvaloniaXamlLoader.Load(this);
        }

    }
}
