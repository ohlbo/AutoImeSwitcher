using System;

namespace Nikse.SubtitleEdit.PluginLogic
{
    /// <summary>
    /// 字符与光标位置语种判定：优先读取光标右侧第一个字符，
    /// 仅在右侧为空白/标点/行尾时回退到左侧紧邻字符（不跨换行）。
    /// </summary>
    internal static class TextClassifier
    {
        /// <summary>
        /// 判断文本指定索引处的字符语种：true=中文，false=英文，null=中性（空白/数字/通用标点）。
        /// </summary>
        internal static bool? ClassifyAt(string text, int index)
        {
            if (string.IsNullOrEmpty(text) || index < 0 || index >= text.Length)
                return null;

            char c = text[index];
            if (char.IsHighSurrogate(c) && index + 1 < text.Length && char.IsLowSurrogate(text[index + 1]))
            {
                int cp = char.ConvertToUtf32(c, text[index + 1]);
                return ClassifyCodePoint(cp);
            }

            if (char.IsLowSurrogate(c) && index - 1 >= 0 && char.IsHighSurrogate(text[index - 1]))
            {
                int cp = char.ConvertToUtf32(text[index - 1], c);
                return ClassifyCodePoint(cp);
            }

            return ClassifyChar(c);
        }

        internal static bool? ClassifyChar(char c)
        {
            if (c == '\r' || c == '\n' || c == '\t' || c == ' ' || c == '\u3000')
                return null;

            // 中文汉字与中文全角标点
            if ((c >= 0x4E00 && c <= 0x9FFF) ||   // CJK 统一表意文字
                (c >= 0x3400 && c <= 0x4DBF) ||   // CJK 扩展 A
                (c >= 0xF900 && c <= 0xFAFF) ||   // CJK 兼容表意文字
                (c >= 0x3001 && c <= 0x303F) ||   // 中文标点（不含 U+3000 空格）
                (c >= 0xFF01 && c <= 0xFF60))     // 全角 ASCII 与全角标点
                return true;

            // 英文字母
            if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z'))
                return false;

            // 数字与半角/通用标点保持中性，避免打断中文里的数字或标点输入
            return null;
        }

        private static bool? ClassifyCodePoint(int cp)
        {
            // CJK 扩展 B ~ F 及兼容扩展
            if ((cp >= 0x20000 && cp <= 0x2EE5F) || (cp >= 0x2F800 && cp <= 0x2FA1F))
                return true;
            return null;
        }

        /// <summary>
        /// 根据光标位置解析期望输入法状态：true=中文，false=英文，null=不切换。
        /// </summary>
        internal static bool? ResolveDesiredChinese(string text, int caretPos)
        {
            if (string.IsNullOrEmpty(text) || caretPos < 0)
                return null;

            bool? wantChinese = null;
            if (caretPos < text.Length)
                wantChinese = ClassifyAt(text, caretPos);

            if (wantChinese == null && caretPos > 0 && caretPos - 1 < text.Length)
                wantChinese = ClassifyAt(text, caretPos - 1);

            return wantChinese;
        }
    }
}
