using System;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;

namespace FreeClicks {
    internal class Marker : Form {
        [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr window, ref Point p);
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr window, uint flags);
        readonly Timer clock = new Timer { Interval = 40 };
        readonly IntPtr window;
        readonly Point point;
        readonly string agent;
        readonly Color color;
        readonly bool clicked;
        readonly DateTime start = DateTime.UtcNow;

        internal Marker(IntPtr target, Point xy, string name, bool click) {
            window = target;
            point = xy;
            agent = name;
            clicked = click;
            var colors = new [] { Color.MediumSpringGreen, Color.DeepSkyBlue, Color.Gold, Color.Salmon, Color.Plum };
            color = colors[(name.GetHashCode() & int.MaxValue) % colors.Length];
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            BackColor = TransparencyKey = Color.Fuchsia;
            Size = new Size(220,62);
            clock.Tick += delegate { Track(); };
            clock.Start();
            Track();
        }
        protected override CreateParams CreateParams {
            get {
                var p = base.CreateParams;
                p.ExStyle |= 0x080800A0; // no activation, layered, tool window, mouse transparent
                return p;
            }
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        void Track() {
            Point p = point;
            if ((DateTime.UtcNow-start).TotalSeconds > 2 || !ClientToScreen(window, ref p)) { Dispose(); return; }
            if (GetAncestor(WindowFromPoint(p),2) != window) { Hide(); return; }
            Location = new Point(p.X-12,p.Y-12);
            if (!Visible) Show();
        }
        protected override void OnPaint(PaintEventArgs e) {
            var g = e.Graphics;
            using (var brush = new SolidBrush(color))
            using (var pen = new Pen(color,2))
            using (var font = new Font("Segoe UI",10,FontStyle.Bold)) {
                if (clicked) g.DrawEllipse(pen,2,2,20,20);
                var arrow = new [] {new Point(12,12),new Point(15,35),new Point(21,28),new Point(33,27)};
                g.FillPolygon(brush,arrow);
                g.DrawPolygon(Pens.Black,arrow);
                g.FillRectangle(brush,27,30,g.MeasureString(agent,font).Width+10,23);
                g.DrawString(agent,font,Brushes.Black,32,32);
            }
        }
        protected override void Dispose(bool disposing) {
            if (disposing) clock.Dispose();
            base.Dispose(disposing);
        }
    }
}
