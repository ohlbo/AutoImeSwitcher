using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Nikse.SubtitleEdit.PluginLogic;

namespace AutoImeSwitcherTests
{
    // 模拟 Subtitle Edit 的 SETextBox 容器结构，便于测试 InsideSubtitleEditor 与真实 IMM32 切换
    internal class SETextBox : Panel { }

    internal static class Program
    {
        private static int _passed;
        private static int _failed;

        [STAThread]
        private static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            RunClassifierTests();
            RunSelectionAndScopeTests();
            RunImeSwitchingAndClipboardTests();

            Console.WriteLine();
            Console.WriteLine("Tests finished: passed=" + _passed + ", failed=" + _failed);
            return _failed == 0 ? 0 : 1;
        }

        private static void AssertEqual<T>(T expected, T actual, string name)
        {
            if (object.Equals(expected, actual))
            {
                _passed++;
            }
            else
            {
                _failed++;
                Console.WriteLine("[FAIL] " + name + ": expected=" + expected + ", actual=" + actual);
            }
        }

        private static void AssertTrue(bool cond, string name)
        {
            AssertEqual(true, cond, name);
        }

        private static void RunClassifierTests()
        {
            AssertEqual((bool?)true, TextClassifier.ResolveDesiredChinese("你好世界", 0), "right char Chinese at 0");
            AssertEqual((bool?)true, TextClassifier.ResolveDesiredChinese("Hello你好", 5), "boundary before Chinese");
            AssertEqual((bool?)false, TextClassifier.ResolveDesiredChinese("你好Hello", 2), "boundary before English");
            AssertEqual((bool?)false, TextClassifier.ResolveDesiredChinese("Hello world", 0), "right char English at 0");
            AssertEqual((bool?)false, TextClassifier.ResolveDesiredChinese("Hello world", 6), "right char English after space");

            // 右侧为空格/标点/行尾时回退到左侧紧邻字符
            AssertEqual((bool?)false, TextClassifier.ResolveDesiredChinese("Hello world", 5), "space fallback left English");
            AssertEqual((bool?)true, TextClassifier.ResolveDesiredChinese("你好 世界", 2), "space fallback left Chinese");
            AssertEqual((bool?)true, TextClassifier.ResolveDesiredChinese("你好", 2), "eot fallback left Chinese");
            AssertEqual((bool?)false, TextClassifier.ResolveDesiredChinese("Hello", 5), "eot fallback left English");

            // 跨换行不回退到上一行
            AssertEqual((bool?)null, TextClassifier.ResolveDesiredChinese("Hello\r\n", 7), "empty new line does not inherit prev line");
            AssertEqual((bool?)false, TextClassifier.ResolveDesiredChinese("Hello\r\n你好", 5), "before CR falls back to left English");
            AssertEqual((bool?)true, TextClassifier.ResolveDesiredChinese("Hello\r\n你好", 7), "start of line 2 Chinese");

            // 数字与纯标点保持中性
            AssertEqual((bool?)null, TextClassifier.ResolveDesiredChinese("123", 0), "digits stay neutral");
            AssertEqual((bool?)true, TextClassifier.ResolveDesiredChinese("第10集", 1), "digit after Chinese falls back to Chinese");
            AssertEqual((bool?)true, TextClassifier.ResolveDesiredChinese("，", 0), "fullwidth comma is Chinese");
            AssertEqual((bool?)null, TextClassifier.ResolveDesiredChinese("...", 1), "ascii punctuation neutral");

            // CJK 扩展 B 代理对（如 𠀀 U+20000）
            string extB = "\uD840\uDC00abc";
            AssertEqual((bool?)true, TextClassifier.ResolveDesiredChinese(extB, 0), "surrogate pair CJK Ext-B");
            AssertEqual((bool?)false, TextClassifier.ResolveDesiredChinese(extB, 2), "English after surrogate pair");
        }

