using System.Collections.Concurrent;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Fretloom.Controls;

namespace Fretloom;

public static class Palette
{
    public const string Paper = "#F3EFE4";
    public const string PaperDeep = "#E9E2D2";
    public const string PaperSoft = "#F8F5EC";
    public const string Surface = "#FCF9F2";
    public const string SurfaceStrong = "#FFFDF8";
    public const string Ink = "#182B22";
    public const string InkSoft = "#2E4136";
    public const string Muted = "#69766C";
    public const string MutedLight = "#8A958B";
    public const string Line = "#DED7C7";
    public const string LineStrong = "#C8BFAB";
    public const string Forest = "#183B2D";
    public const string Forest2 = "#214A39";
    public const string Forest3 = "#2F5D49";
    public const string ForestSoft = "#DBE6DC";
    public const string Sage = "#DCE5D4";
    public const string SageDeep = "#6F8D76";
    public const string Amber = "#E8914A";
    public const string AmberDeep = "#C56D2F";
    public const string AmberSoft = "#F7E4CD";
    public const string AmberInk = "#8D4A1A";
    public const string Gold = "#E4BA6C";
    public const string Clay = "#C36A4F";
    public const string ClaySoft = "#F0D9CE";
    public const string ClayInk = "#7F3D2B";
    public const string Success = "#3C7858";
    public const string SuccessSoft = "#DCEBDD";
    public const string Danger = "#AD4A3B";
    public const string DangerSoft = "#F5DDD7";
    public const string Cream = "#F7F2E7";
    public const string White = "#FFFDF8";
    public const string Transparent = "#00000000";
    public const string InkWash = "#0D183B2D";
    public const string CreamWash = "#1AF7F2E7";
    public const string CreamWashStrong = "#2EF7F2E7";
    public const string OnDarkMuted = "#A7B4AA";
    public const string OnDarkFaint = "#7D9084";

    private static readonly ConcurrentDictionary<string, IBrush> Brushes = new();

    public static IBrush Brush(string? color)
    {
        var key = string.IsNullOrWhiteSpace(color) ? Ink : color;
        return Brushes.GetOrAdd(key, static value =>
        {
            if (value.StartsWith('#'))
            {
                return new SolidColorBrush(Color.Parse(value));
            }
            var hex = value switch
            {
                "paper" => Paper,
                "paperDeep" => PaperDeep,
                "paperSoft" => PaperSoft,
                "surface" => Surface,
                "surfaceStrong" => SurfaceStrong,
                "ink" => Ink,
                "inkSoft" => InkSoft,
                "muted" => Muted,
                "mutedLight" => MutedLight,
                "line" => Line,
                "lineStrong" => LineStrong,
                "forest" => Forest,
                "forest2" => Forest2,
                "forest3" => Forest3,
                "forestSoft" => ForestSoft,
                "sage" => Sage,
                "sageDeep" => SageDeep,
                "amber" => Amber,
                "amberDeep" => AmberDeep,
                "amberSoft" => AmberSoft,
                "amberInk" => AmberInk,
                "gold" => Gold,
                "clay" => Clay,
                "claySoft" => ClaySoft,
                "clayInk" => ClayInk,
                "success" => Success,
                "successSoft" => SuccessSoft,
                "danger" => Danger,
                "dangerSoft" => DangerSoft,
                "cream" => Cream,
                "white" => White,
                "transparent" => Transparent,
                "inkWash" => InkWash,
                "creamWash" => CreamWash,
                "creamWashStrong" => CreamWashStrong,
                "onDarkMuted" => OnDarkMuted,
                "onDarkFaint" => OnDarkFaint,
                _ => Ink,
            };
            return new SolidColorBrush(Color.Parse(hex));
        });
    }
}

public static class AppTheme
{
    // Linux builds embed Noto Sans SC / Noto Serif SC (subset, SIL OFL) so Chinese
    // text renders on any desktop without system CJK fonts; Windows and macOS keep
    // their platform fonts.
    private static readonly FontFamily EmbeddedSans = new("avares://Fretloom.Desktop/Assets/Fonts#Noto Sans SC");
    private static readonly FontFamily EmbeddedSerif = new("avares://Fretloom.Desktop/Assets/Fonts#Noto Serif SC");
    public static readonly FontFamily Sans = OperatingSystem.IsLinux()
        ? EmbeddedSans
        : new("Segoe UI, Microsoft YaHei UI, Noto Sans CJK SC, sans-serif");
    public static readonly FontFamily Display = OperatingSystem.IsLinux()
        ? EmbeddedSerif
        : new("Georgia, SimSun, Noto Serif CJK SC, serif");
    public static readonly FontFamily Mono = new("Cascadia Mono, Consolas, monospace");

