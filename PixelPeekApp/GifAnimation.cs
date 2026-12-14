using System;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using SkiaSharp;

namespace PixelPeek;

/// <summary>
/// Plays an animated GIF in an <see cref="Image"/> control by decoding every frame up front
/// with SkiaSharp (which Avalonia already ships with) and cycling through them on a timer.
/// </summary>
internal sealed class GifAnimation : IDisposable
{
    /// <summary>
    /// Browsers treat frame delays this short as "unset" and use 100 ms instead, and many GIFs
    /// rely on that. Without this, those GIFs would play far too fast.
    /// </summary>
    private const int MinFrameDelayMs = 20;

    private const int DefaultFrameDelayMs = 100;

    private readonly Image _target;

    private readonly WriteableBitmap[] _frames;

    private readonly TimeSpan[] _delays;

    private readonly DispatcherTimer _timer = new();

    private int _current;

    private GifAnimation(Image target, WriteableBitmap[] frames, TimeSpan[] delays)
    {
        _target = target;
        _frames = frames;
        _delays = delays;
        _timer.Tick += this.OnTimerTick;
    }

    public Bitmap FirstFrame => _frames[0];

    public PixelSize Size => _frames[0].PixelSize;

    /// <summary>
    /// Decodes the file as an animated GIF.
    /// </summary>
    /// <returns>Null if the file isn't a GIF or only has a single frame.</returns>
    public static GifAnimation? TryLoad(string path, Image target)
    {
        using var codec = SKCodec.Create(path);

        if (codec is null ||
            codec.EncodedFormat != SKEncodedImageFormat.Gif ||
            codec.FrameCount < 2)
        {
            return null;
        }

        var info = new SKImageInfo(codec.Info.Width, codec.Info.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
        var frameInfos = codec.FrameInfo;
        var frames = new WriteableBitmap[frameInfos.Length];
        var delays = new TimeSpan[frameInfos.Length];
        var buffer = new byte[info.BytesSize];

        try
        {
            for (var i = 0; i < frameInfos.Length; i++)
            {
                var frame = new WriteableBitmap(
                    new PixelSize(info.Width, info.Height),
                    new Vector(96, 96),
                    PixelFormat.Bgra8888,
                    AlphaFormat.Premul);

                frames[i] = frame;

                using var fb = frame.Lock();

                // Most frames only draw on top of an earlier one. Skia expects the destination
                // to already hold that earlier frame, so copy it in before decoding.
                var required = frameInfos[i].RequiredFrame;

                if (required >= 0)
                {
                    using var source = frames[required].Lock();
                    var length = source.RowBytes * source.Size.Height;
                    Marshal.Copy(source.Address, buffer, 0, length);
                    Marshal.Copy(buffer, 0, fb.Address, length);
                }

                var result = codec.GetPixels(
                    info,
                    fb.Address,
                    fb.RowBytes,
                    new SKCodecOptions(i, required));

                // IncompleteInput still yields a usable (partially drawn) frame.
                if (result is not (SKCodecResult.Success or SKCodecResult.IncompleteInput))
                {
                    throw new InvalidOperationException($"Failed to decode GIF frame {i}: {result}");
                }

                var delay = frameInfos[i].Duration;
                delays[i] = TimeSpan.FromMilliseconds(delay < MinFrameDelayMs ? DefaultFrameDelayMs : delay);
            }
        }
        catch
        {
            foreach (var frame in frames)
            {
                frame?.Dispose();
            }

            throw;
        }

        return new GifAnimation(target, frames, delays);
    }

    public void Start()
    {
        _current = 0;
        _target.Source = _frames[0];
        _timer.Interval = _delays[0];
        _timer.Start();
    }

    public void Dispose()
    {
        _timer.Stop();
        _timer.Tick -= this.OnTimerTick;

        foreach (var frame in _frames)
        {
            frame.Dispose();
        }
    }

    private void OnTimerTick(object? _, EventArgs e)
    {
        _current = (_current + 1) % _frames.Length;
        _target.Source = _frames[_current];
        _timer.Interval = _delays[_current];
    }
}
