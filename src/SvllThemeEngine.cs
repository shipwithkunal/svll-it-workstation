using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace SVLL_IT_Workstation;

public enum ButtonTone
{
    M3Filled,
    M3Tonal,
    M3Outlined,
    M3SuccessTonal,
    M3DangerTonal,
    M3DangerFilled,

    // Semantic aliases mapped cleanly to Material 3 roles (zero rainbow clutter)
    PrimaryBlue = M3Filled,
    NeutralTinted = M3Tonal,
    EmeraldGreen = M3Tonal,
    OceanCyan = M3Tonal,
    Indigo = M3Tonal,
    VioletPurple = M3Tonal,
    TealSlate = M3Tonal,
    AmberGold = M3Tonal,
    RoseCrimson = M3DangerTonal
}

/// <summary>
/// Centralized Figma-grounded Fluent 2.0 Design System & WPF-UI 4.x Resource Orchestrator (v1.6.0).
/// Synchronizes Light & Dark tokens, ClearType Display typography, unclipped ComboBox/TextBox styling,
/// semantic multi-hue button styling, and virtualized DataGrid performance defaults across all windows.
/// </summary>
public static class SvllThemeEngine
{
    public const string DesignSystemName = "SVLL Design System v1.6.0 (Figma + WPF-UI Fluent 2.0)";

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    private const int DwmwaUseImmersiveDarkMode = 20;
    private const int DwmwaCaptionColor = 35;
    private const int DwmwaTextColor = 36;

    private static int ToDwmColorRef(Color c) => (c.B << 16) | (c.G << 8) | c.R;

    public static readonly FontFamily UiFontFamily = new("Segoe UI");
    private static int _windowTypographyHooked = 0;

    public sealed record ThemePaletteTokens(
        Color AccentPrimary,
        Color AccentCyan,
        Color AccentDanger,
        Color BgCanvas,
        Color BgSidebar,
        Color BgSurface,
        Color BgElevated,
        Color BorderSubtle,
        Color TextPrimary,
        Color TextMuted,
        Color TerminalSurface,
        Color SuccessBg,
        Color SuccessBorder,
        Color SuccessFg,
        Color WarningBg,
        Color WarningBorder,
        Color WarningFg,
        Color DangerBg,
        Color DangerBorder,
        Color DangerFg,
        Color InfoBg,
        Color InfoBorder,
        Color InfoFg);

