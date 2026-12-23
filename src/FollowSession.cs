using System;

namespace CaretFollower;

/// <summary>Semantic events from the host. No key codes or strings are required.</summary>
public enum InputKind
{
    Text, Letter, Backspace, CancelComposition, Enter, ModifiedEnter, Reset
}

/// <summary>
/// Call Input and Update on one thread, using a single monotonic millisecond clock.
/// A null result means the host should hide its overlay or return it home.
/// </summary>
public sealed class FollowSession
{
    private IntPtr window;
    private long? pending;
    private long lastSeen;
    private int letters;
    private CaretSample? observed;
    private bool following;

    public int GraceMs { get; set; } = 110;
    public int InputTimeoutMs { get; set; } = 500;

    public void Reset()
    {
        pending = null;
        letters = 0;
        observed = null;
        following = false;
    }

    private void Focus(IntPtr current)
    {
        if (current == window) return;
        Reset();
        window = current;
    }

    /// <param name="composing">For Enter, pass the host's pre-commit IME state if available.
    /// Null enables a best-effort Simplified Chinese spelling heuristic.</param>
    public void Input(IntPtr foreground, InputKind kind, long nowMs, bool? composing = null)
    {
        Focus(foreground);
        if (window == IntPtr.Zero) return;
        switch (kind)
        {
            case InputKind.Letter:
            case InputKind.Text:
                pending = nowMs;
                letters = kind == InputKind.Letter ? letters + 1 : 0;
                break;
            case InputKind.Backspace:
                letters = Math.Max(0, letters - 1);
                break;
            case InputKind.CancelComposition:
                letters = 0;
                break;
            case InputKind.Enter:
                // Providers may expose stale composition ranges after a commit.
                // Consume at most one Enter per possible spelling.
                bool spelling = letters > 0 && (observed?.ChineseMode == true ||
                    (observed?.ChineseMode != false && observed?.HasComposition == true));
                letters = 0;
                if (!(composing ?? spelling)) Reset();
                break;
            case InputKind.ModifiedEnter:
                break;
            case InputKind.Reset:
                Reset();
                break;
        }
    }

    public CaretSample? Update(IntPtr foreground, CaretSample? sample, long nowMs)
    {
        Focus(foreground);
        if (foreground == IntPtr.Zero) return null;
        if (pending.HasValue && nowMs - pending.Value > InputTimeoutMs) pending = null;
        if (sample == null || sample.Window != foreground)
        {
            if (observed != null && nowMs - lastSeen <= GraceMs)
                return following ? observed : null;
            following = false;
            observed = null;
            if (!pending.HasValue) letters = 0;
            return null;
        }
        if (observed?.EditorId != sample.EditorId)
        {
            following = false;
            if (!pending.HasValue) letters = 0;
        }
        observed = sample;
        lastSeen = nowMs;
        if (pending.HasValue)
        {
            following = true;
            pending = null;
        }
        return following ? sample : null;
    }
}
