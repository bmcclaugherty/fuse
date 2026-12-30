using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Fuse;

class Glass(bool passive) : Form
{
    [StructLayout(LayoutKind.Sequential, Pack=1)]
    struct Blend { public byte Op, Flags, Alpha, Format; }
    [DllImport("user32")] static extern bool UpdateLayeredWindow(nint h,nint dst,ref Point pos,ref Size size,nint src,ref Point origin,uint key,ref Blend blend,uint flags);
    [DllImport("gdi32")] static extern nint CreateCompatibleDC(nint h);
    [DllImport("gdi32")] static extern nint SelectObject(nint dc,nint obj);
    [DllImport("gdi32")] static extern bool DeleteDC(nint dc);
    [DllImport("gdi32")] static extern bool DeleteObject(nint obj);
    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x08080088 | (passive ? 0x20 : 0);
            cp.Style = unchecked((int)0x80000000);
            return cp;
        }
    }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x21) { m.Result = 3; return; }
        base.WndProc(ref m);
    }
    protected void Draw(Rectangle b, Action<Graphics> paint)
    {
        if (b.Width < 1 || b.Height < 1 || (long)b.Width*b.Height > 48000000) { Hide(); return; }
        using var bm = new Bitmap(b.Width,b.Height,PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(bm))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            paint(g);
        }
        if (!Visible)
        {
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            FormBorderStyle = FormBorderStyle.None;
            Bounds = b;
            Show();
        }
        var dc = CreateCompatibleDC(0);
        var obj = bm.GetHbitmap(Color.FromArgb(0));
        var prev = SelectObject(dc,obj);
        try
        {
            var p = b.Location;
            var origin = Point.Empty;
            var size = b.Size;
            var blend = new Blend { Alpha=255, Format=1 };
            UpdateLayeredWindow(Handle,0,ref p,ref size,dc,ref origin,0,ref blend,2);
        }
        finally { SelectObject(dc,prev); DeleteObject(obj); DeleteDC(dc); }
    }
    protected static GraphicsPath Round(RectangleF b,float radius)
    {
        var path = new GraphicsPath();
        float d = Math.Min(2*radius,Math.Min(b.Width,b.Height));
        path.AddArc(b.X,b.Y,d,d,180,90);
        path.AddArc(b.Right-d,b.Y,d,d,270,90);
        path.AddArc(b.Right-d,b.Bottom-d,d,d,0,90);
        path.AddArc(b.X,b.Bottom-d,d,d,90,90);
        path.CloseFigure();
        return path;
    }
}

sealed class Preview() : Glass(true)
{
    (Rectangle,Rectangle,Edge) last;
    public void Connect(Rectangle a,Rectangle b, Edge edge, float scale)
    {
        if (Visible && last == (a,b,edge)) return;
        last = (a,b,edge);
        var area = Rectangle.Union(a,b);
        int pad = (int)(10*scale);
        area.Inflate(pad,pad);
        a.Offset(-area.X,-area.Y);
        b.Offset(-area.X,-area.Y);
        Draw(area, g => {
            using var gradient = new LinearGradientBrush(new Rectangle(Point.Empty,area.Size),
                Color.FromArgb(255,174,255,230), Color.FromArgb(245,125,205,255),45);
            foreach(var r in new[]{a,b})
            {
                using var curve = Round(r,9*scale);
                for (int i=4;i>=1;i--)
                {
                    using var glow = new Pen(Color.FromArgb(12*i,84,245,224),i*3*scale);
                    g.DrawPath(glow,curve);
                }
                using var line = new Pen(gradient,2.6f*scale);
                g.DrawPath(line,curve);
            }
            if (edge is Edge.Left or Edge.Top) (a,b)=(b,a);
            bool across = edge is Edge.Right or Edge.Left;
            float start = across ? a.Right : a.Bottom, end = across ? b.Left : b.Top;
            float lo = across ? Math.Max(a.Top,b.Top) : Math.Max(a.Left,b.Left);
            float hi = across ? Math.Min(a.Bottom,b.Bottom) : Math.Min(a.Right,b.Right);
            float center = (lo+hi)/2;
            float r0 = Math.Min((hi-lo)*.42f, 76*scale);
            float waist = r0*Math.Clamp(.8f-(end-start)/(90*scale),.16f,.78f);
            if(end <= start || r0 < 4) return;
            PointF At(float u, float v) => across ? new(u,center+v) : new(center+v,u);
            float mid=(start+end)/2;
            using var path = new GraphicsPath();
            path.AddBezier(At(start,-r0),At(start,-waist),At(mid-4,-waist),At(mid,-waist));
            path.AddBezier(At(mid,-waist),At(mid+4,-waist),At(end,-waist),At(end,-r0));
            path.AddLine(At(end,-r0),At(end,r0));
            path.AddBezier(At(end,r0),At(end,waist),At(mid+4,waist),At(mid,waist));
            path.AddBezier(At(mid,waist),At(mid-4,waist),At(start,waist),At(start,r0));
            path.CloseFigure();
            using var fill = new SolidBrush(Color.FromArgb(157,96,236,216));
            using var highlight = new Pen(gradient,2*scale);
            g.FillPath(fill,path);
            g.DrawPath(highlight,path);
        });
    }
}

sealed class Grip : Glass
{
    private Rectangle area;
    private bool vertical, hover;
    public Action<Point>? Dragging;
    public Action? Finished;
    public Grip() : base(false) { }
    public void Place(Divider d)
    {
        if (Capture || (Visible && area == d.Bar)) return;
        vertical = d.Pivot.Across;
        Cursor = vertical ? Cursors.SizeWE : Cursors.SizeNS;
        area = d.Bar;
        PaintBar();
    }
    private void PaintBar()
    {
        Draw(area, g => {
            g.Clear(hover ? Color.FromArgb(150,43,157,155) : Color.FromArgb(84,26,58,68));
            float w = area.Width, h = area.Height;
            float length = Math.Min(56, (vertical ? h : w)*.42f);
            float width = Math.Max(3,(vertical?w:h)*.38f);
            float x = vertical ? width : length, y = vertical ? length : width;
            using var path = Round(new((w-x)/2,(h-y)/2,x,y),width/2);
            using var ink = new SolidBrush(hover ? Color.White : Color.FromArgb(235,144,245,223));
            g.FillPath(ink,path);
        });
    }
    protected override void OnMouseEnter(EventArgs e) { hover=true; PaintBar(); }
    protected override void OnMouseLeave(EventArgs e) { hover=false; if(!Capture) PaintBar(); }
    protected override void OnMouseDown(MouseEventArgs e) { if(e.Button == MouseButtons.Left) Capture=true; }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (Capture && Win.Down(1)) Dragging?.Invoke(Cursor.Position);
    }
    public void Follow(Rectangle b) { area=b; Location=b.Location; }
    protected override void OnMouseUp(MouseEventArgs e) { Capture=false; }
    protected override void OnMouseCaptureChanged(EventArgs e) { if(!Capture) Finished?.Invoke(); }
}
