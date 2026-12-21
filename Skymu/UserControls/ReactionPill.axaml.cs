using Avalonia.Controls;
using Avalonia.Interactivity;
using Yggdrasil.Models;

namespace Skymu.Controls
{
    public partial class ReactionPill : UserControl
    {
        public ReactionPill()
        {
            InitializeComponent();
        }

        private async void Button_Click(object sender, RoutedEventArgs e)
        {
            if (DataContext is not MessageReaction reaction)
                return;
            Message message = null;
            Control current = this.Parent as Control;
            while (current != null)
            {
                if (current.DataContext is Message m)
                {
                    message = m;
                    break;
                }
                current = current.Parent as Control;
            }
            if (message == null || Universal.ActiveViewModel == null)
                return;
            await Universal.ActiveViewModel.ToggleReaction(message, reaction);
        }
    }
}
