using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading;

namespace CaretFollower;

public enum CaretSource { Native, AutomationCaret, AutomationSelection, AccessibleCaret }

/// <summary>One observation, in physical screen pixels. EditorId is transient.</summary>
public sealed class CaretSample
{
    public IntPtr Window { get; }
    public string EditorId { get; }
    public Rectangle Bounds { get; }
    public CaretSource Source { get; }
    public bool? ChineseMode { get; }
    public bool HasComposition { get; }
    internal long Timestamp { get; } = Stopwatch.GetTimestamp();

    public CaretSample(IntPtr window, string editorId, Rectangle bounds, CaretSource source,
        bool? chineseMode = null, bool hasComposition = false)
    {
        Window = window;
        EditorId = editorId ?? throw new ArgumentNullException(nameof(editorId));
        Bounds = bounds;
        Source = source;
        ChineseMode = chineseMode;
        HasComposition = hasComposition;
    }
}

/// <summary>Samples only the foreground window. Dispose when monitoring is no longer needed.</summary>
public sealed class CaretMonitor : IDisposable
{
    private readonly int? processId;
    private readonly ManualResetEvent stop = new(false);
    private readonly object gate = new();
    private bool stopped;
    private volatile CaretSample? latest;

    public CaretMonitor(int? processId = null)
    {
        this.processId = processId;
        var thread = new Thread(Poll) { IsBackground = true, Name = "CaretFollower.MTA" };
        thread.SetApartmentState(ApartmentState.MTA);
        thread.Start();
    }

    public static IntPtr ForegroundWindow => Windows.GetForegroundWindow();

    public CaretSample? Latest
    {
        get
        {
            var value = latest;
            if (value == null || value.Window != ForegroundWindow) return null;
            // An unresponsive accessibility provider must not pin an old overlay.
            return Stopwatch.GetTimestamp() - value.Timestamp < Stopwatch.Frequency / 3 ? value : null;
        }
    }

    private void Poll()
    {
        try
        {
            using var reader = new Windows();
            do
            {
                var window = ForegroundWindow;
                CaretSample? next = null;
                try { next = reader.Read(window, processId); }
                catch (Exception error) when (error is System.Runtime.InteropServices.ExternalException
                    or InvalidCastException or InvalidOperationException or ArgumentException or OverflowException)
                {
                    // Providers can disappear while an editor is changing.
                    reader.Dispose();
                }
                lock (gate)
                {
                    if (stopped) return;
                    latest = window == ForegroundWindow ? next : null;
                }
            } while (!stop.WaitOne(latest == null ? 65 : 32));
        }
        finally
        {
            lock (gate)
            {
                stopped = true;
                latest = null;
                stop.Dispose();
            }
        }
    }

    // Never wait for a cross-process COM call on the UI thread.
    public void Dispose()
    {
        lock (gate)
        {
            if (!stopped) stop.Set();
            stopped = true;
            latest = null;
        }
    }
}
