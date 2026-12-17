using Avalonia;
using Avalonia.Headless;

namespace PixelPeekTests;

/// <summary>
/// Runs code on a headless (windowless) Avalonia UI thread, for tests that need bitmaps, controls or timers.
/// </summary>
/// <remarks>
/// Avalonia's xunit integration package requires xunit v3, so the session is started and used directly instead.
/// </remarks>
public static class HeadlessAvalonia
{
    private static readonly Lazy<HeadlessUnitTestSession> Session =
        new(() => HeadlessUnitTestSession.StartNew(typeof(HeadlessAvalonia)));

    /// <summary>
    /// Called by <see cref="HeadlessUnitTestSession.StartNew(Type)"/> to set up the app.
    /// </summary>
    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure(() => new App(() => throw new InvalidOperationException("Tests open no main window.")))
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });

    public static Task Run(Action action)
        => Session.Value.Dispatch(action, CancellationToken.None);

    public static Task<T> Run<T>(Func<Task<T>> action)
        => Session.Value.Dispatch(action, CancellationToken.None);
}
