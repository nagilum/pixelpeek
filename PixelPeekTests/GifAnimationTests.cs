using System.Runtime.InteropServices;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using SkiaSharp;

namespace PixelPeekTests;

/// <summary>
/// Tests for <see cref="GifAnimation"/>.
/// </summary>
public sealed class GifAnimationTests : IDisposable
{
    private readonly TempDirectory _dir = new();

    public void Dispose() => _dir.Dispose();

    private string WriteFile(string name, byte[] content)
    {
        var path = _dir.CreateFile(name);
        File.WriteAllBytes(path, content);
        return path;
    }

    private string WriteGif(params int[] delays) => this.WriteFile("test.gif", TestGif.Create(delays));

    private static (byte R, byte G, byte B) GetPixel(Bitmap bitmap)
    {
        using var buffer = ((WriteableBitmap)bitmap).Lock();
        var bgra = Marshal.ReadInt32(buffer.Address);

        return ((byte)(bgra >> 16), (byte)(bgra >> 8), (byte)bgra);
    }

    [Fact]
    public void TryLoad_NonGifImage_ReturnsNull()
    {
        using var bitmap = new SKBitmap(1, 1);
        using var png = SKImage.FromBitmap(bitmap).Encode(SKEncodedImageFormat.Png, 100);
        var path = this.WriteFile("test.png", png.ToArray());

        Assert.Null(GifAnimation.TryLoad(path));
    }

    [Fact]
    public void TryLoad_FileThatIsNotAnImage_ReturnsNull()
    {
        // The slideshow then tries to load it as a regular bitmap, which reports the error and skips the file.
        var path = this.WriteFile("notes.gif", "This is not an image"u8.ToArray());

        Assert.Null(GifAnimation.TryLoad(path));
    }

    [Fact]
    public void TryLoad_SingleFrameGif_ReturnsNull()
    {
        // A still GIF is shown as a regular bitmap.
        Assert.Null(GifAnimation.TryLoad(this.WriteGif(10)));
    }

    [Fact]
    public async Task TryLoad_AnimatedGif_DecodesAllFrames()
    {
        var path = this.WriteGif(10, 10, 10);

        await HeadlessAvalonia.Run(() =>
        {
            using var animation = GifAnimation.TryLoad(path);

            Assert.NotNull(animation);
            Assert.Equal(3, animation.FrameCount);
            Assert.Equal(1, animation.Size.Width);
            Assert.Equal(1, animation.Size.Height);
            Assert.Equal(TestGif.Red, GetPixel(animation.FirstFrame));
        });
    }

    [Fact]
    public async Task TryLoad_UsesFrameDelaysFromFile_WithTooShortDelaysReplacedByDefault()
    {
        // GIF delays are in hundredths of a second.
        var path = this.WriteGif(50, 0, 1, 2);

        await HeadlessAvalonia.Run(() =>
        {
            using var animation = GifAnimation.TryLoad(path);

            Assert.NotNull(animation);
            Assert.Equal(
                [500, 100, 100, 20],
                animation.Delays.Select(d => (int)d.TotalMilliseconds));
        });
    }

    [Theory]
    [InlineData(0, 100)]
    [InlineData(10, 100)]
    [InlineData(19, 100)]
    [InlineData(20, 20)]
    [InlineData(100, 100)]
    [InlineData(1500, 1500)]
    public void GetFrameDelay_ReplacesDelaysShorterThan20MsWith100Ms(int durationMs, int expectedMs)
    {
        Assert.Equal(TimeSpan.FromMilliseconds(expectedMs), GifAnimation.GetFrameDelay(durationMs));
    }

    [Fact]
    public async Task Start_ShowsFirstFrame_AndThenAdvancesToTheNextFrame()
    {
        // The long second frame makes sure the animation is still on it when checked.
        var path = this.WriteGif(2, 1000);

        var (firstShown, laterShown) = await HeadlessAvalonia.Run(async () =>
        {
            using var animation = GifAnimation.TryLoad(path)!;
            var image = new Image();

            animation.Start(image);
            var first = GetPixel((Bitmap)image.Source!);

            await Task.Delay(TimeSpan.FromMilliseconds(500));
            var later = GetPixel((Bitmap)image.Source!);

            return (first, later);
        });

        Assert.Equal(TestGif.Red, firstShown);
        Assert.Equal(TestGif.Blue, laterShown);
    }

    [Fact]
    public async Task Pause_BeforeStart_ShowsFirstFrameWithoutAdvancing()
    {
        // The slideshow pauses an animation that finished loading while the slideshow was paused.
        // The long second frame makes sure the animation is still on it when checked after resuming.
        var path = this.WriteGif(2, 1000);

        var (stillFirstFrame, advancedAfterResume) = await HeadlessAvalonia.Run(async () =>
        {
            using var animation = GifAnimation.TryLoad(path)!;
            var image = new Image();

            animation.Pause();
            animation.Start(image);

            await Task.Delay(TimeSpan.FromMilliseconds(300));
            var paused = ReferenceEquals(image.Source, animation.FirstFrame);

            animation.Resume();
            await Task.Delay(TimeSpan.FromMilliseconds(500));
            var resumed = !ReferenceEquals(image.Source, animation.FirstFrame);

            return (paused, resumed);
        });

        Assert.True(stillFirstFrame, "The animation advanced while paused.");
        Assert.True(advancedAfterResume, "The animation didn't advance after being resumed.");
    }

    [Fact]
    public async Task Dispose_StopsTheAnimation()
    {
        // Without Dispose, the animation would be on the long second frame when checked.
        var path = this.WriteGif(2, 1000);

        var sourceChanged = await HeadlessAvalonia.Run(async () =>
        {
            var animation = GifAnimation.TryLoad(path)!;
            var image = new Image();

            animation.Start(image);
            animation.Dispose();

            var before = image.Source;
            await Task.Delay(TimeSpan.FromMilliseconds(300));

            return !ReferenceEquals(before, image.Source);
        });

        Assert.False(sourceChanged);
    }
}
