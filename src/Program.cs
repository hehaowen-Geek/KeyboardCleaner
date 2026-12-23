using System;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("键盘清洁助手")]
[assembly: AssemblyProduct("KeyboardCleaner")]
[assembly: AssemblyVersion("1.0.0.0")]

namespace KeyboardCleaner
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            bool first;
            using (var instance = new Mutex(false, @"Local\Skydive.KeyboardCleaner.1", out first))
            {
                if (!first)
                {
                    MessageBox.Show("键盘清洁助手已在运行。请从任务栏打开已有窗口。", "键盘清洁助手");
                    return;
                }

                try
                {
                    using (var form = new MainForm(WindowsKeyboard.GetTickCount64, () => new WindowsKeyboard()))
                    {
                        Application.ThreadException += delegate
                        {
                            form.ReleaseKeyboard();
                            Application.ExitThread();
                        };
                        AppDomain.CurrentDomain.UnhandledException += delegate { form.ReleaseKeyboard(); };
                        Application.Run(form);
                    }
                }
                catch (Exception)
                {
                    MessageBox.Show("程序异常，清洁模式已结束。请重新打开工具。", "键盘清洁助手",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }
    }
}
