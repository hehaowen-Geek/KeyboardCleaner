#if SAFE_TESTS
using System;

namespace KeyboardCleaner
{
    internal static class ExitShortcutTests
    {
        private const int Down = 0x100, Up = 0x101, SysDown = 0x104, SysUp = 0x105;
        private const int Ctrl = 0x11, LeftCtrl = 0xA2, RightCtrl = 0xA3;
        private const int Alt = 0x12, LeftAlt = 0xA4, RightAlt = 0xA5, Esc = 0x1B;

        private static void Expect(ExitShortcut keys, int message, int key, bool exit = false)
        {
            if (keys.Process(message, key) != exit)
                throw new Exception(string.Format("Shortcut mismatch for message {0:X}, key {1:X}", message, key));
        }

        internal static void Run()
        {
            foreach (int control in new[] { Ctrl, LeftCtrl, RightCtrl })
            foreach (int alt in new[] { Alt, LeftAlt, RightAlt })
            {
                var chord = new ExitShortcut();
                Expect(chord, Down, control);
                Expect(chord, Down, control);
                Expect(chord, SysDown, alt);
                Expect(chord, SysDown, 0x41);
                Expect(chord, SysDown, Esc, true);
                Expect(chord, Down, Esc);
                Expect(chord, SysUp, Esc);
                Expect(chord, Up, control);
                Expect(chord, SysDown, Esc);
            }

            var early = new ExitShortcut();
            Expect(early, Down, Esc);
            Expect(early, SysDown, Alt);
            Expect(early, SysDown, Ctrl);
            Expect(early, SysDown, Esc);
            Expect(early, 0x102, Esc); // WM_CHAR cannot reset a held Esc.
            Expect(early, Down, Esc);
            Expect(early, Up, Esc);
            Expect(early, Down, Esc, true);

            var both = new ExitShortcut();
            Expect(both, Down, LeftCtrl);
            Expect(both, Down, RightCtrl);
            Expect(both, SysDown, LeftAlt);
            Expect(both, SysDown, RightAlt);
            Expect(both, Up, LeftCtrl);
            Expect(both, SysUp, RightAlt);
            Expect(both, SysDown, Esc, true);
            Expect(both, SysUp, Esc);
            Expect(both, SysUp, LeftAlt);
            Expect(both, 0x200, Alt); // Unrelated messages cannot set modifiers.
            Expect(both, Down, Esc);
            Expect(new ExitShortcut(), Down, Esc);
            Console.WriteLine("PASS exit shortcut, modifier sides, release order and repeat protection");
        }
    }
}
#endif
