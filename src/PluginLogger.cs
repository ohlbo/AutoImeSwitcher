using System;
using System.IO;
using System.Text;

namespace Nikse.SubtitleEdit.PluginLogic
{
    internal static class PluginLogger
    {
        private const string LogFileName = "AutoImeSwitcher.log";
        private const int MaxLogBytes = 512 * 1024;

        private static readonly object LogLock = new object();
        private static long _lastThrottledTicks;

        internal static readonly string AppDataDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Subtitle Edit");

        internal static readonly bool DebugEnabled = File.Exists(Path.Combine(AppDataDir, "AutoImeSwitcher.debug"));
        internal static readonly string SelfTestMarker = Path.Combine(AppDataDir, "AutoImeSwitcher.selftest");

        internal static string LogPath
        {
            get
            {
                try { Directory.CreateDirectory(AppDataDir); } catch { }
                return Path.Combine(AppDataDir, LogFileName);
            }
        }

        internal static void Log(string message)
        {
            try
            {
                lock (LogLock)
                {
                    var fi = new FileInfo(LogPath);
                    if (fi.Exists && fi.Length > MaxLogBytes)
                        fi.Delete();
                    using (var sw = new StreamWriter(LogPath, true, Encoding.UTF8))
                    {
                        sw.WriteLine(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + "  " + message);
                    }
                }
            }
            catch { }
        }

        internal static void ThrottledLog(string message)
        {
            long now = DateTime.UtcNow.Ticks;
            if (now - _lastThrottledTicks < TimeSpan.TicksPerSecond)
                return;
            _lastThrottledTicks = now;
            Log(message);
        }
    }
}
