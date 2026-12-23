using System;
using System.Drawing;
using System.Runtime.InteropServices;
using UIA;

namespace CaretFollower;

// Keep every automation object on the reader's MTA thread.
internal sealed partial class Windows : IDisposable
{
    private IUIAutomation? client;
    private const int Edit = 50004, ComboBox = 50003, Group = 50026, Document = 50030;
    private const int Text = 10014, Text2 = 10024, TextEdit = 10032, ReadOnlyAttribute = 40015;

    private static void Release(object? value)
    {
        if (value != null && Marshal.IsComObject(value)) Marshal.ReleaseComObject(value);
    }

    public void Dispose()
    {
        Release(client);
        client = null;
    }

    private CaretSample? ReadAutomation(IntPtr window, uint pid, uint thread, Rectangle frame)
    {
        client ??= new CUIAutomation8();
        var focus = client.GetFocusedElement();
        if (focus == null) return null;
        try
        {
            if (focus.CurrentProcessId != pid || focus.CurrentHasKeyboardFocus == 0 ||
                focus.CurrentIsPassword != 0 || focus.CurrentIsOffscreen != 0) return null;
            int type = focus.CurrentControlType;
            if (type is not (Edit or ComboBox or Group or Document)) return null;
            var id = focus.GetRuntimeId();
            if (id == null || id.Length == 0) return null;
            var rect = Locate(focus, window, type == Edit, out var source);
            if (!rect.HasValue || !frame.Contains(rect.Value.Location)) return null;
            var mode = ChineseInput(window, thread);
            return new CaretSample(window, "uia/" + string.Join(".", id), rect.Value,
                source, mode, mode != false && Composing(focus));
        }
        finally { Release(focus); }
    }

    private static Rectangle? Locate(IUIAutomationElement focus, IntPtr window, bool edit,
        out CaretSource source)
    {
        source = CaretSource.AutomationCaret;
        object? provider = null;
        IUIAutomationTextRangeArray? selection = null;
        IUIAutomationTextRange? range = null;
        try
        {
            provider = focus.GetCurrentPattern(Text2);
            bool inactive = false;
            if (provider is IUIAutomationTextPattern2 advanced)
            {
                range = advanced.GetCaretRange(out int active);
                inactive = range != null && active == 0;
            }
            if (range == null || inactive)
            {
                Release(range);
                range = null;
                Release(provider);
                provider = null;
                provider = focus.GetCurrentPattern(Text);
                if (!(provider is IUIAutomationTextPattern text)) return null;
                selection = text.GetSelection();
                if (selection == null || selection.Length != 1) return null;
                range = selection.GetElement(0);
                source = CaretSource.AutomationSelection;
            }
            if (range == null || range.CompareEndpoints(0, range, (TextPatternRangeEndpoint)1) != 0 ||
                range.GetAttributeValue(ReadOnlyAttribute) is true) return null;

            var raw = inactive ? null : range.GetBoundingRectangles();
            // Some Chromium editors report inactive or empty ranges despite focus.
            // Consult the top-level accessibility object only for a collapsed edit.
            if (edit && (raw == null || raw.Length == 0))
            {
                source = CaretSource.AccessibleCaret;
                return AccessibleRect(window, focus);
            }
            return raw?.Length == 4 ? NarrowRect(raw[0], raw[1], raw[2], raw[3]) : null;
        }
        finally
        {
            Release(range);
            Release(selection);
            Release(provider);
        }
    }

    private static Rectangle? NarrowRect(double x, double y, double width, double height)
    {
        if (!(width >= 0 && width <= 8 && height >= 2 && height <= 400)) return null;
        return new Rectangle(checked((int)Math.Round(x)), checked((int)Math.Round(y)),
            Math.Max(1, (int)Math.Round(width)), (int)Math.Round(height));
    }

    [DllImport("oleacc.dll")]
    private static extern int AccessibleObjectFromWindow(IntPtr hwnd, uint objectId, ref Guid iid,
        out Accessibility.IAccessible accessible);

    private static Rectangle? AccessibleRect(IntPtr window, IUIAutomationElement focus)
    {
        const uint ObjIdCaret = 0xfffffff8;
        const int Invisible = 0x8000, Offscreen = 0x10000;
        Guid iid = typeof(Accessibility.IAccessible).GUID;
        Accessibility.IAccessible? caret = null;
        try
        {
            if (AccessibleObjectFromWindow(window, ObjIdCaret, ref iid, out caret) != 0 ||
                caret == null || !(caret.get_accState(0) is int state) ||
                (state & (Invisible | Offscreen)) != 0) return null;
            caret.accLocation(out int x, out int y, out int w, out int h, 0);
            var field = focus.CurrentBoundingRectangle;
            if (x < field.left || x > field.right || y >= field.bottom || y + h <= field.top) return null;
            return NarrowRect(x, y, w, h);
        }
        finally { Release(caret); }
    }

    private static bool Composing(IUIAutomationElement focus)
    {
        object? provider = null;
        IUIAutomationTextRange? spelling = null;
        try
        {
            provider = focus.GetCurrentPattern(TextEdit);
            spelling = (provider as IUIAutomationTextEditPattern)?.GetActiveComposition();
            return spelling != null;
        }
        catch (COMException) { return false; }
        finally { Release(spelling); Release(provider); }
    }
}
