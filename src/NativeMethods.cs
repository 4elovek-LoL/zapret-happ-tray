using System;
using System.Drawing;
using System.Runtime.InteropServices;

namespace ZapretHappTray
{
    internal static class NativeMethods
    {
        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool DestroyIcon(IntPtr hIcon);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        public static void ApplyDarkTitleBar(IntPtr handle, Color captionColor)
        {
            if (handle == IntPtr.Zero)
            {
                return;
            }
            try
            {
                int enabled = 1;
                DwmSetWindowAttribute(handle, 20, ref enabled, sizeof(int));
                DwmSetWindowAttribute(handle, 19, ref enabled, sizeof(int));

                // Windows 11 allows matching the title bar to the app palette.
                int caption = ColorTranslator.ToWin32(captionColor);
                int textColor = ColorTranslator.ToWin32(Color.FromArgb(226, 232, 240));
                DwmSetWindowAttribute(handle, 35, ref caption, sizeof(int));
                DwmSetWindowAttribute(handle, 36, ref textColor, sizeof(int));
            }
            catch
            {
            }
        }
    }
}