    /// <summary>
    /// Georgia / Segoe UI fit comfortably in 1.08–1.2 em line boxes, while Noto SC's
    /// ascender + descender need about 1.45 em. On Linux (embedded Noto) tight line
    /// heights are widened so Chinese glyphs are never clipped; Windows/macOS keep
    /// the original editorial spacing.
    /// </summary>
    public static double FitLineHeight(double lineHeight, double fontSize)
    {
        var ratio = lineHeight <= 3 ? lineHeight : lineHeight / fontSize;
        // Noto's ascender + descender is about 1.45 em.
        if (OperatingSystem.IsLinux() && ratio < 1.45) ratio = 1.45;
        return ratio * fontSize;
    }
}

public static class Ui
{
    public static Thickness Pad(double all) => new(all);
    public static Thickness Pad(double horizontal, double vertical) => new(horizontal, vertical, horizontal, vertical);
    public static Thickness Pad(double left, double top, double right, double bottom) => new(left, top, right, bottom);

    public static TextBlock T(
        string text,
        double size = 13,
        string color = Palette.Ink,
        FontWeight? weight = null,
        bool display = false,
        bool wrap = true,
        double? lineHeight = null,
        double? maxWidth = null,
        double? letterSpacing = null,
        bool italic = false,
        TextAlignment alignment = TextAlignment.Left)
    {
        var block = new TextBlock
        {
            Text = text,
            FontSize = size,
            FontFamily = display ? AppTheme.Display : AppTheme.Sans,
            FontWeight = weight ?? (display ? FontWeight.Medium : FontWeight.Normal),
            FontStyle = italic ? FontStyle.Italic : FontStyle.Normal,
            Foreground = Palette.Brush(color),
            TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
            TextAlignment = alignment,
            VerticalAlignment = VerticalAlignment.Center,
        };
        // Most call sites pass a relative line-height multiplier (1.5, 1.75...); a few
        // custom-drawn layouts pass an absolute pixel value. Support both.
        if (lineHeight is { } lh) block.LineHeight = AppTheme.FitLineHeight(lh, size);
        if (maxWidth is { } mw)
        {
            block.MaxWidth = mw;
            // A max-width child of a StackPanel defaults to Stretch and gets centered;
            // keep body copy left-aligned unless the caller explicitly asked otherwise.
            block.HorizontalAlignment = alignment switch
            {
                TextAlignment.Center => HorizontalAlignment.Center,
                TextAlignment.Right => HorizontalAlignment.Right,
                _ => HorizontalAlignment.Left,
            };
        }
        if (letterSpacing is { } ls) block.LetterSpacing = ls;
        return block;
    }

    public static TextBlock Display(string text, double size, string color = Palette.Ink, bool italic = false, double? lineHeight = null, TextAlignment alignment = TextAlignment.Left)
        => T(text, size, color, FontWeight.Medium, display: true, lineHeight: lineHeight ?? size * 1.12, italic: italic, alignment: alignment);

    public static TextBlock Eyebrow(string text, string color = Palette.Muted, bool plain = false)
        => T(plain ? text : $"—  {text}", 10.5, color, FontWeight.Bold, wrap: false, letterSpacing: 1.1);

    public static TextBlock Muted(string text, double size = 12, bool wrap = true, double? lineHeight = null, string color = Palette.Muted)
        => T(text, size, color, FontWeight.Normal, wrap: wrap, lineHeight: lineHeight);

    public static Border Card(Control child, double padding = 20, double radius = 22, string background = Palette.Surface, string? border = Palette.Line, bool shadow = false)
    {
        var result = new Border
        {
            Background = Palette.Brush(background),
            BorderBrush = border is null ? null : Palette.Brush(border),
            BorderThickness = border is null ? new Thickness(0) : new Thickness(1),
            CornerRadius = new CornerRadius(radius),
            Padding = new Thickness(padding),
            Child = child,
        };
        if (shadow) result.BoxShadow = BoxShadows.Parse("0 8 24 0 #0A183B2D");
        return result;
    }

