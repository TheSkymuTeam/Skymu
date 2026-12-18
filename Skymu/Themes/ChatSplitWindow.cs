using Avalonia.Controls;
using System;

namespace Skymu.Theming
{
    public class ChatSplitWindow : Window, ISplitShellWindow
    {
        public Action JoinAction { get; set; }
        public bool JoinEnabled { get; set; } = true;
    }
}
