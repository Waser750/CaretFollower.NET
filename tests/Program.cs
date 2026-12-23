using System;
using System.Drawing;
using CaretFollower;

static class Program
{
    static int passed;
    static void Check(bool value, string name)
    {
        if (!value) throw new Exception("Failed: " + name);
        Console.WriteLine("ok  " + name);
        passed++;
    }

    static void Main()
    {
        var app = (IntPtr)7;
        var other = (IntPtr)8;
        CaretSample Sample(string id, bool chinese = false) =>
            new(app, id, new Rectangle(200, 100, 1, 20), CaretSource.Native, chinese);
        var a = Sample("a");
        var b = Sample("b");
        var ime = Sample("b", true);
        var s = new FollowSession();
        void Key(InputKind key, int ms, bool? composing = null) => s.Input(app, key, ms, composing);
        Check(s.Update(app, a, 0) == null, "focus alone");
        Key(InputKind.Backspace, 1);
        Check(s.Update(app, a, 2) == null, "backspace before first input");
        Key(InputKind.Text, 3);
        Check(s.Update(app, a, 4) == a, "first input");
        Check(s.Update(app, a, 3000) == a, "pause");
        Check(s.Update(app, null, 3080) == a, "short gap");
        Check(s.Update(app, null, 3180) == null, "lost caret");
        Check(s.Update(app, a, 3190) == null, "no automatic restart");
        Key(InputKind.Text, 3200);
        Key(InputKind.ModifiedEnter, 3201);
        Check(s.Update(app, a, 3210) == a, "rapid Shift+Enter");
        Check(s.Update(app, b, 3220) == null, "editor switch");
        Key(InputKind.Letter, 3230);
        Check(s.Update(app, ime, 3240) == ime, "spelling starts");
        Key(InputKind.Enter, 3250);
        Check(s.Update(app, ime, 3260) == ime, "IME commit");
        Key(InputKind.Enter, 3270);
        Check(s.Update(app, ime, 3280) == null, "second Enter");
        Key(InputKind.Letter, 3290);
        Key(InputKind.Enter, 3291, true);
        Check(s.Update(app, ime, 3300) == ime, "explicit fast IME commit");
        Key(InputKind.Letter, 3310);
        Key(InputKind.Enter, 3311, false);
        Check(s.Update(app, ime, 3320) == null, "explicit plain Enter wins");
        Key(InputKind.Letter, 3330);
        Key(InputKind.Backspace, 3331);
        Key(InputKind.Enter, 3332);
        Check(s.Update(app, ime, 3340) == null, "empty spelling");
        Key(InputKind.Letter, 3350);
        Key(InputKind.Text, 3351);
        Key(InputKind.Enter, 3352);
        Check(s.Update(app, ime, 3360) == null, "candidate selection then Enter");
        Key(InputKind.Text, 3370);
        Check(s.Update(other, a, 3380) == null && s.Update(app, a, 3381) == null, "window switch");
        Key(InputKind.Text, 3400);
        Check(s.Update(app, b, 4000) == null, "expired input");
        Key(InputKind.Letter, 4010);
        Key(InputKind.Enter, 4011);
        Check(s.Update(app, b, 4020) == null, "Latin Enter");

        var area = new Rectangle(-800, 0, 800, 600);
        var size = new Size(40, 40);
        var delta = new Point(8, -4);
        Point Target(int x, int y) => Placement.Target(new Rectangle(x, y, 1, 20), size, area, delta);
        Check(Target(-2, 1) == new Point(-50, 25), "flip at top right");
        Check(Target(-100, 200) == new Point(-91, 156), "negative desktop coordinates");
        Check(Placement.Target(a.Bounds, new Size(900, 700), area, delta) == area.Location, "oversized overlay");
        var end = new Point(123, 50);
        Check(Placement.Glide(null, end, 1) == (PointF)end, "first frame snaps");
        var one = Placement.Glide(PointF.Empty, end, 60);
        var two = Placement.Glide(Placement.Glide(PointF.Empty, end, 30), end, 30);
        Check(Math.Abs(one.X - two.X) < .001 && one.X > 0 && one.X < end.X, "frame independence");
        Console.WriteLine(passed + " checks passed.");
    }
}
