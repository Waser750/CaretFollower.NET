using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using CaretFollower;

namespace Orbit;

internal sealed class Playground : Form
{
    private readonly CaretMonitor monitor = new(Process.GetCurrentProcess().Id);
    private readonly FollowSession session = new();
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly Timer timer = new() { Interval = 16 };
    private readonly Orb orb = new();
    private readonly Label status;
    private PointF? position;
    private Point offset = new(12, 66);
    private long previous;
    private static readonly Color Ink = Color.FromArgb(28, 37, 61);
    private static readonly Color Muted = Color.FromArgb(92, 103, 130);

    [STAThread]
    private static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        using var form = new Playground();
        Application.Run(form);
    }

    private Playground()
    {
        Text = "Orbit  /  CaretFollower.NET";
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96, 96);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        ClientSize = new Size(744, 412);
        BackColor = Color.FromArgb(241, 244, 251);
        Font = new Font("Segoe UI", 11);
        LabelAt("Orbit", 32, 16, 112, 48, 24, Ink, true);
        LabelAt("CaretFollower.NET", 139, 26, 220, 36, 12, Muted);
        status = LabelAt("Waiting for input", 460, 24, 250, 36, 11, Muted, true);
        status.TextAlign = ContentAlignment.MiddleRight;

        var first = AddField(84, "01    /    TYPE HERE");
        AddField(218, "02    /    PRESS TAB TO SWITCH");
        LabelAt("Shift + Enter   New line       Enter   Hide       Drag the orb   Set offset",
            34, 355, 685, 35, 11, Muted);
        orb.Dragged += change => offset.Offset(change);
        Shown += (_, _) => { first.Focus(); timer.Start(); };
        Deactivate += (_, _) => ResetSession();
        timer.Tick += (_, _) => RenderFrame();
    }

    private Label LabelAt(string text, int x, int y, int w, int h, float size, Color color, bool bold = false)
    {
        var label = new Label
        {
            Text = text, Bounds = new Rectangle(x, y, w, h), ForeColor = color,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular)
        };
        Controls.Add(label);
        return label;
    }

    private Editor AddField(int y, string caption)
    {
        var panel = new Panel { Bounds = new Rectangle(32, y, 680, 120), BackColor = Color.White };
        var title = LabelAt(caption, 414, 8, 246, 31, 9, Muted, true);
        title.TextAlign = ContentAlignment.MiddleRight;
        panel.Controls.Add(title);
        var field = new Editor
        {
            Multiline = true, AcceptsReturn = true, BorderStyle = BorderStyle.None,
            ForeColor = Ink, Font = new Font("Consolas", 17),
            Bounds = new Rectangle(20, 44, 640, 67), BackColor = Color.White
        };
        panel.Controls.Add(field);
        panel.Click += (_, _) => field.Focus();
        title.Click += (_, _) => field.Focus();
        field.Leave += (_, _) => ResetSession();
        field.Signal += (kind, composing) =>
        {
            session.Input(Handle, kind, clock.ElapsedMilliseconds, composing);
            if (kind == InputKind.Enter && composing != true) RenderFrame();
        };
        Controls.Add(panel);
        return field;
    }

    private void ResetSession()
    {
        session.Reset();
        position = null;
        orb.Hide();
        ShowState(null);
    }

    private void ShowState(CaretSample? active)
    {
        status.Text = active == null ? "Waiting for input" : "Following  /  " + active.Source;
        status.ForeColor = active == null ? Muted : Color.FromArgb(0, 117, 107);
    }

    private void RenderFrame()
    {
        long now = clock.ElapsedMilliseconds;
        var active = session.Update(CaretMonitor.ForegroundWindow, monitor.Latest, now);
        ShowState(active);
        if (active == null)
        {
            position = null;
            orb.Hide();
        }
        else if (!orb.Capture)
        {
            Rectangle area = Screen.FromRectangle(active.Bounds).WorkingArea;
            var target = Placement.Target(active.Bounds, orb.Size, area, offset);
            position = Placement.Glide(position, target, now - previous);
            orb.Location = Point.Round(position.Value);
            if (!orb.Visible) orb.Show(this);
        }
        else position = orb.Location;
        previous = now;
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        timer.Dispose();
        monitor.Dispose();
        orb.Dispose();
        base.OnFormClosed(e);
    }
}

// Only the two local editors emit signals. The demo never installs a keyboard hook.
internal sealed class Editor : TextBox
{
    internal event Action<InputKind, bool?>? Signal;
    private bool composing;

    protected override void WndProc(ref Message message)
    {
        switch (message.Msg)
        {
            case 0x10D: // WM_IME_STARTCOMPOSITION
                composing = true;
                Signal?.Invoke(InputKind.Letter, true);
                break;
            case 0x10E: // WM_IME_ENDCOMPOSITION
                composing = false;
                Signal?.Invoke(InputKind.CancelComposition, false);
                break;
            case 0x302: // WM_PASTE
                Signal?.Invoke(InputKind.Text, null);
                break;
        }
        base.WndProc(ref message);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter)
        {
            bool plain = e.Modifiers == Keys.None;
            Signal?.Invoke(plain ? InputKind.Enter : InputKind.ModifiedEnter, composing);
            if (plain && !composing) e.SuppressKeyPress = true;
        }
        base.OnKeyDown(e);
    }

    protected override void OnKeyPress(KeyPressEventArgs e)
    {
        if (!char.IsControl(e.KeyChar)) Signal?.Invoke(InputKind.Text, null);
        base.OnKeyPress(e);
    }
}

// An owned, non-activating window keeps the insertion point in the editor.
internal sealed class Orb : Form
{
    private Point anchor;
    internal event Action<Point>? Dragged;
    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams
    {
        get
        {
            var p = base.CreateParams;
            p.ExStyle |= 0x08000000 | 0x80; // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW
            return p;
        }
    }

    internal Orb()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        ClientSize = new Size(38, 38);
        BackColor = TransparencyKey = Color.Magenta;
        Cursor = Cursors.SizeAll;
        DoubleBuffered = true;
        MouseDown += (_, e) => { anchor = e.Location; Capture = true; };
        MouseMove += (_, e) =>
        {
            if (!Capture || e.Button != MouseButtons.Left) return;
            var delta = new Point(e.X - anchor.X, e.Y - anchor.Y);
            Location = new Point(Left + delta.X, Top + delta.Y);
            Dragged?.Invoke(delta);
        };
        MouseUp += (_, _) => Capture = false;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.ScaleTransform(ClientSize.Width / 38f, ClientSize.Height / 38f);
        g.FillEllipse(Brushes.White, 0, 0, 38, 38);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var fill = new LinearGradientBrush(new Point(12, 2), new Point(22, 36),
            Color.FromArgb(255, 193, 105), Color.FromArgb(255, 89, 91));
        g.FillEllipse(fill, 2, 2, 34, 34);
        using var eye = new SolidBrush(Color.FromArgb(67, 39, 53));
        g.FillEllipse(eye, 11, 15, 4, 7);
        g.FillEllipse(eye, 23, 15, 4, 7);
        using var pen = new Pen(eye, 1.6f);
        g.DrawArc(pen, 15, 20, 8, 6, 15, 150);
        g.FillEllipse(Brushes.White, 9, 8, 6, 4);
    }
}
