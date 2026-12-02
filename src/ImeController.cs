using System;
using System.Windows.Forms;

namespace Nikse.SubtitleEdit.PluginLogic
{
    /// <summary>
    /// 通过 IMM32 API 在同进程内直接读取并设置输入法中英文状态，
    /// 不发送任何模拟按键，不触碰剪贴板。
    /// </summary>
    internal static class ImeController
    {
        internal static bool TryGetChineseState(IntPtr hwnd, out bool isChinese)
        {
            isChinese = false;
            if (hwnd == IntPtr.Zero)
                return false;

            IntPtr hkl = NativeMethods.GetKeyboardLayout(0);
            if (!NativeMethods.ImmIsIME(hkl))
                return true;

            IntPtr himc = NativeMethods.ImmGetContext(hwnd);
            if (himc == IntPtr.Zero)
                return false;

            try
            {
                bool open = NativeMethods.ImmGetOpenStatus(himc);
                uint conv, sent;
                bool hasConv = NativeMethods.ImmGetConversionStatus(himc, out conv, out sent);
                isChinese = open && (!hasConv || (conv & NativeMethods.IME_CMODE_NATIVE) != 0);
                return true;
            }
            finally
            {
                NativeMethods.ImmReleaseContext(hwnd, himc);
            }
        }

        internal static bool ApplyChineseState(IntPtr hwnd, bool wantChinese, out bool changed, out string reason)
        {
            changed = false;
            reason = string.Empty;
            if (hwnd == IntPtr.Zero)
            {
                reason = "no-hwnd";
                return false;
            }

            IntPtr hkl = NativeMethods.GetKeyboardLayout(0);
            bool isIme = NativeMethods.ImmIsIME(hkl);

            if (wantChinese && !isIme)
            {
                if (!SwitchToChineseImeLayout())
                {
                    reason = "no-chinese-ime";
                    return false;
                }
                changed = true;
                isIme = true;
            }

            if (!wantChinese && !isIme)
            {
                reason = "already-english-layout";
                return true;
            }

            IntPtr himc = NativeMethods.ImmGetContext(hwnd);
            if (himc == IntPtr.Zero)
            {
                reason = "no-himc";
                return false;
            }

            try
            {
                // 用户正在拼音组词（候选框激活）时，绝不打断输入法状态
                if (NativeMethods.ImmGetCompositionString(himc, NativeMethods.GCS_COMPSTR, IntPtr.Zero, 0) > 0)
                {
                    reason = "composing";
                    return true;
                }

                bool open = NativeMethods.ImmGetOpenStatus(himc);
                uint conv, sent;
                bool hasConv = NativeMethods.ImmGetConversionStatus(himc, out conv, out sent);
                bool currentlyChinese = open && (!hasConv || (conv & NativeMethods.IME_CMODE_NATIVE) != 0);

                if (wantChinese)
                {
                    bool setOk = true;
                    if (!open)
                    {
                        if (NativeMethods.ImmSetOpenStatus(himc, true))
                            changed = true;
                        else
                            setOk = false;
                    }
                    if (hasConv && (conv & NativeMethods.IME_CMODE_NATIVE) == 0)
                    {
                        if (NativeMethods.ImmSetConversionStatus(himc, conv | NativeMethods.IME_CMODE_NATIVE, sent))
                            changed = true;
                        else
                            setOk = false;
                    }
                    reason = !setOk ? "imm-set-failed" : (changed ? "switched-to-zh" : "already-zh");
                    return setOk;
                }
                else
                {
                    if (currentlyChinese)
                    {
                        // 仅关闭 IME（保留 IME_CMODE_NATIVE 位），以便用户手动按 Shift 时能正常回到中文
                        if (!NativeMethods.ImmSetOpenStatus(himc, false))
                        {
                            reason = "imm-set-failed";
                            return false;
                        }
                        changed = true;
                        reason = "switched-to-en";
                    }
                    else
                    {
                        reason = "already-en";
                    }
                }

                return true;
            }
            finally
            {
                NativeMethods.ImmReleaseContext(hwnd, himc);
            }
        }

        private static bool SwitchToChineseImeLayout()
        {
            foreach (InputLanguage lang in InputLanguage.InstalledInputLanguages)
            {
                if (lang.Culture != null &&
                    lang.Culture.Name.StartsWith("zh", StringComparison.OrdinalIgnoreCase) &&
                    NativeMethods.ImmIsIME(lang.Handle))
                {
                    InputLanguage.CurrentInputLanguage = lang;
                    return true;
                }
            }
            return false;
        }
    }
}
