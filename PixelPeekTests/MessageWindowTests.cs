using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;

namespace PixelPeekTests;

/// <summary>
/// Tests for <see cref="MessageWindow"/> and <see cref="MessageSegment"/>, mainly how URLs in the message are turned into links.
/// </summary>
public sealed class MessageWindowTests
{
    private const string Url = "https://github.com/nagilum/pixelpeek";

    private static List<MessageSegment> Split(string message) => MessageSegment.Split(message);

    [Fact]
    public void Message_WithoutUrls_IsASinglePlainSegment()
    {
        Assert.Equal([new MessageSegment("Just some text.", null)], Split("Just some text."));
    }

    [Fact]
    public void EmptyMessage_HasNoSegments()
    {
        Assert.Empty(Split(""));
    }

    [Fact]
    public void Url_InTheMiddle_SplitsTheTextAroundTheLink()
    {
        Assert.Equal(
            [
                new MessageSegment("See ", null),
                new MessageSegment(Url, new Uri(Url)),
                new MessageSegment(" for docs", null)
            ],
            Split($"See {Url} for docs"));
    }

    [Fact]
    public void Url_AsTheWholeMessage_IsASingleLink()
    {
        Assert.Equal([new MessageSegment(Url, new Uri(Url))], Split(Url));
    }

    [Fact]
    public void MultipleUrls_AllBecomeLinks_InOrder()
    {
        var links = Split("http://a.example and https://b.example/path?q=1\nhttps://c.example")
            .Where(s => s.Link is not null)
            .Select(s => s.Text);

        Assert.Equal(["http://a.example", "https://b.example/path?q=1", "https://c.example"], links);
    }

    [Theory]
    [InlineData("Read the docs at {0}.")]
    [InlineData("Read the docs at {0}, then try again.")]
    [InlineData("(see {0})")]
    [InlineData("Is it at {0}?")]
    [InlineData("\"{0}\"")]
    public void TrailingPunctuation_IsNotPartOfTheLink(string format)
    {
        var link = Assert.Single(Split(string.Format(format, Url)), s => s.Link is not null);

        Assert.Equal(Url, link.Text);
        Assert.Equal(new Uri(Url), link.Link);
    }

    [Theory]
    [InlineData("https://")]
    [InlineData("Only a scheme: http:// here")]
    public void SchemeWithoutHost_StaysPlainText(string message)
    {
        Assert.All(Split(message), s => Assert.Null(s.Link));
        Assert.Equal(message, string.Concat(Split(message).Select(s => s.Text)));
    }

    [Theory]
    [InlineData("No links at all")]
    [InlineData("https://a.example")]
    [InlineData("Start https://a.example, middle https://b.example. End")]
    [InlineData("Line one\nhttps://a.example\n  indented line")]
    public void JoiningTheSegments_GivesBackTheMessage(string message)
    {
        Assert.Equal(message, string.Concat(Split(message).Select(s => s.Text)));
    }

    [Fact]
    public void ProgramUsage_HasTheRepositoryUrlAsItsOnlyLink()
    {
        var link = Assert.Single(Split(Program.GetProgramUsage()), s => s.Link is not null);

        Assert.Equal(new Uri(Url), link.Link);
    }

    [Fact]
    public async Task Window_ShowsTheTitleAndMessage_WithUrlsAsUnderlinedRuns()
    {
        var message = $"Some text\nSee {Url}\n\n";

        await HeadlessAvalonia.Run(() =>
        {
            var window = new MessageWindow("The title", message);
            var textBlock = window.GetLogicalDescendants().OfType<SelectableTextBlock>().Single();
            var runs = textBlock.Inlines!.Cast<Run>().ToList();

            Assert.Equal("The title", window.Title);

            // Trailing whitespace is trimmed so the window doesn't end with empty lines.
            Assert.Equal(message.TrimEnd(), string.Concat(runs.Select(r => r.Text)));

            var link = Assert.Single(runs, r => r.TextDecorations == TextDecorations.Underline);
            Assert.Equal(Url, link.Text);
        });
    }

    [Fact]
    public async Task Window_HasAnOkButton_ThatClosesIt()
    {
        await HeadlessAvalonia.Run(() =>
        {
            var window = new MessageWindow("Title", "Message");
            window.Show();

            var button = window.GetLogicalDescendants().OfType<Button>().Single();
            Assert.Equal("OK", button.Content);

            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            Assert.False(window.IsVisible);
        });
    }
}
