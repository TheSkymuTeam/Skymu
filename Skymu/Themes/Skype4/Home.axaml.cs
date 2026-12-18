using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.VisualTree;

namespace Skymu.Skype4
{
    public partial class Home : UserControl
    {
        public Home()
        {
            InitializeComponent();
        }

        private Skymu.Skype4.Main Host => this.FindAncestorOfType<Skymu.Skype4.Main>();

        private void InitializeComponent()
        {
            AvaloniaXamlLoader.Load(this);
        }

    }
}
