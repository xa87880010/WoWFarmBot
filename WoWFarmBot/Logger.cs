using System;
using System.Windows.Forms;

namespace WoWFarmBot
{
    public static class Logger
    {
        private static RichTextBox richTextBoxLog;
        private static string oldstring = "";

        /// <summary>
        /// 初始化日志记录器，设置要使用的ListBox控件
        /// </summary>
        /// <param name="listBox">用于显示日志的ListBox控件</param>
        public static void Initialize(RichTextBox tlog)
        {
            richTextBoxLog = tlog;
        }

        /// <summary>
        /// 向日志列表添加信息
        /// </summary>
        /// <param name="msg">要添加的日志消息</param>
        public static void AddLog(string msg)
        {
            if (richTextBoxLog == null)
            {
                return;
            }

            if (oldstring != msg)
            {
                if (richTextBoxLog.InvokeRequired)
                {
                    // 跨线程调用时，传递消息并执行完整的添加和滚动操作
                    richTextBoxLog.Invoke(new Action<string>(delegate (string m)
                    {
                        richTextBoxLog.AppendText($"[{DateTime.Now.ToString("HH:mm:ss")}] {m}\n");
                        richTextBoxLog.ScrollToCaret();
                        oldstring = m;
                    }), msg);
                }
                else
                {
                    // 非跨线程调用时的正常处理
                    richTextBoxLog.AppendText($"[{DateTime.Now.ToString("HH:mm:ss")}] {msg}\n");
                    richTextBoxLog.ScrollToCaret();
                    oldstring = msg;
                }
            }
        }
    }
}
