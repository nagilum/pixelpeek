using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;

namespace PixelPeek;

/// <summary>
/// Simple message box, used to show usage info and errors when the app isn't started from a terminal.
/// </summary>
public partial class MessageWindow : Window
{
    private static readonly FontFamily MonospaceFont = new("Cascadia Mono, Consolas, Menlo, DejaVu Sans Mono, monospace");

    private const double MessageFontSize = 13;

    private static readonly IBrush LinkBrush = new SolidColorBrush(Color.FromRgb(0x3B, 0x9E, 0xFF));

    private static readonly Cursor HandCursor = new(StandardCursorType.Hand);

    public MessageWindow(string title, string message)
    {
        this.Title = title;
        this.SizeToContent = SizeToContent.WidthAndHeight;
        this.CanResize = false;
        this.WindowStartupLocation = WindowStartupLocation.CenterScreen;

        var okButton = new Button
        {
            Content = "OK",
            IsDefault = true,
            IsCancel = true,
            MinWidth = 80,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right
        };

        okButton.Click += (_, _) => this.Close();

        this.Content = new StackPanel
        {
            Margin = new Thickness(20),
            Spacing = 16,
            Children =
            {
                CreateMessageTextBlock(message.TrimEnd()),
                okButton
            }
        };

        this.Opened += (_, _) => okButton.Focus(NavigationMethod.Tab);
    }

    /// <summary>
    /// Create a text block for the message, where any URLs are clickable links that open in the default browser.
    /// </summary>
    /// <remarks>
    /// The links are styled runs within the text itself rather than embedded HyperlinkButtons, so they line up
    /// with the rest of the text and can be selected along with it. Clicks are found by hit testing the text layout.
    /// </remarks>
    private SelectableTextBlock CreateMessageTextBlock(string message)
    {
        var textBlock = new SelectableTextBlock
        {
            FontFamily = MonospaceFont,
            FontSize = MessageFontSize,
            Inlines = []
        };

        var links = new List<(int Start, int End, Uri Uri)>();
        var position = 0;

        foreach (Match match in UrlRegex().Matches(message))
        {
            if (match.Index > position)
            {
                textBlock.Inlines.Add(new Run(message[position..match.Index]));
            }

            textBlock.Inlines.Add(new Run(match.Value)
            {
                Foreground = LinkBrush,
                TextDecorations = TextDecorations.Underline
            });

            position = match.Index + match.Length;
            links.Add((match.Index, position, new Uri(match.Value)));
        }

        if (position < message.Length)
        {
            textBlock.Inlines.Add(new Run(message[position..]));
        }

        if (links.Count is 0)
        {
            return textBlock;
        }

        Uri? GetLinkAt(Point point)
        {
            var hit = textBlock.TextLayout.HitTestPoint(point);

            if (!hit.IsInside)
            {
                return null;
            }

            foreach (var (linkStart, linkEnd, uri) in links)
            {
                if (hit.TextPosition >= linkStart && hit.TextPosition < linkEnd)
                {
                    return uri;
                }
            }

            return null;
        }

        var defaultCursor = textBlock.Cursor;

        textBlock.PointerMoved += (_, e) =>
            textBlock.Cursor = GetLinkAt(e.GetPosition(textBlock)) is null ? defaultCursor : HandCursor;

        // SelectableTextBlock handles the pointer events itself, so listen to handled events too.
        textBlock.AddHandler(
            PointerReleasedEvent,
            async (_, e) =>
            {
                // Don't open the link if the user was dragging to select text.
                if (e.InitialPressMouseButton is not MouseButton.Left ||
                    textBlock.SelectionStart != textBlock.SelectionEnd ||
                    GetLinkAt(e.GetPosition(textBlock)) is not { } uri)
                {
                    return;
                }

                await this.Launcher.LaunchUriAsync(uri);
            },
            RoutingStrategies.Bubble,
            handledEventsToo: true);

        return textBlock;
    }

    [GeneratedRegex(@"https?://\S+")]
    private static partial Regex UrlRegex();
}