    public static ThemePaletteTokens GetTokens(bool isDark)
    {
        if (isDark)
        {
            return new ThemePaletteTokens(
                AccentPrimary: Color.FromRgb(59, 130, 246),    // #3B82F6 Cobalt-500
                AccentCyan: Color.FromRgb(56, 189, 248),       // #38BDF8 Sky-400
                AccentDanger: Color.FromRgb(248, 113, 113),    // #F87171 Red-400
                BgCanvas: Color.FromRgb(11, 17, 32),           // #0B1120 Deep NOC Obsidian
                BgSidebar: Color.FromRgb(19, 28, 49),          // #131C31 Navy Slate
                BgSurface: Color.FromRgb(19, 28, 49),          // #131C31 Elevated Surface
                BgElevated: Color.FromRgb(27, 38, 59),         // #1B263B Card Inset / Hover
                BorderSubtle: Color.FromRgb(45, 62, 92),       // #2D3E5C Crisp Hairline
                TextPrimary: Color.FromRgb(248, 250, 252),     // #F8FAFC Slate-50
                TextMuted: Color.FromRgb(203, 213, 225),       // #CBD5E1 High-Visibility Slate-300
                TerminalSurface: Color.FromRgb(9, 14, 26),     // #090E1A Deep Terminal
                SuccessBg: Color.FromRgb(6, 78, 59),           // #064E3B
                SuccessBorder: Color.FromRgb(22, 163, 74),     // #16A34A
                SuccessFg: Color.FromRgb(74, 222, 128),        // #4ADE80
                WarningBg: Color.FromRgb(69, 26, 3),           // #451A03
                WarningBorder: Color.FromRgb(217, 119, 6),     // #D97706
                WarningFg: Color.FromRgb(251, 191, 36),        // #FBBF24
                DangerBg: Color.FromRgb(69, 10, 10),           // #450A0A
                DangerBorder: Color.FromRgb(220, 38, 38),      // #DC2626
                DangerFg: Color.FromRgb(248, 113, 113),        // #F87171
                InfoBg: Color.FromRgb(23, 37, 84),             // #172554
                InfoBorder: Color.FromRgb(59, 130, 246),       // #3B82F6
                InfoFg: Color.FromRgb(147, 197, 253));         // #93C5FD
        }

        return new ThemePaletteTokens(
            AccentPrimary: Color.FromRgb(29, 78, 216),         // #1D4ED8 SVLL Sapphire
            AccentCyan: Color.FromRgb(2, 132, 199),            // #0284C7 Telemetry Cyan
            AccentDanger: Color.FromRgb(220, 38, 38),          // #DC2626 Crimson-600
            BgCanvas: Color.FromRgb(243, 246, 250),            // #F3F6FA Architectural Blueprint Mist
            BgSidebar: Color.FromRgb(255, 255, 255),           // #FFFFFF Pure Rail
            BgSurface: Color.FromRgb(255, 255, 255),           // #FFFFFF Card Surface
            BgElevated: Color.FromRgb(248, 250, 252),          // #F8FAFC Elevated Strip
            BorderSubtle: Color.FromRgb(203, 213, 225),        // #CBD5E1 Slate-300 Crisp Border
            TextPrimary: Color.FromRgb(11, 18, 32),            // #0B1220 Deep Contrast Ink
            TextMuted: Color.FromRgb(71, 85, 105),             // #475569 High-Visibility Slate-600
            TerminalSurface: Color.FromRgb(15, 23, 42),        // #0F172A Console Slate-900
            SuccessBg: Color.FromRgb(220, 252, 231),           // #DCFCE7
            SuccessBorder: Color.FromRgb(134, 239, 172),       // #86EFAC
            SuccessFg: Color.FromRgb(21, 128, 61),             // #15803D
            WarningBg: Color.FromRgb(254, 243, 199),           // #FEF3C7
            WarningBorder: Color.FromRgb(253, 230, 138),       // #FDE68A
            WarningFg: Color.FromRgb(180, 83, 9),              // #B45309
            DangerBg: Color.FromRgb(254, 226, 226),            // #FEE2E2
            DangerBorder: Color.FromRgb(254, 202, 202),        // #FECACA
            DangerFg: Color.FromRgb(185, 28, 28),              // #B91C1C
            InfoBg: Color.FromRgb(239, 246, 255),              // #EFF6FF
            InfoBorder: Color.FromRgb(191, 219, 254),          // #BFDBFE
            InfoFg: Color.FromRgb(29, 78, 216));               // #1D4ED8
    }

    public static SolidColorBrush CreateFrozenBrush(Color color)
    {
        var b = new SolidColorBrush(color);
        if (b.CanFreeze) b.Freeze();
        return b;
    }

    public static void ConfigureWindowTypography(Window? window)
    {
        if (window == null) return;
        try
        {
            window.FontFamily = UiFontFamily;
            window.UseLayoutRounding = true;
            window.SnapsToDevicePixels = true;
            TextOptions.SetTextFormattingMode(window, TextFormattingMode.Display);
            TextOptions.SetTextRenderingMode(window, TextRenderingMode.ClearType);
            TextOptions.SetTextHintingMode(window, TextHintingMode.Fixed);
            if (window.WindowStyle != WindowStyle.None)
            {
                System.Windows.Shell.WindowChrome.SetWindowChrome(window, null);
            }
        }
        catch { }
    }

    private static int _inputPolishHooked;
    private static int _buttonContrastHooked;

    private static void EnsureGlobalWindowTypographyHook()
    {
        EnsureGlobalInputBoxPolishHook();
        EnsureGlobalButtonContrastHook();

        if (System.Threading.Interlocked.CompareExchange(ref _windowTypographyHooked, 1, 0) != 0)
            return;

        try
        {
            EventManager.RegisterClassHandler(
                typeof(Window),
                FrameworkElement.LoadedEvent,
                new RoutedEventHandler((sender, _) =>
                {
                    if (sender is Window w)
                    {
                        ConfigureWindowTypography(w);
                    }
                }));
        }
        catch { }
    }