        private static void RunSelectionAndScopeTests()
        {
            var form = new Form { Width = 300, Height = 200, ShowInTaskbar = false };
            var seBox = new SETextBox { Dock = DockStyle.Top, Height = 80 };
            var innerTb = new TextBox { Multiline = true, Dock = DockStyle.Fill, Text = "Hello你好" };
            var outsideTb = new TextBox { Multiline = true, Dock = DockStyle.Bottom, Text = "Outside你好" };
            seBox.Controls.Add(innerTb);
            form.Controls.Add(outsideTb);
            form.Controls.Add(seBox);
            form.CreateControl();
            seBox.CreateControl();
            innerTb.CreateControl();
            outsideTb.CreateControl();

            // 确保非 SETextBox 内的控件不受影响
            AssertTrue(CaretWatcher.InsideSubtitleEditor(innerTb), "innerTb inside SETextBox");
            AssertTrue(!CaretWatcher.InsideSubtitleEditor(outsideTb), "outsideTb not inside SETextBox");

            // 存在选区时（框选/Shift+方向键）绝对不切换 IME
            bool changed;
            string reason;
            ImeController.ApplyChineseState(innerTb.Handle, true, out changed, out reason);
            bool beforeSel;
            ImeController.TryGetChineseState(innerTb.Handle, out beforeSel);

            innerTb.SelectionStart = 0; // 右侧是 'H'（英文）
            innerTb.SelectionLength = 4; // 框选了 "Hell"
            CaretWatcher.Evaluate(innerTb, "test-sel");
            bool afterSel;
            ImeController.TryGetChineseState(innerTb.Handle, out afterSel);
            AssertEqual(beforeSel, afterSel, "selection guard keeps IME state untouched");

            // 外部控件即使无选区也不应被 Evaluate 修改
            ImeController.ApplyChineseState(outsideTb.Handle, true, out changed, out reason);
            bool beforeOut;
            ImeController.TryGetChineseState(outsideTb.Handle, out beforeOut);
            outsideTb.SelectionStart = 0;
            outsideTb.SelectionLength = 0;
            CaretWatcher.Evaluate(outsideTb, "test-outside");
            bool afterOut;
            ImeController.TryGetChineseState(outsideTb.Handle, out afterOut);
            AssertEqual(beforeOut, afterOut, "outside textbox is never modified");

            form.Dispose();
        }

        private static void RunImeSwitchingAndClipboardTests()
        {
            // 检验剪贴板污染防护：记录一个特殊标记，切换多次后必须原封不动
            string marker = "AutoImeSwitcher_Clipboard_Canary_" + Guid.NewGuid().ToString("N");
            try
            {
                Clipboard.SetText(marker);
            }
            catch
            {
                marker = null;
            }

            var form = new Form { Width = 320, Height = 200, ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Left = -2000, Top = -2000 };
            var seBox = new SETextBox { Dock = DockStyle.Fill };
            var tb = new TextBox { Multiline = true, Dock = DockStyle.Top, Height = 80, Text = "Hello\r\n你好世界" };
            var rtb = new RichTextBox { Multiline = true, Dock = DockStyle.Fill, Text = "Hello\n你好世界" };
            seBox.Controls.Add(rtb);
            seBox.Controls.Add(tb);
            form.Controls.Add(seBox);
            form.Show();
            Application.DoEvents();

            foreach (TextBoxBase ctrl in new TextBoxBase[] { tb, rtb })
            {
                ctrl.Focus();
                Application.DoEvents();
                string tag = ctrl.GetType().Name;
                ctrl.SelectionLength = 0;

                // 强制先置为中文，然后光标放到英文 'H' 前
                bool changed;
                string reason;
                ImeController.ApplyChineseState(ctrl.Handle, true, out changed, out reason);
                ctrl.SelectionStart = 0;
                CaretWatcher.Evaluate(ctrl, "test-en");
                bool isZh1;
                AssertTrue(ImeController.TryGetChineseState(ctrl.Handle, out isZh1), tag + " TryGetChineseState 1");
                AssertEqual(false, isZh1, tag + " switched to English before 'H'");

                // 重复触发同一位置不应产生状态反转（规避状态切反）
                CaretWatcher.Evaluate(ctrl, "test-en-repeat");
                bool isZhRepeat;
                ImeController.TryGetChineseState(ctrl.Handle, out isZhRepeat);
                AssertEqual(false, isZhRepeat, tag + " repeated evaluate does not invert state");

                // 光标移动到中文 '你' 前
                int zhIndex = ctrl.Text.IndexOf('你');
                ctrl.SelectionStart = zhIndex;
                CaretWatcher.Evaluate(ctrl, "test-zh");
                bool isZh2;
                AssertTrue(ImeController.TryGetChineseState(ctrl.Handle, out isZh2), tag + " TryGetChineseState 2");
                AssertEqual(true, isZh2, tag + " switched to Chinese before '你'");

                // 重复触发也不反转
                CaretWatcher.Evaluate(ctrl, "test-zh-repeat");
                bool isZh2Repeat;
                ImeController.TryGetChineseState(ctrl.Handle, out isZh2Repeat);
                AssertEqual(true, isZh2Repeat, tag + " repeated evaluate on Chinese stays Chinese");
            }

            if (marker != null)
            {
                AssertEqual(marker, Clipboard.GetText(), "clipboard remains completely untouched");
            }

            form.Dispose();
        }
    }
}
