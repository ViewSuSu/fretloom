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
    // Architectural stone & crisp studio surfaces
    public const string Paper = "#F4F3EF";
    public const string PaperDeep = "#EAE8E2";
    public const string PaperSoft = "#FAF9F6";
    public const string SidebarBg = "#ECEAE4";
    public const string Surface = "#FFFFFF";
    public const string SurfaceStrong = "#FFFFFF";

    // Crisp neutral ink hierarchy
    public const string Ink = "#1A1917";
    public const string InkSoft = "#43413C";
    public const string Muted = "#6F6C65";
    public const string MutedLight = "#97938A";

    // Hairlines
    public const string Line = "#E4E1DA";
    public const string LineStrong = "#CFCCC3";

    // Hardware carbon (replaces cliché dark forest green)
    public const string Forest = "#1E1D1B";
    public const string Forest2 = "#2F2D2A";
    public const string Forest3 = "#44413C";
    public const string ForestSoft = "#ECEAE4";

    // Studio semantic & secondary tones
    public const string Sage = "#E6F1EA";
    public const string SageDeep = "#3B6E52";

    // Signature phosphor-bronze / copper instrument accent
    public const string Amber = "#C85A32";
    public const string AmberDeep = "#A94724";
    public const string AmberSoft = "#F9EBE5";
    public const string AmberInk = "#8D3B1D";
    public const string Gold = "#D89B48";

    public const string Clay = "#B54A3A";
    public const string ClaySoft = "#F7E9E6";
    public const string ClayInk = "#822F23";

    public const string Success = "#2C7A4B";
    public const string SuccessSoft = "#E6F4EC";
    public const string Danger = "#C13B2E";
    public const string DangerSoft = "#FCECEB";

    // High-contrast light & dark utility washes
    public const string Cream = "#FAFAF8";
    public const string White = "#FFFFFF";
    public const string Transparent = "#00000000";
    public const string InkWash = "#0C1A1917";
    public const string CreamWash = "#14FFFFFF";
    public const string CreamWashStrong = "#24FFFFFF";
    public const string OnDarkMuted = "#A8A49B";
    public const string OnDarkFaint = "#78746C";

    // Guitar luthiery & instrument canvas tokens
    public const string FretboardBg = "#24211E";
    public const string FretboardWell = "#1C1A18";
    public const string FretWire = "#5D5750";
    public const string BoneNut = "#E5DED1";
    public const string StringLight = "#BCB3A6";
    public const string StringWound = "#9B9082";
    public const string InlayDot = "#726B62";
    public const string StudioDark = "#1B1A18";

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
                "sidebarBg" => SidebarBg,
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
                "fretboardBg" => FretboardBg,
                "studioDark" => StudioDark,
                _ => Ink,
            };
            return new SolidColorBrush(Color.Parse(hex));
        });
    }
}