    private static void EnsureGlobalButtonContrastHook()
    {
        if (System.Threading.Interlocked.CompareExchange(ref _buttonContrastHooked, 1, 0) != 0)
            return;

        try
        {
            EventManager.RegisterClassHandler(
                typeof(System.Windows.Controls.Primitives.ButtonBase),
                FrameworkElement.LoadedEvent,
                new RoutedEventHandler((sender, _) =>
                {
                    if (sender is System.Windows.Controls.Primitives.ButtonBase btn)
                    {
                        EnforceReadableButtonContrast(btn);
                    }
                }));
        }
        catch { }
    }

    private static void EnforceReadableButtonContrast(System.Windows.Controls.Primitives.ButtonBase btn)
    {
        try
        {
            if (btn.Background is not SolidColorBrush bgBrush) return;
            Color bg = bgBrush.Color;
            if (bg.A < 80) return;

            double bgLum = 0.2126 * bg.R + 0.7152 * bg.G + 0.0722 * bg.B;
            Color? fgColor = (btn.Foreground as SolidColorBrush)?.Color;
            double fgLum = fgColor.HasValue
                ? (0.2126 * fgColor.Value.R + 0.7152 * fgColor.Value.G + 0.0722 * fgColor.Value.B)
                : (bgLum > 175 ? 255.0 : 0.0);

            // Prevent unreadable light-on-light (e.g. white text on white/pale button)
            if (bgLum >= 175.0 && (!fgColor.HasValue || fgLum >= 155.0))
            {
                btn.Foreground = CreateFrozenBrush(Color.FromRgb(15, 23, 42));
            }
            // Prevent unreadable dark-on-dark
            else if (bgLum <= 105.0 && (!fgColor.HasValue || fgLum <= 130.0))
            {
                btn.Foreground = CreateFrozenBrush(Color.FromRgb(248, 250, 252));
            }

            if (btn is Wpf.Ui.Controls.Button uiBtn && bgLum >= 175.0)
            {
                uiBtn.MouseOverBackground = CreateFrozenBrush(Color.FromRgb(226, 232, 240));
                uiBtn.PressedBackground = CreateFrozenBrush(Color.FromRgb(203, 213, 225));
            }
        }
        catch { }
    }

    private static void EnsureGlobalInputBoxPolishHook()
    {
        if (System.Threading.Interlocked.CompareExchange(ref _inputPolishHooked, 1, 0) != 0)
            return;

        try
        {
            EventManager.RegisterClassHandler(
                typeof(TextBox),
                FrameworkElement.LoadedEvent,
                new RoutedEventHandler((sender, _) =>
                {
                    if (sender is Control ctrl)
                    {
                        NormalizeInputBoxLayout(ctrl);
                    }
                }));

            EventManager.RegisterClassHandler(
                typeof(PasswordBox),
                FrameworkElement.LoadedEvent,
                new RoutedEventHandler((sender, _) =>
                {
                    if (sender is Control ctrl)
                    {
                        NormalizeInputBoxLayout(ctrl);
                    }
                }));
        }
        catch { }
    }

    /// <summary>
    /// Prevents WPF-UI's large default vertical TextBox/PasswordBox padding from clipping text
    /// inside short single-line input boxes across every hub and dialog.
    /// </summary>
    internal static void NormalizeInputBoxLayout(Control? control)
    {
        if (control == null) return;

        try
        {
            control.SetValue(TextOptions.TextFormattingModeProperty, TextFormattingMode.Display);
            control.SetValue(TextOptions.TextRenderingModeProperty, TextRenderingMode.ClearType);

            if (control is TextBox tb)
            {
                if (tb.AcceptsReturn || tb.TextWrapping != TextWrapping.NoWrap)
                    return;

                bool isExplicitBorderless =
                    tb.ReadLocalValue(Control.BorderThicknessProperty) is Thickness bt &&
                    bt.Top <= 0 && bt.Bottom <= 0 && bt.Left <= 0 && bt.Right <= 0;

                tb.VerticalContentAlignment = VerticalAlignment.Center;

                if (isExplicitBorderless)
                {
                    if (tb.Padding.Top > 3 || tb.Padding.Bottom > 3)
                    {
                        tb.Padding = new Thickness(
                            tb.Padding.Left,
                            Math.Min(tb.Padding.Top, 3),
                            tb.Padding.Right,
                            Math.Min(tb.Padding.Bottom, 3));
                    }
                    return;
                }

                if (!double.IsNaN(tb.Height) && tb.Height < 36.0)
                    tb.Height = 36.0;
                if (tb.MinHeight < 36.0)
                    tb.MinHeight = 36.0;

                if (tb.Padding.Top > 5 || tb.Padding.Bottom > 5 || tb.Padding.Top < 2 || tb.Padding.Bottom < 2)
                {
                    tb.Padding = new Thickness(
                        Math.Clamp(tb.Padding.Left, 8, 12),
                        4,
                        Math.Clamp(tb.Padding.Right, 8, 12),
                        4);
                }
            }
            else if (control is PasswordBox pb)
            {
                pb.VerticalContentAlignment = VerticalAlignment.Center;
                if (!double.IsNaN(pb.Height) && pb.Height < 36.0)
                    pb.Height = 36.0;
                if (pb.MinHeight < 36.0)
                    pb.MinHeight = 36.0;

                if (pb.Padding.Top > 5 || pb.Padding.Bottom > 5 || pb.Padding.Top < 2 || pb.Padding.Bottom < 2)
                {
                    pb.Padding = new Thickness(
                        Math.Clamp(pb.Padding.Left, 8, 12),
                        4,
                        Math.Clamp(pb.Padding.Right, 8, 12),
                        4);
                }
            }
        }
        catch { }
    }

