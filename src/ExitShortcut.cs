namespace KeyboardCleaner
{
    // Owned by one cleaning session and called only on its hook thread.
    internal sealed class ExitShortcut
    {
        private const int Generic = 1, Left = 2, Right = 4;
        private int control, alt;
        private bool escapeDown;

        internal bool Process(int message, int virtualKey)
        {
            bool down = message == 0x100 || message == 0x104; // WM_KEYDOWN, WM_SYSKEYDOWN
            if (!down && message != 0x101 && message != 0x105) return false;

            switch (virtualKey)
            {
                case 0x11: Set(ref control, Generic, down); break; // VK_CONTROL
                case 0xA2: Set(ref control, Left, down); break;
                case 0xA3: Set(ref control, Right, down); break;
                case 0x12: Set(ref alt, Generic, down); break; // VK_MENU
                case 0xA4: Set(ref alt, Left, down); break;
                case 0xA5: Set(ref alt, Right, down); break;
                case 0x1B: // VK_ESCAPE must be newly pressed after both modifiers.
                    bool firstPress = down && !escapeDown;
                    escapeDown = down;
                    return firstPress && control != 0 && alt != 0;
            }
            return false;
        }

        private static void Set(ref int held, int bit, bool down)
        {
            held = down ? held | bit : held & ~bit;
        }
    }
}