    public static StackPanel VStack(double spacing = 10, params Control[] children)
    {
        var panel = new StackPanel { Orientation = Orientation.Vertical, Spacing = spacing };
        foreach (var child in children) panel.Children.Add(child);
        return panel;
    }

    public static StackPanel HStack(double spacing = 10, params Control[] children)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = spacing, VerticalAlignment = VerticalAlignment.Center };
        foreach (var child in children) panel.Children.Add(child);
        return panel;
    }

    public static Control Spacer(bool horizontal = true)
    {
        return new Border { Width = horizontal ? 1 : 0, Height = horizontal ? 0 : 1, HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch };
    }

    public static Border Badge(string text, string variant = "default")
    {
        var (bg, fg, border) = variant switch
        {
            "amber" => (Palette.AmberSoft, Palette.AmberInk, Palette.Transparent),
            "sage" => (Palette.Sage, "#38533E", Palette.Transparent),
            "forest" => (Palette.Forest, Palette.Cream, Palette.Transparent),
            "clay" => (Palette.ClaySoft, Palette.ClayInk, Palette.Transparent),
            "outline" => (Palette.Transparent, Palette.InkSoft, Palette.LineStrong),
            "onDark" => (Palette.CreamWash, Palette.Cream, Palette.CreamWashStrong),
            "danger" => (Palette.DangerSoft, Palette.Danger, Palette.Transparent),
            _ => (Palette.PaperDeep, Palette.InkSoft, Palette.Transparent),
        };
        return new Border
        {
            Background = Palette.Brush(bg),
            BorderBrush = border == Palette.Transparent ? null : Palette.Brush(border),
            BorderThickness = border == Palette.Transparent ? new Thickness(0) : new Thickness(1),
            CornerRadius = new CornerRadius(99),
            Padding = new Thickness(9, 4),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Child = T(text, 10, fg, FontWeight.Bold, wrap: false),
        };
    }

    public static Border BadgeWithIcon(string text, string icon, string variant = "default")
    {
        var (bg, fg, border) = variant switch
        {
            "amber" => (Palette.AmberSoft, Palette.AmberInk, Palette.Transparent),
            "sage" => (Palette.Sage, "#38533E", Palette.Transparent),
            "onDark" => (Palette.CreamWash, Palette.Cream, Palette.CreamWashStrong),
            "outline" => (Palette.Transparent, Palette.InkSoft, Palette.LineStrong),
            _ => (Palette.PaperDeep, Palette.InkSoft, Palette.Transparent),
        };
        return new Border
        {
            Background = Palette.Brush(bg),
            BorderBrush = border == Palette.Transparent ? null : Palette.Brush(border),
            BorderThickness = border == Palette.Transparent ? new Thickness(0) : new Thickness(1),
            CornerRadius = new CornerRadius(99),
            Padding = new Thickness(8, 4),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Child = HStack(5, new IconControl(icon, 11, fg, icon is "play" or "pause"), T(text, 10, fg, FontWeight.Bold, wrap: false)),
        };
    }

    private static (string Bg, string Fg, string Border, string Hover) Variant(string variant) => variant switch
    {
        "primary" => (Palette.Forest, Palette.Cream, Palette.Transparent, Palette.Forest2),
        "amber" => (Palette.Amber, Palette.Forest, Palette.Transparent, "#F0A15D"),
        "secondary" => (Palette.SurfaceStrong, Palette.Ink, Palette.LineStrong, Palette.White),
        "ghost" => (Palette.Transparent, Palette.InkSoft, Palette.Transparent, Palette.InkWash),
        "danger" => (Palette.DangerSoft, Palette.Danger, "#33AD4A3B", "#F0CFC8"),
        "onDark" => (Palette.CreamWash, Palette.Cream, Palette.CreamWashStrong, Palette.CreamWashStrong),
        "darkGhost" => (Palette.Transparent, Palette.Cream, Palette.Transparent, Palette.CreamWash),
        _ => (Palette.Forest, Palette.Cream, Palette.Transparent, Palette.Forest2),
    };

    public static Button Btn(
        string label,
        string variant = "primary",
        string? icon = null,
        Action? onClick = null,
        bool small = false,
        bool large = false,
        bool block = false,
        bool disabled = false,
        string? automationId = null,
        bool italic = false)
    {
        var (bg, fg, border, hover) = Variant(variant);
        var button = new Button
        {
            Background = Palette.Brush(bg),
            Foreground = Palette.Brush(fg),
            BorderBrush = border == Palette.Transparent ? null : Palette.Brush(border),
            BorderThickness = border == Palette.Transparent ? new Thickness(0) : new Thickness(1),
            CornerRadius = new CornerRadius(99),
            Padding = new Thickness(small ? 12 : large ? 21 : 16, small ? 6 : large ? 12 : 9),
            MinHeight = small ? 34 : large ? 48 : 40,
            Cursor = new Cursor(StandardCursorType.Hand),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            IsEnabled = !disabled,
            Opacity = disabled ? 0.45 : 1,
            Focusable = true,
        };
        if (block) button.HorizontalAlignment = HorizontalAlignment.Stretch;
        var content = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 7,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        if (!string.IsNullOrEmpty(icon))
            content.Children.Add(new IconControl(icon, small ? 13 : large ? 16 : 14, fg, icon is "play" or "pause"));
        if (!string.IsNullOrEmpty(label))
            content.Children.Add(T(label, small ? 11 : large ? 13.5 : 12.5, fg, FontWeight.Bold, wrap: false, italic: italic));
        button.Content = content;
        if (onClick is not null) button.Click += (_, _) => onClick();
        if (!disabled)
        {
            button.PointerEntered += (_, _) => button.Background = Palette.Brush(hover);
            button.PointerExited += (_, _) => button.Background = Palette.Brush(bg);
        }
        if (automationId is not null) AutomationProperties.SetAutomationId(button, automationId);
        return button;
    }

    public static Button IconBtn(
        string icon,
        Action? onClick = null,
        string ariaLabel = "",
        string variant = "secondary",
        double size = 38,
        bool disabled = false,
        string? automationId = null,
        bool filled = false)
    {
        var (bg, fg, border, hover) = Variant(variant);
        var button = new Button
        {
            Width = size,
            Height = size,
            MinHeight = size,
            Padding = new Thickness(0),
            Background = Palette.Brush(bg),
            Foreground = Palette.Brush(fg),
            BorderBrush = border == Palette.Transparent ? null : Palette.Brush(border),
            BorderThickness = border == Palette.Transparent ? new Thickness(0) : new Thickness(1),
            CornerRadius = new CornerRadius(size / 2),
            Cursor = new Cursor(StandardCursorType.Hand),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            IsEnabled = !disabled,
            Opacity = disabled ? 0.45 : 1,
            Content = new IconControl(icon, size * 0.46, fg, filled || icon is "play" or "pause"),
            Focusable = true,
        };
        if (onClick is not null) button.Click += (_, _) => onClick();
        if (!string.IsNullOrEmpty(ariaLabel)) AutomationProperties.SetName(button, ariaLabel);
        if (automationId is not null) AutomationProperties.SetAutomationId(button, automationId);
        if (!disabled)
        {
            button.PointerEntered += (_, _) => button.Background = Palette.Brush(hover);
            button.PointerExited += (_, _) => button.Background = Palette.Brush(bg);
        }
        return button;
    }

    public static Border Divider(double marginTop = 0, double marginBottom = 0)
        => new() { Height = 1, Background = Palette.Brush(Palette.Line), Margin = new Thickness(0, marginTop, 0, marginBottom), HorizontalAlignment = HorizontalAlignment.Stretch };

    public static Control PageTitle(string eyebrow, string title, string subtitle, params Control[] actions)
    {
        return new PageHeaderControl(eyebrow, title, subtitle, actions);
    }

    public static Control SectionHeader(string eyebrow, string title, string? desc = null, Control? action = null)
    {
        var copy = VStack(3, Eyebrow(eyebrow), Display(title, 24, lineHeight: 1.22));
        if (!string.IsNullOrEmpty(desc)) copy.Children.Add(T(desc, 11.5, Palette.Muted, lineHeight: 1.6));
        if (action is null) return copy;
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 12 };
        Grid.SetColumn(copy, 0);
        Grid.SetColumn(action, 1);
        action.VerticalAlignment = VerticalAlignment.Bottom;
        grid.Children.Add(copy);
        grid.Children.Add(action);
        return grid;
    }
}
