using System;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace KeyboardCleaner
{
    internal sealed class WindowsKeyboard : IKeyboardSource
    {
        private const int WH_KEYBOARD_LL = 13;
        private const int UOI_IO = 6;
        private const uint QS_ALLINPUT = 0x04FF, MWMO_INPUTAVAILABLE = 4, PM_REMOVE = 1;
        private const uint WM_QUIT = 0x0012;
        private IntPtr hook;
        private HookCallback callback = null;

        [DllImport("kernel32.dll")]
        internal static extern long GetTickCount64();

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();

        [DllImport("user32.dll")]
        private static extern IntPtr GetThreadDesktop(uint threadId);

        [DllImport("user32.dll", ExactSpelling = true)]
        private static extern bool GetUserObjectInformationW(IntPtr desktop, int index,
            out int value, uint size, out uint needed);

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int key);

        private delegate IntPtr HookCallback(int code, IntPtr message, IntPtr data);

#if !SAFE_TESTS
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr GetModuleHandle(string name);

        [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern IntPtr SetWindowsHookExW(int type, HookCallback proc, IntPtr module, uint threadId);

        [DllImport("user32.dll")]
        private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr message, IntPtr data);
#endif

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnhookWindowsHookEx(IntPtr handle);

        [StructLayout(LayoutKind.Sequential)]
        private struct Message
        {
            internal IntPtr Window;
            internal uint Id;
            internal IntPtr WParam, LParam;
            internal uint Time;
            internal int X, Y;
            internal uint Private;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint MsgWaitForMultipleObjectsEx(uint count, IntPtr handles,
            uint milliseconds, uint wakeMask, uint flags);

        [DllImport("user32.dll", ExactSpelling = true)]
        private static extern bool PeekMessageW(out Message message, IntPtr window, uint min, uint max, uint remove);

        [DllImport("user32.dll", ExactSpelling = true)]
        private static extern IntPtr DispatchMessageW(ref Message message);

        public bool IsInputDesktop()
        {
            IntPtr desktop = GetThreadDesktop(GetCurrentThreadId());
            int active;
            uint needed;
            return desktop != IntPtr.Zero &&
                GetUserObjectInformationW(desktop, UOI_IO, out active, sizeof(int), out needed) && active != 0;
        }

        public bool HasHeldKey()
        {
            // Preflight only. Do not swallow key-up for keys already held.
            // The mouse button codes are below VK_BACK (0x08).
            for (int vk = 0x08; vk <= 0xFE; ++vk)
                if (GetAsyncKeyState(vk) < 0) return true;
            return false;
        }

        internal static bool FilterEvent(KeyboardFilter filter, int code, IntPtr message, IntPtr data)
        {
            if (code != 0) return false;
            // vkCode is the first DWORD of KBDLLHOOKSTRUCT. No text conversion.
            int key = -1;
            try { if (data != IntPtr.Zero) key = Marshal.ReadInt32(data); }
            catch (Exception) { /* The session will fail open on a missing key. */ }
            return filter(code, unchecked((int)message.ToInt64()), key);
        }

        public void Install(KeyboardFilter shouldBlock)
        {
#if SAFE_TESTS
            throw new InvalidOperationException("The test build cannot install a keyboard hook.");
#else
            callback = delegate(int code, IntPtr message, IntPtr data)
            {
                if (FilterEvent(shouldBlock, code, message, data)) return new IntPtr(1);
                return CallNextHookEx(IntPtr.Zero, code, message, data);
            };
            IntPtr module = GetModuleHandle(null);
            if (module == IntPtr.Zero) throw new Win32Exception();
            hook = SetWindowsHookExW(WH_KEYBOARD_LL, callback, module, 0);
            if (hook == IntPtr.Zero) throw new Win32Exception();
#endif
        }

        // PeekMessage services synchronous low-level hook calls on this thread.
        // Bound each wait, and recheck the deadline even under a stream of posts.
        public void PumpOnce()
        {
            uint result = MsgWaitForMultipleObjectsEx(0, IntPtr.Zero, 50, QS_ALLINPUT, MWMO_INPUTAVAILABLE);
            if (result == uint.MaxValue) throw new Win32Exception();
            Message message;
            if (PeekMessageW(out message, IntPtr.Zero, 0, 0, PM_REMOVE))
            {
                if (message.Id == WM_QUIT) throw new InvalidOperationException("Hook thread is exiting.");
                DispatchMessageW(ref message);
            }
        }

        public void Dispose()
        {
            if (hook == IntPtr.Zero) return;
            IntPtr handle = hook;
            hook = IntPtr.Zero;
            bool removed = UnhookWindowsHookEx(handle);
            GC.KeepAlive(callback);
            if (!removed) throw new Win32Exception();
        }
    }
}
