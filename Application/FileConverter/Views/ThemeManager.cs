// <copyright file="ThemeManager.cs" company="AAllard">License: http://www.gnu.org/licenses/gpl.html GPL version 3.</copyright>

namespace FileConverter.Views
{
    using System;
    using System.Runtime.InteropServices;
    using System.Windows;
    using System.Windows.Interop;
    using System.Windows.Media;

    using MaterialDesignThemes.Wpf;

    using Microsoft.Win32;

    public enum ApplicationTheme
    {
        /// <summary>
        /// Follow the theme of Windows.
        /// </summary>
        System,

        Light,

        Dark,
    }

    /// <summary>
    /// Applies the light or dark Material Design theme to the application and to the title bars of its windows.
    /// </summary>
    public static class ThemeManager
    {
        private const int DwmUseImmersiveDarkMode = 20;
        private const int DwmCaptionColor = 35;
        private const int DwmTextColor = 36;

        private static ApplicationTheme currentTheme;
        private static bool isDark;

        static ThemeManager()
        {
            SystemEvents.UserPreferenceChanged += (sender, args) =>
            {
                if (args.Category == UserPreferenceCategory.General && ThemeManager.currentTheme == ApplicationTheme.System)
                {
                    System.Windows.Application.Current?.Dispatcher.BeginInvoke((Action)(() => ThemeManager.Apply(ApplicationTheme.System)));
                }
            };
        }

        public static void Apply(ApplicationTheme theme)
        {
            ThemeManager.currentTheme = theme;
            ThemeManager.isDark = theme == ApplicationTheme.Dark || (theme == ApplicationTheme.System && Theme.GetSystemTheme() == BaseTheme.Dark);

            PaletteHelper paletteHelper = new PaletteHelper();
            Theme palette = paletteHelper.GetTheme();
            palette.SetBaseTheme(ThemeManager.isDark ? BaseTheme.Dark : BaseTheme.Light);
            palette.SetPrimaryColor(ThemeManager.isDark ? Color.FromRgb(0x4F, 0xB0, 0xF0) : Color.FromRgb(0x01, 0x71, 0xBB));
            palette.SetSecondaryColor(ThemeManager.isDark ? Color.FromRgb(0x4D, 0xB6, 0xAC) : Color.FromRgb(0x00, 0x89, 0x7B));
            paletteHelper.SetTheme(palette);

            ThemeManager.SetBrush("AppBackgroundBrush", 0xF6F8FC, 0x111417);
            ThemeManager.SetBrush("AppSurfaceBrush", 0xFFFFFF, 0x1B1F24);
            ThemeManager.SetBrush("AppSurfaceBorderBrush", 0xDDE3EA, 0x343A41);
            ThemeManager.SetBrush("AppSecondaryTextBrush", 0x5A6573, 0xA6B0BB);
            ThemeManager.SetBrush("StateWaitingBrush", 0x5F6B7A, 0xA6B0BB);
            ThemeManager.SetBrush("StateInProgressBrush", 0x0171BB, 0x4FB0F0);
            ThemeManager.SetBrush("StateDoneBrush", 0x1E7D45, 0x6CCB8F);
            ThemeManager.SetBrush("StateFailedBrush", 0xBA1A1A, 0xFFB4AB);

            foreach (Window window in System.Windows.Application.Current.Windows)
            {
                ThemeManager.ApplyToTitleBar(window);
            }
        }

        /// <summary>
        /// Give the colors of the theme to the title bar of a window. Windows 10 only supports the dark mode.
        /// </summary>
        /// <param name="window">The window.</param>
        public static void ApplyToTitleBar(Window window)
        {
            IntPtr handle = new WindowInteropHelper(window).EnsureHandle();
            ThemeManager.SetAttribute(handle, ThemeManager.DwmUseImmersiveDarkMode, ThemeManager.isDark ? 1 : 0);
            ThemeManager.SetAttribute(handle, ThemeManager.DwmCaptionColor, ThemeManager.isDark ? 0x171411 : 0xFCF8F6);
            ThemeManager.SetAttribute(handle, ThemeManager.DwmTextColor, ThemeManager.isDark ? 0xF0ECE8 : 0x201C1A);
        }

        private static void SetBrush(string key, int lightColor, int darkColor)
        {
            int color = ThemeManager.isDark ? darkColor : lightColor;
            SolidColorBrush brush = new SolidColorBrush(Color.FromRgb((byte)(color >> 16), (byte)(color >> 8), (byte)color));
            brush.Freeze();
            System.Windows.Application.Current.Resources[key] = brush;
        }

        private static void SetAttribute(IntPtr handle, int attribute, int value)
        {
            // The older versions of Windows ignore the attributes that they don't know.
            ThemeManager.DwmSetWindowAttribute(handle, attribute, ref value, sizeof(int));
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr handle, int attribute, ref int value, int size);
    }
}
