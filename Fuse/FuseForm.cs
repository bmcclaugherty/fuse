using Microsoft.Win32;

namespace Fuse;

class FuseForm : Form
{
    protected readonly Color Muted, Accent, Surface;
    protected FuseForm(string title, Icon icon, int width, int height)
    {
        bool dark = (int?)Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1)==0;
        Text = title;
        Icon = icon;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleDimensions = new SizeF(96,96);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new("Segoe UI",10);
        ClientSize = new(width,height);
        BackColor = dark ? Color.FromArgb(20,29,39) : Color.FromArgb(244,248,249);
        ForeColor = dark ? Color.WhiteSmoke : Color.FromArgb(23,38,49);
        Muted = dark ? Color.FromArgb(181,201,215) : Color.FromArgb(65,87,103);
        Accent = dark ? Color.FromArgb(115,238,207) : Color.FromArgb(6,111,96);
        Surface = dark ? Color.FromArgb(35,49,64) : Color.White;
    }

    protected Label Caption(string text, int x, int y, int width, int height, bool heading=false)
    {
        var label = new Label { Text=text, Bounds=new(x,y,width,height), AutoEllipsis=true,
            UseMnemonic=false, ForeColor=heading ? ForeColor : Muted };
        if (heading) label.Font = new("Segoe UI",18,FontStyle.Bold);
        Controls.Add(label);
        return label;
    }

    protected Button ActionButton(string text, int x, int y, int width, EventHandler click, bool primary=false)
    {
        var b = new Button { Text=text, Bounds=new(x,y,width,38), FlatStyle=FlatStyle.Flat,
            BackColor=primary ? Color.FromArgb(115,238,207) : Surface,
            ForeColor=primary ? Color.FromArgb(12,39,41) : ForeColor, Cursor=Cursors.Hand };
        b.FlatAppearance.BorderSize=0;
        b.Click+=click;
        Controls.Add(b);
        return b;
    }
}
