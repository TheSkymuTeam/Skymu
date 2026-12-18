using System;

namespace Skymu.Theming
{
    public interface ISplitShellWindow
    {
        Action JoinAction { get; set; }
        bool JoinEnabled { get; set; }
    }
}
