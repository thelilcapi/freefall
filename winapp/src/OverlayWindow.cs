using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace FreefallWindows
{
    /// Freefall design system tokens: exact colours, gradients, fonts and radii ported from macOS Theme.swift.
    public static class ThemeTokens
    {
        public static bool IsDarkTheme = DetectWindowsDarkTheme();

        private static bool DetectWindowsDarkTheme()
        {
            try
            {
                using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", false))
                {
                    if (key != null)
                    {
                        object val = key.GetValue("AppsUseLightTheme");
                        if (val != null) return Convert.ToInt32(val) == 0;
                    }
                }
            }
            catch { }
            return false;
        }

        public static Color FromHex(uint rgb, byte a = 255)
        {
            return Color.FromArgb(a, (byte)((rgb >> 16) & 0xFF), (byte)((rgb >> 8) & 0xFF), (byte)(rgb & 0xFF));
        }

        public static Color Dyn(uint light, uint dark, double la = 1.0, double da = 1.0)
        {
            return IsDarkTheme
                ? FromHex(dark, (byte)Math.Round(da * 255))
                : FromHex(light, (byte)Math.Round(la * 255));
        }

        public static SolidColorBrush BrushOf(Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        public static Color Canopy { get { return Dyn(0xFF6233, 0xFF7246); } }
        public static Color CanopyHi { get { return Dyn(0xFF8F61, 0xFF9C73); } }
        public static Color CanopyDeep { get { return Dyn(0xE34A1C, 0xF0582B); } }
        public static Color CanopySoft { get { return Dyn(0xFF6233, 0xFF7246, 0.12, 0.16); } }
        public static Color Sky { get { return Dyn(0x5E9BFF, 0x7EAFFF); } }
        public static Color Hold { get { return Dyn(0xF2A600, 0xFFBB2E); } }
        public static Color HoldDeep { get { return Dyn(0xD48A00, 0xE8A010); } }
        public static Color Cutaway { get { return Dyn(0xE3365A, 0xFF5577); } }
        public static Color Landed { get { return Dyn(0x1FA971, 0x38C98B); } }
        public static Color Ink { get { return Dyn(0x15171C, 0xF3F4F7); } }
        public static Color Ink2 { get { return Dyn(0x5A606C, 0xA4A9B5); } }
        public static Color Ink3 { get { return Dyn(0x8C919C, 0x6D7380); } }
        public static Color Hairline { get { return Dyn(0x15171C, 0xFFFFFF, 0.10, 0.09); } }
        public static Color HairlineStrong { get { return Dyn(0x15171C, 0xFFFFFF, 0.16, 0.16); } }
        public static Color Surface { get { return Dyn(0xFFFFFF, 0x1D1F26); } }
        public static Color SurfaceSunken { get { return Dyn(0xF2F3F5, 0x15171C); } }

        public static readonly FontFamily UiFont = new FontFamily("Segoe UI, Arial");
        public static readonly FontFamily MonoFont = new FontFamily("Cascadia Mono, Consolas, Courier New");

        /// Exact Drop geometry from macOS BuddyViews.swift (`DropShape`):
        /// Tip at (3,3), tangent to circle center (16,16) radius 9 inside a 28x28 box.
        public static StreamGeometry CreateDropGeometry(double boxSize = 28.0, double offsetX = 0.0, double offsetY = 0.0)
        {
            double k = boxSize / 28.0;
            Func<double, double, Point> pt = (x, y) => new Point(offsetX + x * k, offsetY + y * k);

            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                ctx.BeginFigure(pt(3.0, 3.0), isFilled: true, isClosed: true);
                ctx.LineTo(pt(18.43, 7.34), isStroked: true, isSmoothJoin: true);
                // Arc around (16, 16) with radius 9*k from (18.43, 7.34) clockwise (>180 deg) to (7.34, 18.43)
                ctx.ArcTo(
                    pt(7.34, 18.43),
                    new Size(9.0 * k, 9.0 * k),
                    0.0,
                    isLargeArc: true,
                    sweepDirection: SweepDirection.Clockwise,
                    isStroked: true,
                    isSmoothJoin: true);
            }
            g.Freeze();
            return g;
        }

        public static LinearGradientBrush BuddyGradient(BuddyState state)
        {
            Color c1, c2, c3;
            if (state == BuddyState.Waiting || state == BuddyState.Paused)
            {
                c1 = Hold; c2 = Hold; c3 = HoldDeep;
            }
            else if (state == BuddyState.Error)
            {
                c1 = Cutaway; c2 = Cutaway; c3 = Cutaway;
            }
            else
            {
                c1 = CanopyHi; c2 = Canopy; c3 = CanopyDeep;
            }
            var br = new LinearGradientBrush();
            br.StartPoint = new Point(0, 0);
            br.EndPoint = new Point(1, 1);
            br.GradientStops.Add(new GradientStop(c1, 0.0));
            br.GradientStops.Add(new GradientStop(c2, 0.5));
            br.GradientStops.Add(new GradientStop(c3, 1.0));
            br.Freeze();
            return br;
        }

        public static LinearGradientBrush AltitudeSkyBrush()
        {
            var br = new LinearGradientBrush();
            br.StartPoint = new Point(0, 0);
            br.EndPoint = new Point(0, 1);
            br.GradientStops.Add(new GradientStop(FromHex(0x8DB3EC), 0.0));
            br.GradientStops.Add(new GradientStop(FromHex(0xC9D3EA), 0.36));
            br.GradientStops.Add(new GradientStop(FromHex(0xF6C9A8), 0.75));
            br.GradientStops.Add(new GradientStop(FromHex(0xF4A27C), 1.0));
            br.Freeze();
            return br;
        }

        public static Color ResolveDrawColor(string spec)
        {
            if (string.IsNullOrWhiteSpace(spec)) return Canopy;
            string s = spec.Trim().ToLowerInvariant();
            switch (s)
            {
                case "red": return FromHex(0xFF3B30);
                case "orange": return FromHex(0xFF9500);
                case "yellow": return FromHex(0xFFCC00);
                case "green": return FromHex(0x34C759);
                case "mint": return FromHex(0x00C7BE);
                case "teal": return FromHex(0x30B0C7);
                case "cyan": return FromHex(0x32ADE6);
                case "blue": return FromHex(0x007AFF);
                case "indigo": return FromHex(0x5856D6);
                case "purple": return FromHex(0xAF52DE);
                case "pink": return FromHex(0xFF2D55);
                case "brown": return FromHex(0xA2845E);
                case "gray": return FromHex(0x8E8E93);
                case "white": return FromHex(0xFFFFFF);
                case "black": return FromHex(0x000000);
            }
            if (s.StartsWith("#") && (s.Length == 7 || s.Length == 9))
            {
                uint val;
                if (uint.TryParse(s.Substring(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out val))
                {
                    if (s.Length == 7) return FromHex(val);
                    byte alpha = (byte)Math.Max(0x40, (int)(val & 0xFF));
                    return FromHex(val >> 8, alpha);
                }
            }
            return Canopy;
        }

        public static System.Drawing.Icon BuildTrayIcon(bool active)
        {
            using (var bmp = new System.Drawing.Bitmap(32, 32, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            using (var g = System.Drawing.Graphics.FromImage(bmp))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.Clear(System.Drawing.Color.Transparent);

                using (var path = new System.Drawing.Drawing2D.GraphicsPath())
                {
                    // Drop shape scaled to 32x32
                    path.AddLine(3.5f, 3.5f, 21f, 8.4f);
                    path.AddArc(8.0f, 8.0f, 20.5f, 20.5f, -38f, 266f);
                    path.CloseFigure();

                    using (var fill = new System.Drawing.Drawing2D.LinearGradientBrush(
                        new System.Drawing.Point(0, 0), new System.Drawing.Point(32, 32),
                        System.Drawing.Color.FromArgb(255, 143, 97),
                        System.Drawing.Color.FromArgb(227, 74, 28)))
                    {
                        g.FillPath(fill, path);
                    }
                    using (var pen = new System.Drawing.Pen(System.Drawing.Color.White, 2.0f))
                    {
                        g.DrawPath(pen, path);
                    }
                }

                if (active)
                {
                    using (var dotBrush = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(56, 201, 139)))
                    using (var ringPen = new System.Drawing.Pen(System.Drawing.Color.White, 1.5f))
                    {
                        g.FillEllipse(dotBrush, 21, 21, 9, 9);
                        g.DrawEllipse(ringPen, 21, 21, 9, 9);
                    }
                }

                IntPtr hIcon = bmp.GetHicon();
                return (System.Drawing.Icon)System.Drawing.Icon.FromHandle(hIcon).Clone();
            }
        }
    }

    /// Custom WPF Visual surface rendering the 60 Hz Companion Drop, flight trail, click ripple,
    /// speech bubble, confirmation countdown pill, stop button, and Guide/Draw shapes.
    public sealed class OverlayCanvas : FrameworkElement
    {
        private readonly OverlayModel _model;
        private readonly FreefallAppState _app;
        public int OriginX;
        public int OriginY;

        public Rect? StopButtonRect { get; private set; }
        public Rect? CancelButtonRect { get; private set; }
        public Rect? NowButtonRect { get; private set; }
        public Rect? InteractivePillScreenRect { get; private set; }
        public readonly Dictionary<string, Rect> DismissableDrawScreenRects = new Dictionary<string, Rect>();

        public OverlayCanvas(FreefallAppState app, OverlayModel model, int originX, int originY)
        {
            _app = app;
            _model = model;
            OriginX = originX;
            OriginY = originY;
            IsHitTestVisible = true;
        }

        private Point Local(double globalX, double globalY)
        {
            return new Point(globalX - OriginX, globalY - OriginY);
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);
            Point p = e.GetPosition(this);
            Point screenPt = new Point(p.X + OriginX, p.Y + OriginY);

            if (CancelButtonRect.HasValue && CancelButtonRect.Value.Contains(p))
            {
                _model.AnswerConfirm(false, true);
                e.Handled = true;
                return;
            }
            if (NowButtonRect.HasValue && NowButtonRect.Value.Contains(p))
            {
                _model.AnswerConfirm(true, true);
                e.Handled = true;
                return;
            }
            if (StopButtonRect.HasValue && StopButtonRect.Value.Contains(p))
            {
                _app.StopEverything();
                e.Handled = true;
                return;
            }

            foreach (var kv in DismissableDrawScreenRects.ToList())
            {
                if (kv.Value.Contains(screenPt))
                {
                    _model.DismissDrawing(kv.Key, byUser: true);
                    e.Handled = true;
                    return;
                }
            }
        }

        protected override void OnRender(DrawingContext dc)
        {
            StopButtonRect = null;
            CancelButtonRect = null;
            NowButtonRect = null;
            InteractivePillScreenRect = null;
            DismissableDrawScreenRects.Clear();

            double now = _model.Now;

            // 1. Screen Drawings & Guide Ink
            if (_app.DrawingOn && _model.Drawings.Count > 0)
            {
                foreach (var d in _model.Drawings)
                {
                    DrawScreenItem(dc, d, now);
                }
            }

            // 2. Trail behind the Drop
            if (_model.Trail.Count > 0)
            {
                foreach (var td in _model.Trail)
                {
                    Point lp = Local(td.Point.X, td.Point.Y);
                    byte a = (byte)Math.Max(0, Math.Min(255, Math.Round(td.Alpha * 255)));
                    var col = ThemeTokens.Canopy;
                    var br = new SolidColorBrush(Color.FromArgb(a, col.R, col.G, col.B));
                    dc.DrawEllipse(br, null, lp, td.Size / 2.0, td.Size / 2.0);
                }
            }

            // 3. Click ripple
            if (_model.RipplePoint.HasValue)
            {
                double k = Math.Max(0, Math.Min(1, (now - _model.RippleStart) / 0.6));
                Point rp = Local(_model.RipplePoint.Value.X, _model.RipplePoint.Value.Y);
                double rad = 13.0 * (0.4 + 1.2 * k);
                byte alpha = (byte)Math.Round(255 * Math.Max(0, 0.7 * (1.0 - k)));
                var c = ThemeTokens.Canopy;
                var pen = new Pen(new SolidColorBrush(Color.FromArgb(alpha, c.R, c.G, c.B)), 2.0);
                dc.DrawEllipse(null, pen, rp, rad, rad);
            }

            if (!_model.Visible) return;

            Point tip = Local(_model.Tip.X + _model.ShakeOffset, _model.Tip.Y);
            Point bodyCenter = new Point(tip.X + 13.0, tip.Y + 13.0 - 1.5 * _model.Breath);

            // 4. Companion Drop ("The Drop")
            dc.PushTransform(new TranslateTransform(tip.X - 3.0, tip.Y - 3.0 - 1.5 * _model.Breath));
            dc.PushTransform(new ScaleTransform(_model.Scale * (1.0 + 0.035 * _model.Breath), _model.Scale * (1.0 + 0.035 * _model.Breath), 16.0, 16.0));
            dc.PushTransform(new RotateTransform(_model.TiltDegrees, 16.0, 16.0));

            // Listening voice rings
            if (_model.State == BuddyState.Listening)
            {
                double lv = _model.MicLevel;
                var c = ThemeTokens.Canopy;
                dc.DrawEllipse(null, new Pen(new SolidColorBrush(Color.FromArgb(140, c.R, c.G, c.B)), 1.6), new Point(16, 16), 11 * (1.0 + lv * 0.9), 11 * (1.0 + lv * 0.9));
                dc.DrawEllipse(null, new Pen(new SolidColorBrush(Color.FromArgb(65, c.R, c.G, c.B)), 1.2), new Point(16, 16), 11 * (1.3 + lv * 1.3), 11 * (1.3 + lv * 1.3));
            }

            // Done green burst
            if (_model.BurstStart.HasValue && (now - _model.BurstStart.Value) < 0.6)
            {
                double b = (now - _model.BurstStart.Value) / 0.6;
                var c = ThemeTokens.Landed;
                byte ba = (byte)Math.Round(255 * 0.55 * (1.0 - b));
                dc.DrawEllipse(null, new Pen(new SolidColorBrush(Color.FromArgb(ba, c.R, c.G, c.B)), 2.2), new Point(16, 16), 11 * (0.6 + 1.6 * b), 11 * (0.6 + 1.6 * b));
            }

            // Soft drop shadow
            var dropGeom = ThemeTokens.CreateDropGeometry(28.0, 0, 2.0);
            dc.DrawGeometry(new SolidColorBrush(Color.FromArgb(60, 0, 0, 0)), null, dropGeom);

            // Main Drop body
            var mainDrop = ThemeTokens.CreateDropGeometry(28.0, 0, 0);
            dc.DrawGeometry(ThemeTokens.BuddyGradient(_model.State), new Pen(Brushes.White, 1.6), mainDrop);

            // Specular highlight
            dc.PushTransform(new RotateTransform(-45, 12.5, 12.5));
            dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(90, 255, 255, 255)), null, new Point(12.5, 12.5), 4.5, 3.0);
            dc.Pop();

            // Thinking shimmer sweep
            if (_model.State == BuddyState.Thinking)
            {
                double phase = (now % 1.1) / 1.1;
                dc.PushClip(mainDrop);
                double sx = -14.0 + 42.0 * phase;
                dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(110, 255, 255, 255)), null, new Rect(sx, 0, 9, 28));
                dc.Pop();
            }

            // State inner glyph
            DrawBuddyGlyph(dc, _model.State);

            dc.Pop(); // Rotate
            dc.Pop(); // Scale
            dc.Pop(); // Translate

            // 5. Speech Bubble next to the Drop
            if (!string.IsNullOrEmpty(_model.BubbleText))
            {
                DrawSpeechBubble(dc, bodyCenter, _model.BubbleText, _model.BubbleIsTranscript, now);
            }

            // 6. Confirmation Pill OR Label Status Pill below the Drop
            if (_model.ConfirmId != null)
            {
                DrawConfirmPill(dc, bodyCenter);
            }
            else if (_model.State != BuddyState.Idle && !string.IsNullOrEmpty(_model.LabelText))
            {
                DrawLabelPill(dc, bodyCenter, _model.State, _model.LabelText);
            }
        }

        private void DrawBuddyGlyph(DrawingContext dc, BuddyState state)
        {
            if (state == BuddyState.Paused || state == BuddyState.Waiting)
            {
                dc.DrawRoundedRectangle(Brushes.White, null, new Rect(12.5, 12.5, 2.2, 7.0), 0.8, 0.8);
                dc.DrawRoundedRectangle(Brushes.White, null, new Rect(17.0, 12.5, 2.2, 7.0), 0.8, 0.8);
            }
            else if (state == BuddyState.Error)
            {
                var ft = MakeText("!", 10.5, FontWeights.Heavy, Brushes.White);
                dc.DrawText(ft, new Point(16.0 - ft.Width / 2, 16.0 - ft.Height / 2));
            }
            else if (state == BuddyState.Done)
            {
                var pen = new Pen(Brushes.White, 2.0) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                dc.DrawLine(pen, new Point(12.2, 16.2), new Point(15.0, 19.0));
                dc.DrawLine(pen, new Point(15.0, 19.0), new Point(20.0, 13.5));
            }
        }

        private void DrawSpeechBubble(DrawingContext dc, Point center, string text, bool isTranscript, double now)
        {
            string shown = text;
            if (!isTranscript)
            {
                double per = Math.Min(0.022, 0.9 / Math.Max(1, text.Length));
                int chars = Math.Min(text.Length, Math.Max(1, (int)((now - _model.BubbleStart) / per)));
                shown = text.Substring(0, chars);
            }

            var ft = MakeText(shown, 13.0, FontWeights.Medium, ThemeTokens.BrushOf(isTranscript ? ThemeTokens.Ink2 : ThemeTokens.Ink), maxWidth: 216);
            double bw = Math.Max(64, ft.Width + 26);
            double bh = Math.Max(34, ft.Height + 18);

            bool flip = center.X + 24 + bw > ActualWidth - 12;
            double bx = flip ? center.X - 20 - bw : center.X + 20;
            double by = Math.Max(8, Math.Min(ActualHeight - bh - 8, center.Y - bh / 2));

            var rect = new Rect(bx, by, bw, bh);
            dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(40, 0, 0, 0)), null, new Rect(bx, by + 3, bw, bh), 14, 14);
            dc.DrawRoundedRectangle(ThemeTokens.BrushOf(ThemeTokens.Surface), new Pen(ThemeTokens.BrushOf(ThemeTokens.HairlineStrong), 1.0), rect, 14, 14);
            dc.DrawText(ft, new Point(bx + 13, by + 9));
        }

        private void DrawLabelPill(DrawingContext dc, Point center, BuddyState state, string label)
        {
            var ft = MakeText(label, 12.0, FontWeights.SemiBold, ThemeTokens.BrushOf(ThemeTokens.Ink));
            double pw = 10 + 6 + 7 + ft.Width + 8 + 18 + 6;
            double ph = 26;
            double px = Math.Max(8, Math.Min(ActualWidth - pw - 8, center.X - pw / 2));
            double py = Math.Min(ActualHeight - ph - 8, center.Y + 24);

            var pillRect = new Rect(px, py, pw, ph);
            dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(45, 0, 0, 0)), null, new Rect(px, py + 3, pw, ph), 13, 13);
            dc.DrawRoundedRectangle(ThemeTokens.BrushOf(ThemeTokens.Surface), new Pen(ThemeTokens.BrushOf(ThemeTokens.HairlineStrong), 1.0), pillRect, 13, 13);

            Color dotCol = (state == BuddyState.Waiting || state == BuddyState.Paused) ? ThemeTokens.Hold
                : state == BuddyState.Error ? ThemeTokens.Cutaway
                : state == BuddyState.Done ? ThemeTokens.Landed
                : ThemeTokens.Canopy;
            dc.DrawEllipse(ThemeTokens.BrushOf(dotCol), null, new Point(px + 13, py + ph / 2), 3.2, 3.2);
            dc.DrawText(ft, new Point(px + 23, py + (ph - ft.Height) / 2));

            var stopRect = new Rect(px + pw - 22, py + 4, 18, 18);
            dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(26, 128, 128, 128)), null, new Point(stopRect.Left + 9, stopRect.Top + 9), 9, 9);
            dc.DrawRoundedRectangle(ThemeTokens.BrushOf(ThemeTokens.Ink), null, new Rect(stopRect.Left + 5.5, stopRect.Top + 5.5, 7, 7), 1.5, 1.5);

            StopButtonRect = stopRect;
            InteractivePillScreenRect = new Rect(pillRect.Left + OriginX, pillRect.Top + OriginY, pillRect.Width, pillRect.Height);
        }

        private void DrawConfirmPill(DrawingContext dc, Point center)
        {
            double rem = _model.ConfirmRemaining;
            int secs = Math.Max(0, (int)Math.Ceiling(rem));
            string sum = _model.ConfirmSummary ?? "Confirm action";
            if (sum.Length > 34) sum = sum.Substring(0, 33) + "…";

            var sumFt = MakeText(sum, 12.0, FontWeights.SemiBold, ThemeTokens.BrushOf(ThemeTokens.Ink));
            var inFt = MakeText("in " + secs + " s", 11.5, FontWeights.Normal, ThemeTokens.BrushOf(ThemeTokens.Ink2));
            var cancelFt = MakeText("Cancel", 12.0, FontWeights.SemiBold, ThemeTokens.BrushOf(ThemeTokens.Ink));
            var nowFt = MakeText("Now", 12.0, FontWeights.SemiBold, ThemeTokens.BrushOf(ThemeTokens.Canopy));

            double cancelW = cancelFt.Width + 18;
            double nowW = nowFt.Width + 18;
            double pw = 8 + 22 + 8 + sumFt.Width + 8 + inFt.Width + 10 + 1 + 8 + cancelW + 6 + nowW + 8;
            double ph = 34;
            double px = Math.Max(8, Math.Min(ActualWidth - pw - 8, center.X - pw / 2));
            double py = Math.Min(ActualHeight - ph - 8, center.Y + 24);

            var pillRect = new Rect(px, py, pw, ph);
            dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(55, 0, 0, 0)), null, new Rect(px, py + 4, pw, ph), 17, 17);
            dc.DrawRoundedRectangle(ThemeTokens.BrushOf(ThemeTokens.Surface), new Pen(ThemeTokens.BrushOf(ThemeTokens.Hold), 1.4), pillRect, 17, 17);

            // Countdown ring
            Point ringCenter = new Point(px + 19, py + ph / 2);
            dc.DrawEllipse(null, new Pen(ThemeTokens.BrushOf(ThemeTokens.HairlineStrong), 2.2), ringCenter, 10, 10);
            var numFt = MakeText(secs.ToString(), 10.5, FontWeights.Bold, ThemeTokens.BrushOf(ThemeTokens.Hold));
            dc.DrawText(numFt, new Point(ringCenter.X - numFt.Width / 2, ringCenter.Y - numFt.Height / 2));

            double cx = px + 36;
            dc.DrawText(sumFt, new Point(cx, py + (ph - sumFt.Height) / 2));
            cx += sumFt.Width + 8;
            dc.DrawText(inFt, new Point(cx, py + (ph - inFt.Height) / 2));
            cx += inFt.Width + 9;

            dc.DrawRectangle(ThemeTokens.BrushOf(ThemeTokens.HairlineStrong), null, new Rect(cx, py + 8, 1, 18));
            cx += 8;

            var cRect = new Rect(cx, py + 6, cancelW, 22);
            dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(22, 128, 128, 128)), null, cRect, 11, 11);
            dc.DrawText(cancelFt, new Point(cRect.Left + 9, cRect.Top + (22 - cancelFt.Height) / 2));
            cx += cancelW + 6;

            var nRect = new Rect(cx, py + 6, nowW, 22);
            dc.DrawRoundedRectangle(ThemeTokens.BrushOf(ThemeTokens.CanopySoft), null, nRect, 11, 11);
            dc.DrawText(nowFt, new Point(nRect.Left + 9, nRect.Top + (22 - nowFt.Height) / 2));

            CancelButtonRect = cRect;
            NowButtonRect = nRect;
            InteractivePillScreenRect = new Rect(pillRect.Left + OriginX, pillRect.Top + OriginY, pillRect.Width, pillRect.Height);
        }

        private void DrawScreenItem(DrawingContext dc, DrawCommandSpec d, double now)
        {
            double age = now - d.CreatedAt;
            double fadeOut = d.Keep ? 1.0 : Math.Max(0.0, Math.Min(1.0, (d.Duration + 0.8 - age) / 0.8));
            double fadeIn = Math.Max(0.0, Math.Min(1.0, age / 0.15));
            double alpha = fadeIn * fadeOut;
            if (alpha <= 0.02) return;

            Color baseCol = ThemeTokens.ResolveDrawColor(d.ColorSpec);
            byte aByte = (byte)Math.Round(baseCol.A * alpha);
            Color col = Color.FromArgb(aByte, baseCol.R, baseCol.G, baseCol.B);
            var strokeBrush = new SolidColorBrush(col);
            var pen = new Pen(strokeBrush, d.Width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            var haloPen = new Pen(new SolidColorBrush(Color.FromArgb((byte)Math.Round(75 * alpha), 0, 0, 0)), d.Width + 2.5)
            {
                StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round
            };

            Rect lr = new Rect(d.ScreenRect.Left - OriginX, d.ScreenRect.Top - OriginY, Math.Max(4, d.ScreenRect.Width), Math.Max(4, d.ScreenRect.Height));
            Point la = Local(d.Anchor.X, d.Anchor.Y);

            switch (d.Shape)
            {
                case "box":
                case "highlight":
                    dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb((byte)Math.Round(28 * alpha), baseCol.R, baseCol.G, baseCol.B)), haloPen, lr, 7, 7);
                    dc.DrawRoundedRectangle(null, pen, lr, 7, 7);
                    if (!string.IsNullOrEmpty(d.Text))
                        DrawMarkedPill(dc, d.Text, new Point(lr.Right + 8, lr.Top), col, alpha);
                    DismissableDrawScreenRects[d.Id] = new Rect(d.ScreenRect.Left - 4, d.ScreenRect.Top - 4, d.ScreenRect.Width + 8, 16);
                    break;

                case "circle":
                case "ellipse":
                    Point ec = new Point(lr.Left + lr.Width / 2, lr.Top + lr.Height / 2);
                    dc.DrawEllipse(null, haloPen, ec, lr.Width / 2, lr.Height / 2);
                    dc.DrawEllipse(null, pen, ec, lr.Width / 2, lr.Height / 2);
                    if (!string.IsNullOrEmpty(d.Text))
                        DrawMarkedPill(dc, d.Text, new Point(lr.Right + 8, ec.Y - 12), col, alpha);
                    DismissableDrawScreenRects[d.Id] = new Rect(d.ScreenRect.Left, d.ScreenRect.Top, d.ScreenRect.Width, 18);
                    break;

                case "line":
                case "arrow":
                case "stroke":
                case "pen":
                case "marker":
                    Point p1 = Local(d.StartPoint.X, d.StartPoint.Y);
                    Point p2 = Local(d.EndPoint.X, d.EndPoint.Y);
                    if (d.Shape == "marker")
                    {
                        var mPen = new Pen(new SolidColorBrush(Color.FromArgb((byte)Math.Round(95 * alpha), baseCol.R, baseCol.G, baseCol.B)), 16)
                        {
                            StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round
                        };
                        dc.DrawLine(mPen, p1, p2);
                    }
                    else
                    {
                        dc.DrawLine(haloPen, p1, p2);
                        dc.DrawLine(pen, p1, p2);
                        if (d.Shape == "arrow")
                        {
                            double ang = Math.Atan2(p2.Y - p1.Y, p2.X - p1.X);
                            double head = 13.0;
                            Point c1 = new Point(p2.X - Math.Cos(ang - Math.PI / 7) * head, p2.Y - Math.Sin(ang - Math.PI / 7) * head);
                            Point c2 = new Point(p2.X - Math.Cos(ang + Math.PI / 7) * head, p2.Y - Math.Sin(ang + Math.PI / 7) * head);
                            var g = new StreamGeometry();
                            using (var ctx = g.Open())
                            {
                                ctx.BeginFigure(p2, true, true);
                                ctx.LineTo(c1, true, true);
                                ctx.LineTo(c2, true, true);
                            }
                            dc.DrawGeometry(strokeBrush, null, g);
                        }
                    }
                    if (!string.IsNullOrEmpty(d.Text))
                        DrawMarkedPill(dc, d.Text, new Point(p1.X, p1.Y - 28), col, alpha);
                    break;

                case "step":
                    dc.DrawEllipse(strokeBrush, new Pen(Brushes.White, 2.0), la, 13, 13);
                    var sft = MakeText(d.StepNumber.ToString(), 12.5, FontWeights.Bold, Brushes.White);
                    dc.DrawText(sft, new Point(la.X - sft.Width / 2, la.Y - sft.Height / 2));
                    if (!string.IsNullOrEmpty(d.Text))
                        DrawMarkedPill(dc, d.Text, new Point(la.X + 18, la.Y - 12), col, alpha);
                    DismissableDrawScreenRects[d.Id] = new Rect(d.Anchor.X - 14, d.Anchor.Y - 14, 28, 28);
                    break;

                case "label":
                case "text":
                    Rect pr = DrawMarkedPill(dc, d.Text ?? "Freefall", la, col, alpha);
                    DismissableDrawScreenRects[d.Id] = new Rect(pr.Left + OriginX, pr.Top + OriginY, pr.Width, pr.Height);
                    break;

                case "card":
                case "answer":
                    DrawAnswerOrNoteCard(dc, d, la, col, alpha);
                    break;
            }
        }

        private Rect DrawMarkedPill(DrawingContext dc, string text, Point topLeft, Color col, double alpha)
        {
            var ft = MakeText(text, 12.0, FontWeights.SemiBold, Brushes.White, maxWidth: 280);
            double w = 8 + 14 + 6 + ft.Width + 12;
            double h = Math.Max(24, ft.Height + 8);
            double x = Math.Max(6, Math.Min(ActualWidth - w - 6, topLeft.X));
            double y = Math.Max(6, Math.Min(ActualHeight - h - 6, topLeft.Y));
            var r = new Rect(x, y, w, h);

            dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb((byte)Math.Round(55 * alpha), 0, 0, 0)), null, new Rect(x, y + 2, w, h), h / 2, h / 2);
            dc.DrawRoundedRectangle(new SolidColorBrush(col), new Pen(Brushes.White, 1.0), r, h / 2, h / 2);

            // Freefall "F" mark disc so no drawn label passes for system UI
            Point disc = new Point(x + 15, y + h / 2);
            dc.DrawEllipse(Brushes.White, null, disc, 7, 7);
            var fMark = MakeText("F", 9.5, FontWeights.Heavy, new SolidColorBrush(col));
            dc.DrawText(fMark, new Point(disc.X - fMark.Width / 2, disc.Y - fMark.Height / 2));

            dc.DrawText(ft, new Point(x + 27, y + (h - ft.Height) / 2));
            return r;
        }

        private void DrawAnswerOrNoteCard(DrawingContext dc, DrawCommandSpec d, Point anchor, Color accent, double alpha)
        {
            double maxW = d.Shape == "answer" ? 360 : 250;
            var headerFt = MakeText("Freefall  ·  Click to dismiss", 11.0, FontWeights.SemiBold, ThemeTokens.BrushOf(ThemeTokens.Ink2));
            var bodyFt = MakeText(d.Text ?? "", 12.5, FontWeights.Normal, ThemeTokens.BrushOf(ThemeTokens.Ink), maxWidth: maxW - 28);

            double cw = Math.Max(180, Math.Min(maxW, Math.Max(headerFt.Width, bodyFt.Width) + 30));
            double ch = 12 + headerFt.Height + 6 + bodyFt.Height + 14;
            double cx = Math.Max(12, Math.Min(ActualWidth - cw - 12, anchor.X));
            double cy = Math.Max(12, Math.Min(ActualHeight - ch - 12, anchor.Y));
            var r = new Rect(cx, cy, cw, ch);

            dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb((byte)Math.Round(55 * alpha), 0, 0, 0)), null, new Rect(cx, cy + 5, cw, ch), 12, 12);
            dc.DrawRoundedRectangle(ThemeTokens.BrushOf(ThemeTokens.Surface), new Pen(ThemeTokens.BrushOf(ThemeTokens.HairlineStrong), 1.0), r, 12, 12);
            dc.DrawRoundedRectangle(new SolidColorBrush(accent), null, new Rect(cx + 4, cy + 10, 3.5, ch - 20), 2, 2);

            dc.DrawText(headerFt, new Point(cx + 14, cy + 10));
            dc.DrawText(bodyFt, new Point(cx + 14, cy + 14 + headerFt.Height));

            DismissableDrawScreenRects[d.Id] = new Rect(cx + OriginX, cy + OriginY, cw, ch);
        }

        private static FormattedText MakeText(string text, double size, FontWeight weight, Brush brush, double maxWidth = 500)
        {
            var ft = new FormattedText(
                text ?? "",
                CultureInfo.CurrentUICulture,
                FlowDirection.LeftToRight,
                new Typeface(ThemeTokens.UiFont, FontStyles.Normal, weight, FontStretches.Normal),
                size,
                brush,
                1.0);
            ft.MaxTextWidth = maxWidth;
            return ft;
        }
    }

    /// Transparent per-virtual-screen overlay window controller with dynamic click-through (`WS_EX_TRANSPARENT`)
    /// and `SetWindowDisplayAffinity(WDA_EXCLUDEFROMCAPTURE)` so screen capture hides Freefall unless opted in.
    public sealed class WindowsOverlayController : IDisposable
    {
        private readonly FreefallAppState _app;
        private Window _window;
        private OverlayCanvas _canvas;
        private DispatcherTimer _timer;
        private IntPtr _hwnd;
        private bool _currentlyClickThrough = true;

        public WindowsOverlayController(FreefallAppState app)
        {
            _app = app;
            _app.OnCaptureAffinityChanged = ApplyCaptureExclusion;
        }

        public void Show()
        {
            if (_window != null) return;

            int vx = Win32Native.GetSystemMetrics(76);
            int vy = Win32Native.GetSystemMetrics(77);
            int vw = Math.Max(800, Win32Native.GetSystemMetrics(78));
            int vh = Math.Max(600, Win32Native.GetSystemMetrics(79));

            _canvas = new OverlayCanvas(_app, _app.Buddy, vx, vy);
            _window = new Window
            {
                Title = "Freefall Overlay",
                WindowStyle = WindowStyle.None,
                AllowsTransparency = true,
                Background = Brushes.Transparent,
                Topmost = true,
                ShowInTaskbar = false,
                ShowActivated = false,
                ResizeMode = ResizeMode.NoResize,
                Left = vx,
                Top = vy,
                Width = vw,
                Height = vh,
                Content = _canvas
            };

            _window.SourceInitialized += (s, e) =>
            {
                _hwnd = new WindowInteropHelper(_window).Handle;
                int ex = Win32Native.GetWindowLong(_hwnd, Win32Native.GWL_EXSTYLE);
                ex |= Win32Native.WS_EX_LAYERED | Win32Native.WS_EX_TRANSPARENT | Win32Native.WS_EX_TOOLWINDOW | Win32Native.WS_EX_NOACTIVATE;
                Win32Native.SetWindowLong(_hwnd, Win32Native.GWL_EXSTYLE, ex);
                _currentlyClickThrough = true;
                ApplyCaptureExclusion();
            };

            _window.Show();

            _timer = new DispatcherTimer(DispatcherPriority.Render, _app.UiDispatcher)
            {
                Interval = TimeSpan.FromMilliseconds(16) // ~60 FPS
            };
            _timer.Tick += OnFrameTick;
            _timer.Start();
        }

        public void ApplyCaptureExclusion()
        {
            if (_hwnd == IntPtr.Zero) return;
            // When LetModelSeeFreefall is false (default), hide overlay from screen capture (WDA_EXCLUDEFROMCAPTURE = 0x11)
            bool visibleInCapture = _app.LetModelSeeFreefall || (_app.DrawingOn && _app.DrawingsVisible && _app.Buddy.Drawings.Count > 0);
            try
            {
                Win32Native.SetWindowDisplayAffinity(_hwnd, visibleInCapture ? Win32Native.WDA_NONE : Win32Native.WDA_EXCLUDEFROMCAPTURE);
            }
            catch { }
        }

        private void OnFrameTick(object sender, EventArgs e)
        {
            _app.Buddy.AdvanceFrame();
            _canvas.InvalidateVisual();

            if (_hwnd != IntPtr.Zero)
            {
                var ptr = Win32Native.SafeCursorPosition();
                var wpfPt = new Point(ptr.X, ptr.Y);
                bool overInteractive = false;

                if (_canvas.InteractivePillScreenRect.HasValue)
                {
                    Rect r = _canvas.InteractivePillScreenRect.Value;
                    r.Inflate(4, 4);
                    if (r.Contains(wpfPt)) overInteractive = true;
                }
                if (!overInteractive && _canvas.DismissableDrawScreenRects.Count > 0)
                {
                    foreach (var dr in _canvas.DismissableDrawScreenRects.Values)
                    {
                        if (dr.Contains(wpfPt)) { overInteractive = true; break; }
                    }
                }

                bool wantClickThrough = !overInteractive;
                if (wantClickThrough != _currentlyClickThrough)
                {
                    int ex = Win32Native.GetWindowLong(_hwnd, Win32Native.GWL_EXSTYLE);
                    if (wantClickThrough) ex |= Win32Native.WS_EX_TRANSPARENT;
                    else ex &= ~Win32Native.WS_EX_TRANSPARENT;
                    Win32Native.SetWindowLong(_hwnd, Win32Native.GWL_EXSTYLE, ex);
                    _currentlyClickThrough = wantClickThrough;
                }
            }
        }

        public void Hide()
        {
            if (_timer != null) { _timer.Stop(); _timer = null; }
            if (_window != null) { _window.Close(); _window = null; }
        }

        public void Dispose() { Hide(); }
    }
}