public static class AppTheme
{
    public static readonly FontFamily Sans = new("Segoe UI, Microsoft YaHei UI, PingFang SC, Noto Sans CJK SC, sans-serif");
    public static readonly FontFamily Display = new("Segoe UI, Microsoft YaHei UI, PingFang SC, Noto Sans CJK SC, sans-serif");
    public static readonly FontFamily Mono = new("Cascadia Mono, Consolas, JetBrains Mono, monospace");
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
            FontWeight = weight ?? (display ? FontWeight.SemiBold : FontWeight.Normal),
            FontStyle = italic ? FontStyle.Italic : FontStyle.Normal,
            Foreground = Palette.Brush(color),
            TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
            TextAlignment = alignment,
            VerticalAlignment = VerticalAlignment.Center,
        };
        if (lineHeight is { } lh) block.LineHeight = lh <= 3 ? lh * size : lh;
        if (maxWidth is { } mw)
        {
            block.MaxWidth = mw;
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

    public static TextBlock Mono(
        string text,
        double size = 12,
        string color = Palette.Ink,
        FontWeight? weight = null,
        bool wrap = false,
        double? lineHeight = null,
        TextAlignment alignment = TextAlignment.Left)
    {
        var block = new TextBlock
        {
            Text = text,
            FontSize = size,
            FontFamily = AppTheme.Mono,
            FontWeight = weight ?? FontWeight.SemiBold,
            Foreground = Palette.Brush(color),
            TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
            TextAlignment = alignment,
            VerticalAlignment = VerticalAlignment.Center,
        };
        if (lineHeight is { } lh) block.LineHeight = lh <= 3 ? lh * size : lh;
        return block;
    }

    public static TextBlock Display(string text, double size, string color = Palette.Ink, bool italic = false, double? lineHeight = null, TextAlignment alignment = TextAlignment.Left)
        => T(text, size, color, FontWeight.SemiBold, display: true, lineHeight: lineHeight ?? size * 1.18, italic: false, alignment: alignment);

    public static TextBlock Eyebrow(string text, string color = Palette.Muted, bool plain = false)
        => T(text, 10.5, color, FontWeight.SemiBold, wrap: false, letterSpacing: 0.3);

    public static TextBlock Muted(string text, double size = 12, bool wrap = true, double? lineHeight = null, string color = Palette.Muted)
        => T(text, size, color, FontWeight.Normal, wrap: wrap, lineHeight: lineHeight);

    public static Border Card(Control child, double padding = 18, double radius = 10, string background = Palette.Surface, string? border = Palette.Line, bool shadow = false)
    {
        var crispRadius = radius > 12 ? 10 : radius;
        var result = new Border
        {
            Background = Palette.Brush(background),
            BorderBrush = border is null ? null : Palette.Brush(border),
            BorderThickness = border is null ? new Thickness(0) : new Thickness(1),
            CornerRadius = new CornerRadius(crispRadius),
            Padding = new Thickness(padding),
            Child = child,
        };
        if (shadow) result.BoxShadow = BoxShadows.Parse("0 2 10 0 #0A1A1917");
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
            "sage" => (Palette.Sage, Palette.SageDeep, Palette.Transparent),
            "forest" => (Palette.Forest, Palette.Cream, Palette.Transparent),
            "clay" => (Palette.ClaySoft, Palette.ClayInk, Palette.Transparent),
            "outline" => (Palette.PaperSoft, Palette.InkSoft, Palette.Line),
            "onDark" => (Palette.CreamWash, Palette.Cream, Palette.CreamWashStrong),
            "danger" => (Palette.DangerSoft, Palette.Danger, Palette.Transparent),
            _ => (Palette.PaperDeep, Palette.InkSoft, Palette.Transparent),
        };
        return new Border
        {
            Background = Palette.Brush(bg),
            BorderBrush = border == Palette.Transparent ? null : Palette.Brush(border),
            BorderThickness = border == Palette.Transparent ? new Thickness(0) : new Thickness(1),
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(7, 3),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Child = T(text, 10.5, fg, FontWeight.SemiBold, wrap: false),
        };
    }

    public static Border BadgeWithIcon(string text, string icon, string variant = "default")
    {
        var (bg, fg, border) = variant switch
        {
            "amber" => (Palette.AmberSoft, Palette.AmberInk, Palette.Transparent),
            "sage" => (Palette.Sage, Palette.SageDeep, Palette.Transparent),
            "onDark" => (Palette.CreamWash, Palette.Cream, Palette.CreamWashStrong),
            "outline" => (Palette.PaperSoft, Palette.InkSoft, Palette.Line),
            _ => (Palette.PaperDeep, Palette.InkSoft, Palette.Transparent),
        };
        return new Border
        {
            Background = Palette.Brush(bg),
            BorderBrush = border == Palette.Transparent ? null : Palette.Brush(border),
            BorderThickness = border == Palette.Transparent ? new Thickness(0) : new Thickness(1),
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(7, 3),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Child = HStack(5, new IconControl(icon, 11, fg, icon is "play" or "pause"), T(text, 10.5, fg, FontWeight.SemiBold, wrap: false)),
        };
    }

    private static (string Bg, string Fg, string Border, string Hover) Variant(string variant) => variant switch
    {
        "primary" => (Palette.Forest, Palette.Cream, Palette.Transparent, Palette.Forest2),
        "amber" => (Palette.Amber, Palette.White, Palette.Transparent, Palette.AmberDeep),
        "secondary" => (Palette.Surface, Palette.Ink, Palette.LineStrong, Palette.PaperSoft),
        "ghost" => (Palette.Transparent, Palette.InkSoft, Palette.Transparent, Palette.InkWash),
        "danger" => (Palette.DangerSoft, Palette.Danger, "#33C13B2E", "#F6DCD9"),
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
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(small ? 11 : large ? 18 : 14, small ? 5 : large ? 10 : 7),
            MinHeight = small ? 30 : large ? 42 : 36,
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
            Spacing = 6,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        if (!string.IsNullOrEmpty(icon))
            content.Children.Add(new IconControl(icon, small ? 12.5 : large ? 15 : 13.5, fg, icon is "play" or "pause"));
        if (!string.IsNullOrEmpty(label))
            content.Children.Add(T(label, small ? 11.5 : large ? 13 : 12.5, fg, FontWeight.SemiBold, wrap: false, italic: italic));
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
        double size = 34,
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
            CornerRadius = new CornerRadius(7),
            Cursor = new Cursor(StandardCursorType.Hand),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            IsEnabled = !disabled,
            Opacity = disabled ? 0.45 : 1,
            Content = new IconControl(icon, size * 0.45, fg, filled || icon is "play" or "pause"),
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
        var copy = VStack(3, T(title, 15.5, Palette.Ink, FontWeight.SemiBold, lineHeight: 1.3));
        if (!string.IsNullOrEmpty(desc)) copy.Children.Add(T(desc, 12, Palette.Muted, lineHeight: 1.55));
        if (action is null) return copy;
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 12 };
        Grid.SetColumn(copy, 0);
        Grid.SetColumn(action, 1);
        action.VerticalAlignment = VerticalAlignment.Center;
        grid.Children.Add(copy);
        grid.Children.Add(action);
        return grid;
    }
}
