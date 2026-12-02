using System;
using System.Windows.Forms;

namespace Nikse.SubtitleEdit.PluginLogic
{
    /// <summary>
    /// 监听 UI 线程消息：仅在字幕编辑框内鼠标左键抬起或方向键/Home/End 抬起、
    /// 且无任何文本选区时，读取光标右侧字符并同步输入法状态。
    /// </summary>
    internal sealed class CaretWatcher : IMessageFilter
    {
        private const int WM_KEYUP = 0x0101;
        private const int WM_LBUTTONUP = 0x0202;

        internal static volatile bool Enabled = true;

        public bool PreFilterMessage(ref Message m)
        {
            if (!Enabled)
                return false;

            try
            {
                string source = null;
                if (m.Msg == WM_LBUTTONUP)
                {
                    source = "mouse";
                }
                else if (m.Msg == WM_KEYUP && IsCaretMoveKey(m.WParam.ToInt32()))
                {
                    source = "key";
                }

                if (source == null)
                    return false;

                // 左键仍处于按下状态（拖拽中）时不介入
                if ((Control.MouseButtons & MouseButtons.Left) != 0)
                    return false;

                IntPtr hwnd = NativeMethods.GetFocus();
                if (hwnd == IntPtr.Zero || m.HWnd != hwnd)
                {
                    if (PluginLogger.DebugEnabled)
                        LogDebug(source, m.HWnd, hwnd, null);
                    return false;
                }

                TextBoxBase tb = Control.FromHandle(hwnd) as TextBoxBase;
                if (PluginLogger.DebugEnabled)
                    LogDebug(source, m.HWnd, hwnd, tb);

                if (tb != null)
                    Evaluate(tb, source);
            }
            catch (Exception ex)
            {
                PluginLogger.Log("filter error: " + ex.Message);
            }

            return false;
        }

        private static void LogDebug(string source, IntPtr msgHwnd, IntPtr focusHwnd, Control ctrl)
        {
            PluginLogger.Log("filter hit: " + source + " msgHwnd=" + msgHwnd + " focusHwnd=" + focusHwnd +
                " ctrl=" + (ctrl == null ? "null" : ctrl.GetType().Name) +
                " inEditor=" + (ctrl == null ? "?" : InsideSubtitleEditor(ctrl).ToString()));
        }

        private static bool IsCaretMoveKey(int vk)
        {
            switch (vk)
            {
                case 0x21: // VK_PRIOR (PageUp)
                case 0x22: // VK_NEXT (PageDown)
                case 0x23: // VK_END
                case 0x24: // VK_HOME
                case 0x25: // VK_LEFT
                case 0x26: // VK_UP
                case 0x27: // VK_RIGHT
                case 0x28: // VK_DOWN
                    return true;
                default:
                    return false;
            }
        }

        internal static void Evaluate(TextBoxBase tb, string source)
        {
            if (tb == null || tb.IsDisposed || !tb.IsHandleCreated)
                return;

            if (!InsideSubtitleEditor(tb))
                return;

            // 有选区时完全不干预（彻底规避框选/Shift+方向键选区破坏）
            if (tb.SelectionLength > 0)
                return;

            string text = tb.Text;
            if (string.IsNullOrEmpty(text))
                return;

            bool? wantChinese = TextClassifier.ResolveDesiredChinese(text, tb.SelectionStart);
            if (wantChinese == null)
                return;

            bool changed;
            string reason;
            bool ok = ImeController.ApplyChineseState(tb.Handle, wantChinese.Value, out changed, out reason);
            if (!ok)
                PluginLogger.ThrottledLog("apply failed via " + source + ": " + reason);
            else if (changed)
                PluginLogger.ThrottledLog("switch via " + source + " -> " + (wantChinese.Value ? "中文" : "英文"));
        }

        /// <summary>判断控件是否位于 Subtitle Edit 的主字幕/原文编辑区（SETextBox）内。</summary>
        internal static bool InsideSubtitleEditor(Control c)
        {
            if (c == null)
                return false;

            for (Control p = c.Parent; p != null; p = p.Parent)
            {
                if (p.GetType().Name == "SETextBox")
                    return true;
                if (p is Form)
                    return false;
            }
            return false;
        }
    }
}
