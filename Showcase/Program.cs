using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        int x=int.Parse(args[0]),y=int.Parse(args[1]);
        if(args.Length==3) {Application.Run(new Sample(int.Parse(args[2]),new(x,y,550,410)));return;}
        var back=new Sample(0,new(x,y,1680,1080));
        back.Shown+=(_,_)=>{
            new Sample(1,new(x+120,y+158,720,415)).Show();
            new Sample(2,new(x+1100,y+200,410,325)).Show();
            new Sample(3,new(x+1050,y+602,465,285)).Show();
        };
        Application.Run(back);
    }
}

sealed class Sample : Form
{
    readonly int mode;
    int step;
    static readonly string[] Titles=["Fuse / Studio","Fieldnotes   –   Madeira","Trip checklist","Contact sheet"];
    static readonly string[] Steps=["Drag one window near another","Drop below to stack a third window","Resize both columns with one divider","Adjust just the right-hand stack","Move the whole group by any title bar","Minimize one window to minimize all three","Restore the group with one window","Hold Ctrl and drag to detach"];
    public Sample(int mode,Rectangle box)
    {
        this.mode=mode;
        Text=Titles[mode];
        StartPosition=FormStartPosition.Manual;
        AutoScaleMode=AutoScaleMode.None;
        ShowIcon=false;
        if(mode==0) FormBorderStyle=FormBorderStyle.None;
        else MinimumSize=new(310,190);
        DoubleBuffered=true;
        ResizeRedraw=true;
        Bounds=box;
    }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg==0x8051) {step=(int)m.WParam; Invalidate(new Rectangle(0,905,1680,175)); return;}
        base.WndProc(ref m);
    }
    static Color C(string s)=>ColorTranslator.FromHtml("#"+s);
    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g=e.Graphics;
        int w=ClientSize.Width, h=ClientSize.Height;
        g.TextRenderingHint=TextRenderingHint.ClearTypeGridFit;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        void TextAt(string s,int x,int y,int size,string color="172C34",bool bold=false,string face="Segoe UI")
        {
            using var brush=new SolidBrush(C(color));
            using var font=new Font(face,size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
            g.DrawString(s,font,brush,x,y);
        }
        void Rect(int x,int y,int width,int height,string color)
        {
            using var b=new SolidBrush(C(color));
            g.FillRectangle(b,x,y,width,height);
        }
        void Art(int x,int y,int width,int height,int variant)
        {
            string[][] palette=[
                ["83CDD0","FFE1AE","FDF2C5","628D91","326675","184151"],
                ["F99979","FFDB90","FFF6C8","D16E5A","863F4D","382E45"],
                ["7F91D1","F7C0BA","FFE7C6","8677B2","494E91","252957"],
                ["78C49F","F1E6AD","FEFAC5","76AD8A","398173","135957"]];
            var p=palette[variant%4];
            var save=g.Save();
            g.SetClip(new Rectangle(x,y,width,height));
            using var sky=new LinearGradientBrush(new Rectangle(x,y,width,height),C(p[0]),C(p[1]),90);
            g.FillRectangle(sky,x,y,width,height);
            using var sun=new SolidBrush(C(p[2]));
            float radius=height*.19f;
            g.FillEllipse(sun,x+width*(variant%2==0?.72f:.29f)-radius,y+height*.32f-radius,radius*2,radius*2);
            for(int layer=0;layer<3;layer++)
            {
                var pts=new List<PointF>{new(x,y+height)};
                for(int i=0;i<=120;i++)
                {
                    double u=i/120.0;
                    var z=u*9+layer*3.6+variant*4;
                    var v=.52+layer*.17+Math.Sin(z)*.14+Math.Sin(2*z+4)*.05+Math.Sin(5*z)*.018+Math.Sin(z*11)*.01;
                    pts.Add(new(x+(float)u*width,y+(float)v*height));
                }
                pts.Add(new(x+width,y+height));
                using var mountain=new SolidBrush(C(p[layer+3]));
                g.FillPolygon(mountain,pts.ToArray());
            }
            g.Restore(save);
        }
        switch(mode)
        {
            case 0:
                using (var bg=new LinearGradientBrush(ClientRectangle,C("142C3B"),C("101424"),55)) g.FillRectangle(bg,ClientRectangle);
                Rect(83,55,20,38,"7FF4D1"); Rect(107,55,17,17,"A6F8EF"); Rect(107,76,17,17,"75BEFF");
                TextAt("Fuse",136,42,44,"F5F8FB",true);
                TextAt("WINDOW GROUPS     /     WINDOWS 11",1195,62,19,"ADC1D1",true);
                Rect(82,939,1516,1,"3A4759");
                TextAt($"0{step+1}   /   08",80,982,25,"7FF4D1",true);
                TextAt(Steps[step],253,969,40,"F9FCFF",true);
                for(int i=0;i<8;i++) Rect(1302+i*38,997,30,6,i<=step?"75EDD3":"35455A");
                break;
            case 1:
                g.Clear(C("FAF8F1"));
                int photo=Math.Clamp(h/3,95,240);
                Art(0,0,w,photo,0);
                TextAt("FIELD JOURNAL     /     PORTUGAL",32,photo+24,15,"31746E",true);
                TextAt("A week in Madeira",29,photo+54,Math.Min(46,w/10),"182F36",false,"Georgia");
                using(var f=new Font("Georgia",21,FontStyle.Regular,GraphicsUnit.Pixel))
                using(var ink=new SolidBrush(C("41515A")))
                {
                    g.DrawString("We took the early ferry across the bay. By the time we reached the trailhead, the first light had turned the water silver.\n\nAbove the clouds\n\nThe path climbs along the ridge between two peaks. Every turn opens onto a new view of the Atlantic, framed by cliffs and banks of wildflowers.\n\nOn the way down, we stopped for coffee in a village tucked between the hills.",f,ink,new RectangleF(33,photo+125,w-66,Math.Max(0,h-photo-135)),new StringFormat{FormatFlags=StringFormatFlags.LineLimit,Trimming=StringTrimming.Word});
                }
                break;
            case 2:
                g.Clear(C("173844"));
                TextAt("Before we go",24,19,30,"F8FBFD",true);
                string[] list=["Book the ferry","Download trail maps","Pack the camera","Check the forecast","Meet at the pier","Pick up supplies","Charge spare batteries"];
                for(int i=0;i<list.Length;i++)
                {
                    int y=80+45*i;
                    if(y+28>h) break;
                    using var pen=new Pen(C(i<2?"88F3DA":"7F9AAB"),2);
                    g.DrawEllipse(pen,29,y+3,18,18);
                    if(i<2) {using var brush=new SolidBrush(C("88F3DA"));g.FillEllipse(brush,34,y+8,8,8);}
                    TextAt(list[i],61,y-2,19,i<2?"A6C6CB":"FFFFFF");
                }
                break;
            case 3:
                g.Clear(C("FBFCFF"));
                TextAt("Island studies",18,13,22,"182D39",true);
                TextAt("06",w-49,16,18,"3E7D82",true);
                int size=(w-40)/3;
                int row=Math.Max(64,(h-81)/2);
                for(int i=0;i<6;i++) Art(14+i%3*(size+6),60+i/3*(row+6),size,row,i+1);
                break;
        }
    }
}
