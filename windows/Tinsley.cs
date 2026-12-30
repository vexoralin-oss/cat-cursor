using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;

/// The twelve painted poses share a 320-unit standing height. Points are measured
/// from the top left of a 362 px cell, including its transparent margin.
static class Tinsley
{
    const int Cell = 362;
    static readonly Point[] pins = {
        new Point(176,346), new Point(160,340), new Point(174,344), new Point(100,335),
        new Point(113,328), new Point(27,330), new Point(45,314), new Point(192,336),
        new Point(183,313), new Point(171,332), new Point(175,336), new Point(164,330)
    };
    public static Point Anchor(int cell) => pins[cell];
    static readonly Bitmap[] cells = Load();
    static Bitmap[] Load()
    {
        var images = new Bitmap[12];
        using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Tinsley.png"))
        using (var atlas = new Bitmap(stream))
        {
            if (atlas.Width != 4 * Cell || atlas.Height != 3 * Cell) throw new InvalidDataException("Invalid Tinsley sprite sheet");
            for (int i = 0; i < images.Length; i++)
                images[i] = atlas.Clone(new Rectangle(i % 4 * Cell, i / 4 * Cell, Cell, Cell), PixelFormat.Format32bppPArgb);
        }
        return images;
    }
    public static Bitmap Thumbnail(int cell, int pixels) => Crop(cell, pixels, new Rectangle(0, 0, Cell, Cell));
    public static Bitmap Portrait(int pixels) => Crop(0, pixels, new Rectangle(63, 0, 258, 258));
    static Bitmap Crop(int cell, int pixels, Rectangle source)
    {
        var b = new Bitmap(pixels, pixels, PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(b))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            lock (cells[cell]) g.DrawImage(cells[cell], new Rectangle(0, 0, pixels, pixels), source, GraphicsUnit.Pixel);
        }
        return b;
    }

    public static int Frame(Animator a, bool step)
    {
        switch (a.act)
        {
            case Act.walk: case Act.run: return a.phase % 1 < .5 ? 1 : 2;
            case Act.leftPaw: return step ? 4 : 3;
            case Act.rightPaw: return 5;
            case Act.bothPaws: case Act.wake: return 2;
            case Act.drag: return 6;
            case Act.roll: return 7;
            case Act.meow: case Act.purr: case Act.stretch: return 8;
            case Act.fall: return 9;
            case Act.sit: case Act.play: return 10;
            case Act.sleep: return 11;
            default: return 0;
        }
    }

    // Both the desktop cursor and the preview use this star. Windows keeps the
    // actual hotspot responsive even when a frame takes longer than expected.
    public static void Star(Graphics g, float x, float y, float r)
    {
        using (var shape = new GraphicsPath())
        using (var border = new Pen(Color.FromArgb(112, 76, 26), Math.Max(.85f, r * .14f)) { LineJoin = LineJoin.Round })
        using (var fill = new SolidBrush(Color.FromArgb(255, 215, 102)))
        {
            float q = r * .22f;
            shape.AddBezier(x, y-r, x+q, y-q, x+q, y-q, x+r, y);
            shape.AddBezier(x+r, y, x+q, y+q, x+q, y+q, x, y+r);
            shape.AddBezier(x, y+r, x-q, y+q, x-q, y+q, x-r, y);
            shape.AddBezier(x-r, y, x-q, y-q, x-q, y-q, x, y-r);
            shape.CloseFigure();
            g.FillPath(fill, shape); g.DrawPath(border, shape);
            g.FillEllipse(Brushes.Cornsilk, x-q, y-q, 2*q, 2*q);
        }
    }

    // Return the point within this surface that should coincide with the mouse.
    // Body motion is in sprite space; taps and the extended blade pivot at contact.
    public static PointF Paint(Surface surface, Animator a, bool step, float size, bool right, bool preview)
    {
        int index = Frame(a, step);
        var pin = Anchor(index);
        bool hit = index >= 3 && index <= 6;
        float scale = size / 320f, sign = right ? -1 : 1;
        float cx = surface.w * .5f, cy = surface.h * .5f;
        float t = a.t, time = a.time, lift = 0, swing = 0, slide = 0;
        switch (a.act)
        {
            case Act.walk: case Act.run:
                float stride = a.phase % 1;
                lift = 4 * stride * (1 - stride) * (a.act == Act.run ? 22 : 11);
                swing = (float)Math.Sin(stride * 2 * Math.PI) * 2;
                break;
            case Act.leftPaw: case Act.rightPaw:
                swing = (a.act == Act.rightPaw ? 13 : 7) * (float)(Math.Exp(-t * 18) * Math.Cos(t * 32));
                break;
            case Act.bothPaws: case Act.wake: case Act.stretch:
                float p = Math.Min(1, t / a.act.Duration().Value);
                lift = 4 * p * (1-p) * (a.act == Act.bothPaws ? 46 : 20);
                break;
            case Act.roll: lift = 4 + 4 * (float)Math.Sin(a.rollAngle * 2); break;
            case Act.drag: swing = 2 * (float)Math.Sin(time * 10); break;
            case Act.meow: case Act.purr:
                lift = 28 * (float)Math.Abs(Math.Sin(t * 7)); swing = 4 * (float)Math.Sin(t * 7);
                break;
            case Act.fall:
                float wobble = (float)(Math.Sin(t * 12) * Math.Exp(-t * 1.3));
                slide = 11 * wobble; swing = 9 * wobble;
                break;
            case Act.sit: case Act.play: swing = 1.4f * (float)Math.Sin(time * 3); break;
            case Act.sleep: lift = 1.5f + 1.5f * (float)Math.Sin(time * 2); break;
            default: lift = 3 + 3 * (float)Math.Sin(time * 2.8); break;
        }
        // Walk frames have different bearings. Align their heads rather than
        // letting their changing foot silhouettes move the whole character.
        float baseX = hit ? pin.X : index == 1 ? 172 : index == 2 ? 168 : 181;
        float baseY = hit ? pin.Y : 342;
        var hot = new PointF(cx + sign * (baseX - 181) * scale, cy + (baseY - 181 + (hit ? 0 : 17)) * scale);
        surface.Clear();
        using (var g = Graphics.FromImage(surface.bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.TranslateTransform(cx, cy);
            g.ScaleTransform(scale * sign, scale);
            g.TranslateTransform(-181, -181);
            float foot = index == 5 || index == 6 ? 216 : index == 3 ? 206 : 181;
            for (int i = 0; i < 4; i++)
            {
                float r = 70 + i * 10 - lift * .5f;
                using (var shade = new SolidBrush(Color.FromArgb(12-i, 32, 30, 57)))
                    g.FillEllipse(shade, foot-r, 328-i*3, r*2, 16+i*6);
            }
            bool pulse = a.act == Act.leftPaw || a.act == Act.rightPaw || a.act == Act.bothPaws;
            if (pulse && t < .38f)
            {
                float k = t / .38f, r = 22 + 82 * k;
                using (var pen = new Pen(Color.FromArgb((int)(210 * (1-k)), 234, 172, 51), 6 - 3*k))
                    g.DrawEllipse(pen, baseX-r, baseY-r*.31f, r*2, r*.62f);
            }
            var state = g.Save();
            g.TranslateTransform(baseX+slide, baseY-lift);
            g.RotateTransform(swing);
            var image = cells[index];
            // GDI+ forbids simultaneous reads of the same image by Studio and the overlay.
            lock (image) g.DrawImage(image, new RectangleF(-baseX, -baseY, Cell, Cell), new RectangleF(0, 0, Cell, Cell), GraphicsUnit.Pixel);
            g.Restore(state);
            if (a.act == Act.loading)
            {
                using (var pen = new Pen(Color.FromArgb(255, 204, 96), 8) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawArc(pen, 142, 25, 78, 78, time*330, 250);
            }
            if (a.act == Act.meow)
            {
                using (var b = new SolidBrush(Color.FromArgb(235, 39, 38, 65))) g.FillRectangle(b, 100, 327, 162, 14);
                g.FillRectangle(Brushes.Gold, 103, 330, 156 * a.loudness, 8);
            }
            if (preview && index != 5 && index != 6) Star(g, baseX, baseY + (hit ? 0 : 17), 16);
        }
        return hot;
    }
}

/// Positions the click-through layer in physical screen pixels. Only running
/// trails the mouse. At contact the hotspot belongs to the hand, shoe or point.
sealed class TinsleyTrail
{
    bool started, right, toLeft;
    double x, y, facingX;
    public void Reset() => started = false;
    static double Clamp(double v, double lo, double hi) => Math.Max(lo, Math.Min(hi, v));

    public Surface Present(Layer win, Follower f, P2 target, double dpi, double dt, Settings settings, double opacity)
    {
        double px = Math.Round(target.x * dpi), py = Math.Round(-target.y * dpi);
        var at = new Native.POINT { x = (int)px, y = (int)py };
        var m = new Native.MONITORINFO { size = 40 };
        bool bounded = Native.GetMonitorInfo(Native.MonitorFromPoint(at, 2), ref m);
        // Keep the surface allocation stable through the menu shrink animation.
        double nominal = settings.tinsleySize * dpi, height = nominal * f.shrink;
        int side = (int)Math.Ceiling(nominal * 1.5) + 4;
        var c = win.Canvas(side, side);
        if (opacity < .01) { win.Present(at.x, at.y, 0); Reset(); return c; }

        bool step = settings.tinsleyStep;
        int i = Tinsley.Frame(f.anim, step);
        bool touch = i >= 3 && i <= 6;
        if (!started)
        {
            x = facingX = px; y = py; started = true;
            toLeft = bounded && px > (m.all.l + m.all.r) * .5;
        }
        if (Math.Abs(px - facingX) > 3*dpi) { right = px > facingX; facingX = px; }
        bool mirror = right;
        double tx = px, ty = py;
        if (bounded)
        {
            var b = m.all;
            if (px < b.l + height) toLeft = false;
            if (px > b.r - height) toLeft = true;
            if (touch)
            {
                // Turn the weapon inwards at the edges. Near the top, reduce
                // the reach first; in the very last few pixels draw alongside.
                if (px < b.l + height || px > b.r - height) mirror = toLeft;
                height = Math.Min(height, Math.Max(42*dpi, (py-b.t)*.98));
                if (py-b.t < height*.9) { mirror = toLeft; tx += (toLeft ? -1 : 1) * height*.22; }
            }
            else if (py-b.t < height)
            {
                double pull = Clamp((height - py + b.t) / (.35 * height), 0, 1);
                tx += (toLeft ? -1 : 1) * height * .56 * pull;
                mirror = toLeft;
            }
        }
        double ease = touch ? 1 : 1 - Math.Exp(-dt*26);
        x += (tx-x)*ease; y += (ty-y)*ease;
        var pin = Tinsley.Paint(c, f.anim, step, (float)height, mirror, false);
        double left = x - pin.X, top = y - pin.Y;
        if (bounded)
        {
            double half = side * .5;
            // Allow the transparent padding to overhang the monitor.
            double edge = half - height * .51;
            if (!touch) left = Clamp(left, m.all.l - edge, m.all.r - side + edge);
            top = Clamp(top, m.all.t - edge, m.all.b - side + half - height*.47);
        }
        win.Present((int)Math.Round(left), (int)Math.Round(top), opacity * settings.opacity);
        return c;
    }
}
