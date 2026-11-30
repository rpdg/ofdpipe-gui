using System;
using System.Threading;
using System.Windows.Forms;
using OfdPipe.Core;

namespace OfdPipe.Gui
{
    internal static class Program
    {
        // 静态字段持有 Mutex，防止 Application.Run 期间被 GC 提前回收。
        private static Mutex _appMutex;

        /// <summary>同步 STA 入口：探测 CLI → 单实例 → Application.Run。</summary>
        [STAThread]
        private static void Main()
        {
            // 单实例（H1/J10）
            bool createdNew;
            _appMutex = new Mutex(true, @"Local\OfdPipe.Gui.SingleInstance", out createdNew);
            if (!createdNew)
            {
                MessageBox.Show("OfdPipe.Gui 已在运行。", "OfdPipe.Gui",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            // 启动探测（N1）：仅同目录；都没有 → 点名两个文件名 + 退出
            var cli = OfdPipeLocator.TryDetect();
            if (cli == null)
            {
                MessageBox.Show(
                    "未找到 ofdpipe.exe、ofdpipe-mini.exe 或 ofdpipe-trial.exe。请将其中至少一个与 OfdPipe.Gui.exe 放在同一目录后重新启动。",
                    "OfdPipe.Gui",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                Environment.Exit(1);
                return;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm(cli));
        }
    }
}
