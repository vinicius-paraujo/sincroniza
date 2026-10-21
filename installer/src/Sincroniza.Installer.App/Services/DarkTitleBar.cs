using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Sincroniza.Installer.App.Services
{
    public static class DarkTitleBar
    {
        private const int ImmersiveDarkMode = 20;

        // Builds before Windows 10 20H1 used attribute 19 for the same setting.
        private const int ImmersiveDarkModeLegacy = 19;

        public static void Apply(Window window)
        {
            var handle = new WindowInteropHelper(window).Handle;
            var enabled = 1;
            if (DwmSetWindowAttribute(handle, ImmersiveDarkMode, ref enabled, sizeof(int)) != 0)
            {
                DwmSetWindowAttribute(handle, ImmersiveDarkModeLegacy, ref enabled, sizeof(int));
            }
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
    }
}
