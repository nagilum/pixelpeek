using System;
using System.Collections.Generic;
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
/// <remarks>
/// <see cref="TryLoad"/> touches no UI objects, so it can run on a background thread.
/// Everything else must be called on the UI thread.
/// </remarks>
internal sealed class GifAnimation : IDisposable
{
    /// <summary>
    /// Browsers treat frame delays this short as "unset" and use 100 ms instead, and many GIFs
    /// rely on that. Without this, those GIFs would play far too fast.
    /// </summary>
    private const int MinFrameDelayMs = 20;

    private const int DefaultFrameDelayMs = 100;

    private readonly WriteableBitmap[] _frames;

    private readonly TimeSpan[] _delays;

    // Created in Start rather than here, because a DispatcherTimer belongs to the UI thread
    // and the constructor may run on a background thread.
    private DispatcherTimer? _timer;

    private Image? _target;

    private int _current;

    private bool _paused;

    private GifAnimation(WriteableBitmap[] frames, TimeSpan[] delays)
    {
        _frames = frames;
        _delays = delays;
    }

    public Bitmap FirstFrame => _frames[0];

    public PixelSize Size => _frames[0].PixelSize;

    internal int FrameCount => _frames.Length;

    internal IReadOnlyList<TimeSpan> Delays => _delays;

    /// <summary>
    /// How long to show a frame, given the duration stored in the GIF.
    /// </summary>
    internal static TimeSpan GetFrameDelay(int durationMs)
        => TimeSpan.FromMilliseconds(durationMs < MinFrameDelayMs ? DefaultFrameDelayMs : durationMs);

    /// <summary>
    /// Decodes the file as an animated GIF.
    /// </summary>
    /// <returns>Null if the file isn't a GIF or only has a single frame.</returns>
    public static GifAnimation? TryLoad(string path)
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

                delays[i] = GetFrameDelay(frameInfos[i].Duration);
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

        return new GifAnimation(frames, delays);
    }

    /// <summary>
    /// Shows the first frame in the given control and starts playing, unless paused.
    /// </summary>
    public void Start(Image target)
    {
        _target = target;
        _current = 0;
        _target.Source = _frames[0];

        _timer ??= new DispatcherTimer();
        _timer.Tick -= this.OnTimerTick;
        _timer.Tick += this.OnTimerTick;
        _timer.Interval = _delays[0];

        if (!_paused)
        {
            _timer.Start();
        }
    }

    /// <summary>
    /// Freezes the animation on the current frame. Can be called before <see cref="Start"/>.
    /// </summary>
    public void Pause()
    {
        _paused = true;
        _timer?.Stop();
    }

    /// <summary>
    /// Continues from the current frame, showing it for its full delay again.
    /// </summary>
    public void Resume()
    {
        _paused = false;

        if (_target is not null)
        {
            _timer?.Start();
        }
    }

    public void Dispose()
    {
        if (_timer is not null)
        {
            _timer.Stop();
            _timer.Tick -= this.OnTimerTick;
        }

        foreach (var frame in _frames)
        {
            frame.Dispose();
        }
    }

    private void OnTimerTick(object? _, EventArgs e)
    {
        if (_target is null || _timer is null)
        {
            return;
        }

        _current = (_current + 1) % _frames.Length;
        _target.Source = _frames[_current];
        _timer.Interval = _delays[_current];
    }
}
