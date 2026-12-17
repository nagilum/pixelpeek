using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace PixelPeek;

/// <summary>
/// A piece of a message: plain text when <see cref="Link"/> is null, otherwise a link showing <see cref="Text"/>.
/// </summary>
internal sealed partial record MessageSegment(string Text, Uri? Link)
{
    /// <summary>
    /// Split the message into plain text and links, in order. Joining the segments' text gives back the message.
    /// </summary>
    public static List<MessageSegment> Split(string message)
    {
        var segments = new List<MessageSegment>();
        var position = 0;

        foreach (Match match in UrlRegex().Matches(message))
        {
            // Punctuation right after a URL usually ends the sentence rather than belonging to the URL.
            var url = match.Value.TrimEnd(TrailingPunctuation);

            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            {
                continue;
            }

            if (match.Index > position)
            {
                segments.Add(new MessageSegment(message[position..match.Index], null));
            }

            segments.Add(new MessageSegment(url, uri));
            position = match.Index + url.Length;
        }

        if (position < message.Length)
        {
            segments.Add(new MessageSegment(message[position..], null));
        }

        return segments;
    }

    private static readonly char[] TrailingPunctuation = ['.', ',', ';', ':', '!', '?', ')', ']', '\'', '"'];

    [GeneratedRegex(@"https?://\S+")]
    private static partial Regex UrlRegex();
}
