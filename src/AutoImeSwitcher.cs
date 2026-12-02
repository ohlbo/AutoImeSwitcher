using System;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace Nikse.SubtitleEdit.PluginLogic
{
    /// <summary>
    /// Subtitle Edit 4.x 插件接口。SE 在运行期按名称查找 "IPlugin"，
    /// 因此接口定义需随插件程序集一起编译。
    /// </summary>
    public interface IPlugin
    {
        string Name { get; }
        string Text { get; }
        decimal Version { get; }
        string Description { get; }
        string ActionType { get; }
        string Shortcut { get; }
        string DoAction(Form parentForm, string subtitle, double frameRate, string listViewLineSeparatorString,
            string subtitleFileName, string videoFileName, string rawText);
    }

    public class AutoImeSwitcher : IPlugin
    {
        private const string InstalledKey = "AutoImeSwitcher.Installed";

        public string Name { get { return "自动切换中英文输入法"; } }
        public string Text { get { return "根据光标处字符自动切换中英文（仅光标移动时）"; } }
        public decimal Version { get { return 1.1m; } }
        public string Description { get { return "在 SE 进程内读取光标右侧字符，通过 IMM32 自动切换中英文输入法；零模拟按键、零剪贴板触碰、不破坏选区。"; } }
        public string ActionType { get { return "Tool"; } }
        public string Shortcut { get { return string.Empty; } }

        public AutoImeSwitcher()
        {
            // SE 会加载插件 DLL 多次（元数据扫描、菜单构建、菜单点击），
            // 每次都可能在不同负载上下文产生独立静态字段，因此用 AppDomain 数据做进程级去重。
            if (AppDomain.CurrentDomain.GetData(InstalledKey) != null)
                return;

            AppDomain.CurrentDomain.SetData(InstalledKey, true);
            Application.Idle += InitOnce;
        }

        private static void InitOnce(object sender, EventArgs e)
        {
            Application.Idle -= InitOnce;
            try
            {
                Application.AddMessageFilter(new CaretWatcher());
                PluginLogger.Log("installed message filter on UI thread=" +
                    System.Threading.Thread.CurrentThread.ManagedThreadId +
                    " (pid=" + System.Diagnostics.Process.GetCurrentProcess().Id + ")");
            }
            catch (Exception ex)
            {
                PluginLogger.Log("install failed: " + ex);
            }

            DiagnoseOnce();
            if (File.Exists(PluginLogger.SelfTestMarker))
                RunSelfTest();
        }

        public string DoAction(Form parentForm, string subtitle, double frameRate, string listViewLineSeparatorString,
            string subtitleFileName, string videoFileName, string rawText)
        {
            bool installed = AppDomain.CurrentDomain.GetData(InstalledKey) != null;
            if (!installed)
            {
                MessageBox.Show("后台监听尚未安装。", Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return string.Empty;
            }

            string stateText = CaretWatcher.Enabled ? "运行中（已启用）" : "已暂停";
            string actionWord = CaretWatcher.Enabled ? "暂停" : "恢复";
            string msg =
                "当前状态：" + stateText + "\n\n" +
                "工作规则：\n" +
                "· 仅在鼠标点击或方向键/Home/End 移动光标后判定\n" +
                "· 光标右侧首字符为汉字 → 中文；为英文字母 → 英文\n" +
                "· 右侧为空格/标点/行尾时，检查紧邻左侧字符\n" +
                "· 存在选区或正在拼音组词时完全不干预\n\n" +
                "日志：" + PluginLogger.LogPath + "\n\n" +
                "是否立即" + actionWord + "自动切换？";

            DialogResult dr = MessageBox.Show(
                parentForm,
                msg,
                Name,
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Information,
                MessageBoxDefaultButton.Button2);

            if (dr == DialogResult.Yes)
            {
                CaretWatcher.Enabled = !CaretWatcher.Enabled;
                PluginLogger.Log("user toggled Enabled=" + CaretWatcher.Enabled);
            }

            return string.Empty;
        }

        private static TextBoxBase FindActiveEditorTextBox()
        {
            Form main = null;
            foreach (Form f in Application.OpenForms)
            {
                if (f.GetType().Name == "Main")
                {
                    main = f;
                    break;
                }
            }
            if (main == null)
                return null;

            FieldInfo fi = main.GetType().GetField("textBoxListViewText", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            object seTextBox = fi == null ? null : fi.GetValue(main);
            if (seTextBox == null)
                return null;

            MethodInfo getActive = seTextBox.GetType().GetMethod("GetActiveTextBox", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            return (getActive == null ? null : getActive.Invoke(seTextBox, null)) as TextBoxBase;
        }

        private static void DiagnoseOnce()
        {
            try
            {
                TextBoxBase tb = FindActiveEditorTextBox();
                if (tb == null)
                {
                    PluginLogger.Log("diagnose: active editor textbox not found");
                    return;
                }

                string text = tb.Text;
                int pos = tb.SelectionStart;
                string right = (text != null && pos >= 0 && pos < text.Length) ? text[pos].ToString() : "(eot)";
                bool? cls = TextClassifier.ResolveDesiredChinese(text, pos);
                bool imeChinese = false;
                bool gotIme = tb.IsHandleCreated && ImeController.TryGetChineseState(tb.Handle, out imeChinese);

                PluginLogger.Log("diagnose: active=" + tb.GetType().Name +
                    " textLen=" + (text == null ? -1 : text.Length) +
                    " caret=" + pos + " rightChar=" + right +
                    " wantChinese=" + (cls == null ? "null" : cls.Value.ToString()) +
                    " imeChinese=" + (gotIme ? imeChinese.ToString() : "unknown") +
                    " focused=" + tb.Focused);
            }
            catch (Exception ex)
            {
                PluginLogger.Log("diagnose error: " + ex);
            }
        }

        private static void RunSelfTest()
        {
            try
            {
                TextBoxBase tb = FindActiveEditorTextBox();
                if (tb == null || !tb.IsHandleCreated)
                {
                    PluginLogger.Log("selftest: no active textbox handle");
                    return;
                }

                bool initialChinese;
                ImeController.TryGetChineseState(tb.Handle, out initialChinese);

                bool? desired = TextClassifier.ResolveDesiredChinese(tb.Text, tb.SelectionStart);
                if (desired == null)
                {
                    PluginLogger.Log("selftest: skipped because desired state is null at caret=" + tb.SelectionStart);
                    return;
                }

                bool changed;
                string reason;
                // 先强制切到相反状态，再运行 Evaluate 验证是否能准确切回期望状态
                ImeController.ApplyChineseState(tb.Handle, !desired.Value, out changed, out reason);
                bool forcedState;
                ImeController.TryGetChineseState(tb.Handle, out forcedState);

                CaretWatcher.Evaluate(tb, "selftest");

                bool afterState;
                ImeController.TryGetChineseState(tb.Handle, out afterState);
                PluginLogger.Log("selftest: desired=" + desired.Value + " forced=" + forcedState +
                    " after=" + afterState + " passed=" + (afterState == desired.Value));

                // 恢复初始状态
                ImeController.ApplyChineseState(tb.Handle, initialChinese, out changed, out reason);
            }
            catch (Exception ex)
            {
                PluginLogger.Log("selftest error: " + ex);
            }
        }
    }
}