    public static void ApplyGlobalControlPolish(ResourceDictionary? targetResources, bool isDark)
    {
        if (targetResources == null) return;

        try
        {
            targetResources["ComboBoxPadding"] = new Thickness(10, 4, 28, 4);
            targetResources["ComboBoxItemPadding"] = new Thickness(10, 6, 10, 6);
            targetResources["ControlContentThemeFontSize"] = 12.5;

            // Preserve native Windows titlebar chrome & title text on standard Window subclasses
            var winStyle = new Style(typeof(Window));
            winStyle.Setters.Add(new Setter(Control.FontFamilyProperty, UiFontFamily));
            winStyle.Setters.Add(new Setter(TextOptions.TextFormattingModeProperty, TextFormattingMode.Display));
            winStyle.Setters.Add(new Setter(TextOptions.TextRenderingModeProperty, TextRenderingMode.ClearType));
            targetResources[typeof(Window)] = winStyle;

            // Ensure crisp Display ClearType rendering & zero clipped dropdown text across every panel & dialog
            Style? baseComboStyle = targetResources[typeof(ComboBox)] as Style;
            var comboStyle = new Style(typeof(ComboBox), baseComboStyle);
            comboStyle.Setters.Add(new Setter(Control.FontFamilyProperty, UiFontFamily));
            comboStyle.Setters.Add(new Setter(Control.FontSizeProperty, 12.5));
            comboStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(10, 4, 28, 4)));
            comboStyle.Setters.Add(new Setter(Control.VerticalContentAlignmentProperty, VerticalAlignment.Center));
            comboStyle.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Left));
            comboStyle.Setters.Add(new Setter(FrameworkElement.MinHeightProperty, 36.0));
            comboStyle.Setters.Add(new Setter(TextOptions.TextFormattingModeProperty, TextFormattingMode.Display));
            comboStyle.Setters.Add(new Setter(TextOptions.TextRenderingModeProperty, TextRenderingMode.ClearType));
            comboStyle.Setters.Add(new Setter(UIElement.SnapsToDevicePixelsProperty, true));
            comboStyle.Setters.Add(new Setter(FrameworkElement.UseLayoutRoundingProperty, true));
            targetResources[typeof(ComboBox)] = comboStyle;

            Style? baseComboItemStyle = targetResources[typeof(ComboBoxItem)] as Style;
            var comboItemStyle = new Style(typeof(ComboBoxItem), baseComboItemStyle);
            comboItemStyle.Setters.Add(new Setter(Control.FontFamilyProperty, UiFontFamily));
            comboItemStyle.Setters.Add(new Setter(Control.FontSizeProperty, 12.5));
            comboItemStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(10, 6, 10, 6)));
            comboItemStyle.Setters.Add(new Setter(Control.VerticalContentAlignmentProperty, VerticalAlignment.Center));
            comboItemStyle.Setters.Add(new Setter(FrameworkElement.MinHeightProperty, 32.0));
            comboItemStyle.Setters.Add(new Setter(TextOptions.TextFormattingModeProperty, TextFormattingMode.Display));
            targetResources[typeof(ComboBoxItem)] = comboItemStyle;

            Style? baseTextBoxStyle = targetResources[typeof(TextBox)] as Style;
            var textBoxStyle = new Style(typeof(TextBox), baseTextBoxStyle);
            textBoxStyle.Setters.Add(new Setter(Control.FontFamilyProperty, UiFontFamily));
            textBoxStyle.Setters.Add(new Setter(Control.VerticalContentAlignmentProperty, VerticalAlignment.Center));
            textBoxStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(10, 4, 10, 4)));
            textBoxStyle.Setters.Add(new Setter(TextOptions.TextFormattingModeProperty, TextFormattingMode.Display));
            textBoxStyle.Setters.Add(new Setter(TextOptions.TextRenderingModeProperty, TextRenderingMode.ClearType));
            targetResources[typeof(TextBox)] = textBoxStyle;

            Style? baseUiTextBoxStyle = targetResources[typeof(Wpf.Ui.Controls.TextBox)] as Style;
            var uiTextBoxStyle = new Style(typeof(Wpf.Ui.Controls.TextBox), baseUiTextBoxStyle);
            uiTextBoxStyle.Setters.Add(new Setter(Control.FontFamilyProperty, UiFontFamily));
            uiTextBoxStyle.Setters.Add(new Setter(Control.VerticalContentAlignmentProperty, VerticalAlignment.Center));
            uiTextBoxStyle.Setters.Add(new Setter(FrameworkElement.MinHeightProperty, 36.0));
            uiTextBoxStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(10, 4, 10, 4)));
            uiTextBoxStyle.Setters.Add(new Setter(TextOptions.TextFormattingModeProperty, TextFormattingMode.Display));
            uiTextBoxStyle.Setters.Add(new Setter(TextOptions.TextRenderingModeProperty, TextRenderingMode.ClearType));
            targetResources[typeof(Wpf.Ui.Controls.TextBox)] = uiTextBoxStyle;

            Style? basePasswordBoxStyle = targetResources[typeof(PasswordBox)] as Style;
            var passwordBoxStyle = new Style(typeof(PasswordBox), basePasswordBoxStyle);
            passwordBoxStyle.Setters.Add(new Setter(Control.FontFamilyProperty, UiFontFamily));
            passwordBoxStyle.Setters.Add(new Setter(Control.VerticalContentAlignmentProperty, VerticalAlignment.Center));
            passwordBoxStyle.Setters.Add(new Setter(FrameworkElement.MinHeightProperty, 36.0));
            passwordBoxStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(10, 4, 10, 4)));
            passwordBoxStyle.Setters.Add(new Setter(TextOptions.TextFormattingModeProperty, TextFormattingMode.Display));
            passwordBoxStyle.Setters.Add(new Setter(TextOptions.TextRenderingModeProperty, TextRenderingMode.ClearType));
            targetResources[typeof(PasswordBox)] = passwordBoxStyle;

            Style? baseGridStyle = targetResources[typeof(DataGrid)] as Style;
            var gridStyle = new Style(typeof(DataGrid), baseGridStyle);
            gridStyle.Setters.Add(new Setter(Control.FontFamilyProperty, UiFontFamily));
            gridStyle.Setters.Add(new Setter(VirtualizingPanel.IsVirtualizingProperty, true));
            gridStyle.Setters.Add(new Setter(VirtualizingPanel.VirtualizationModeProperty, VirtualizationMode.Recycling));
            gridStyle.Setters.Add(new Setter(DataGrid.EnableRowVirtualizationProperty, true));
            gridStyle.Setters.Add(new Setter(DataGrid.EnableColumnVirtualizationProperty, true));
            gridStyle.Setters.Add(new Setter(ScrollViewer.CanContentScrollProperty, true));
            gridStyle.Setters.Add(new Setter(TextOptions.TextFormattingModeProperty, TextFormattingMode.Display));
            targetResources[typeof(DataGrid)] = gridStyle;
        }
        catch { }
    }

    public static void ApplyButtonTone(
        Wpf.Ui.Controls.Button btn,
        Color bg,
        Color hover,
        Color pressed,
        Color fg,
        Color? border = null,
        double cornerRadius = 16.0)
    {
        if (btn == null) return;
        Color bCol = border ?? bg;
        btn.Appearance = Wpf.Ui.Controls.ControlAppearance.Primary;
        btn.Background = CreateFrozenBrush(bg);
        btn.MouseOverBackground = CreateFrozenBrush(hover);
        btn.PressedBackground = CreateFrozenBrush(pressed);
        btn.BorderBrush = CreateFrozenBrush(bCol);
        btn.MouseOverBorderBrush = CreateFrozenBrush(border.HasValue ? bCol : hover);
        btn.PressedBorderBrush = CreateFrozenBrush(pressed);
        btn.Foreground = CreateFrozenBrush(fg);
        btn.BorderThickness = new Thickness(1);
        btn.CornerRadius = new CornerRadius(cornerRadius);
    }

    public static void ApplySemanticButtonTint(Wpf.Ui.Controls.Button btn, ButtonTone tone, bool isDark)
    {
        switch (tone)
        {
            case ButtonTone.M3Filled:
                // Material 3 Filled Primary Button (Cobalt/Sapphire)
                if (isDark)
                {
                    ApplyButtonTone(btn,
                        Color.FromRgb(59, 130, 246), Color.FromRgb(37, 99, 235), Color.FromRgb(29, 78, 216),
                        Colors.White);
                }
                else
                {
                    ApplyButtonTone(btn,
                        Color.FromRgb(29, 78, 216), Color.FromRgb(30, 64, 175), Color.FromRgb(30, 58, 138),
                        Colors.White);
                }
                break;

            case ButtonTone.M3Tonal:
                // Material 3 Filled Tonal Button (Unified Sapphire Primary Container)
                if (isDark)
                {
                    ApplyButtonTone(btn,
                        Color.FromRgb(28, 45, 74), Color.FromRgb(37, 60, 99), Color.FromRgb(47, 75, 122),
                        Color.FromRgb(219, 234, 254), Color.FromRgb(54, 82, 128));
                }
                else
                {
                    ApplyButtonTone(btn,
                        Color.FromRgb(224, 236, 255), Color.FromRgb(207, 224, 252), Color.FromRgb(189, 213, 251),
                        Color.FromRgb(30, 58, 138), Color.FromRgb(191, 219, 254));
                }
                break;

            case ButtonTone.M3SuccessTonal:
                // Material 3 Active / Healthy Status Tonal Pill
                if (isDark)
                {
                    ApplyButtonTone(btn,
                        Color.FromRgb(6, 78, 59), Color.FromRgb(6, 95, 70), Color.FromRgb(4, 120, 87),
                        Color.FromRgb(167, 243, 208), Color.FromRgb(21, 128, 61));
                }
                else
                {
                    ApplyButtonTone(btn,
                        Color.FromRgb(220, 252, 231), Color.FromRgb(187, 247, 208), Color.FromRgb(134, 239, 172),
                        Color.FromRgb(22, 101, 52), Color.FromRgb(134, 239, 172));
                }
                break;

            case ButtonTone.M3DangerTonal:
                // Material 3 Restrained Tonal Error Pill (Remove / Reset)
                if (isDark)
                {
                    ApplyButtonTone(btn,
                        Color.FromRgb(69, 20, 24), Color.FromRgb(92, 26, 32), Color.FromRgb(127, 29, 29),
                        Color.FromRgb(254, 202, 202), Color.FromRgb(153, 27, 27));
                }
                else
                {
                    ApplyButtonTone(btn,
                        Color.FromRgb(254, 242, 242), Color.FromRgb(254, 226, 226), Color.FromRgb(254, 202, 202),
                        Color.FromRgb(153, 27, 27), Color.FromRgb(254, 202, 202));
                }
                break;

            case ButtonTone.M3DangerFilled:
                // Material 3 Filled Error CTA (Stop Monitor)
                ApplyButtonTone(btn,
                    Color.FromRgb(220, 38, 38), Color.FromRgb(185, 28, 28), Color.FromRgb(153, 27, 27),
                    Colors.White);
                break;

            case ButtonTone.M3Outlined:
            default:
                // Material 3 Outlined / Surface Button
                if (isDark)
                {
                    ApplyButtonTone(btn,
                        Color.FromRgb(19, 28, 49), Color.FromRgb(30, 41, 59), Color.FromRgb(42, 56, 79),
                        Color.FromRgb(241, 245, 249), Color.FromRgb(59, 77, 107));
                }
                else
                {
                    ApplyButtonTone(btn,
                        Color.FromRgb(255, 255, 255), Color.FromRgb(239, 246, 255), Color.FromRgb(226, 232, 240),
                        Color.FromRgb(15, 23, 42), Color.FromRgb(203, 213, 225));
                }
                break;
        }
    }

    public static void InitializeFluentResources(ResourceDictionary? targetResources, bool isDark)
    {
        if (targetResources == null) return;

        EnsureGlobalWindowTypographyHook();

        try
        {
            var merged = targetResources.MergedDictionaries;
            bool hasThemes = merged.OfType<Wpf.Ui.Markup.ThemesDictionary>().Any();
            bool hasControls = merged.OfType<Wpf.Ui.Markup.ControlsDictionary>().Any();

            if (!hasThemes)
            {
                merged.Add(new Wpf.Ui.Markup.ThemesDictionary
                {
                    Theme = isDark ? Wpf.Ui.Appearance.ApplicationTheme.Dark : Wpf.Ui.Appearance.ApplicationTheme.Light
                });
            }

            if (!hasControls)
            {
                merged.Add(new Wpf.Ui.Markup.ControlsDictionary());
            }

            ApplyGlobalControlPolish(targetResources, isDark);

            if (Application.Current != null && Application.Current.Dispatcher.CheckAccess())
            {
                ApplyFluentTheme(Application.Current, isDark);
            }
        }
        catch { }
    }

    public static void InitializeFluentResources(Application? app, bool isDark)
    {
        if (app == null || !app.Dispatcher.CheckAccess()) return;
        InitializeFluentResources(app.Resources, isDark);
    }

    public static void ApplyFluentTheme(Application? app, bool isDark, ResourceDictionary? windowResources = null)
    {
        try
        {
            var targetTheme = isDark ? Wpf.Ui.Appearance.ApplicationTheme.Dark : Wpf.Ui.Appearance.ApplicationTheme.Light;
            if (app != null && app.Dispatcher.CheckAccess())
            {
                var themesDict = app.Resources.MergedDictionaries.OfType<Wpf.Ui.Markup.ThemesDictionary>().FirstOrDefault();
                if (themesDict != null)
                {
                    themesDict.Theme = targetTheme;
                }
                ApplyGlobalControlPolish(app.Resources, isDark);
            }

            if (windowResources != null)
            {
                var winThemeDict = windowResources.MergedDictionaries.OfType<Wpf.Ui.Markup.ThemesDictionary>().FirstOrDefault();
                if (winThemeDict != null)
                {
                    winThemeDict.Theme = targetTheme;
                }
                ApplyGlobalControlPolish(windowResources, isDark);
            }

            if (Application.Current == null || Application.Current.Dispatcher.CheckAccess())
            {
                Wpf.Ui.Appearance.ApplicationThemeManager.Apply(
                    targetTheme,
                    Wpf.Ui.Controls.WindowBackdropType.None,
                    false);
            }
        }
        catch { }
    }

    public static void ApplyWindowTitleBarTheme(Window? window, bool isDark)
    {
        if (window == null) return;
        try
        {
            if (window.WindowStyle != WindowStyle.None)
            {
                System.Windows.Shell.WindowChrome.SetWindowChrome(window, null);
            }
            IntPtr hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero) return;
            int darkFlag = isDark ? 1 : 0;
            DwmSetWindowAttribute(hwnd, DwmwaUseImmersiveDarkMode, ref darkFlag, sizeof(int));

            // Explicitly set Windows 11 DWM caption bar background and crisp title text color so OS title never blanks out
            int captionRef = ToDwmColorRef(isDark ? Color.FromRgb(11, 17, 32) : Color.FromRgb(243, 246, 250));
            int textRef = ToDwmColorRef(isDark ? Color.FromRgb(248, 250, 252) : Color.FromRgb(11, 18, 32));
            DwmSetWindowAttribute(hwnd, DwmwaCaptionColor, ref captionRef, sizeof(int));
            DwmSetWindowAttribute(hwnd, DwmwaTextColor, ref textRef, sizeof(int));
        }
        catch { }
    }
}
