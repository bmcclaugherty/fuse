using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Win32;

namespace Fuse;

sealed class Settings
{
    public int Distance { get; set; }=44;
    public int Gap { get; set; }=10;
    public string[] Excluded { get; set; }=[];
    public bool CheckForUpdates { get; set; }=true;
    [JsonIgnore] public HashSet<int> Only { get; }=[];
    static string FileName => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Fuse","settings.json");
    public static Settings Load()
    {
        try
        {
            var p=JsonSerializer.Deserialize<Settings>(File.ReadAllText(FileName))!;
            p.Gap=Math.Clamp(p.Gap,6,22);
            p.Distance=Math.Clamp(p.Distance,22,90);
            p.Excluded??=[];
            return p;
        }
        catch { return new(); }
    }
    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FileName)!);
        File.WriteAllText(FileName,JsonSerializer.Serialize(this));
    }
}

sealed class Preferences : Form
{
    const string Key=@"Software\Microsoft\Windows\CurrentVersion\Run";
    public Preferences(Settings prefs, Icon icon)
    {
        Text="Fuse  /  Preferences";
        Icon=icon;
        AutoScaleMode=AutoScaleMode.Dpi;
        AutoScaleDimensions=new(96,96);
        ClientSize=new(460,588);
        FormBorderStyle=FormBorderStyle.FixedDialog;
        StartPosition=FormStartPosition.CenterScreen;
        MaximizeBox=MinimizeBox=false;
        bool dark=(int?)Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1)==0;
        BackColor=dark ? Color.FromArgb(20,29,39) : Color.FromArgb(244,248,249);
        ForeColor=dark ? Color.WhiteSmoke : Color.FromArgb(23,38,49);
        Font=new("Segoe UI",10);
        void LabelAt(string s,int y,int size=10,bool bold=false)
        {
            Controls.Add(new Label{Text=s,Location=new(26,y),AutoSize=true,Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular)});
        }
        NumericUpDown Field(string text,int y,int min,int max,int value)
        {
            LabelAt(text,y+3);
            var field=new NumericUpDown{Location=new(338,y),Size=new(94,28),Minimum=min,Maximum=max,Value=value};
            Controls.Add(field);
            return field;
        }
        LabelAt("Fuse",19,21,true);
        LabelAt("Drag windows close together. Release when they glow.",69);
        LabelAt("Drag a divider to resize or a title bar to move the group.",94);
        LabelAt("Ctrl + drag detaches. Shift + drag skips snapping.",119);
        var reach=Field("Magnetic distance (logical pixels)",171,22,90,prefs.Distance);
        var gap=Field("Gap for new groups (logical pixels)",214,6,22,prefs.Gap);
        LabelAt("Excluded apps",267,10,true);
        LabelAt("Enter process names separated by commas.",292);
        var apps=new TextBox{Location=new(26,322),Size=new(406,29),Text=string.Join(", ",prefs.Excluded),PlaceholderText="Example: Teams, Photoshop"};
        using var key=Registry.CurrentUser.OpenSubKey(Key);
        var startup=new CheckBox{Text="Start Fuse when I sign in",Checked=key?.GetValue("Fuse")!=null,Location=new(26,376),AutoSize=true};
        var checks=new CheckBox{Text="Check GitHub for updates daily",Checked=prefs.CheckForUpdates,Location=new(26,414),AutoSize=true};
        Controls.Add(checks);
        LabelAt($"Fuse {ReleaseFeed.Current}   ·   You choose when to download and install.",455,9);
        var save=new Button{Text="Save changes",Location=new(280,519),Size=new(152,42),BackColor=Color.FromArgb(120,238,211),ForeColor=Color.FromArgb(10,39,41),FlatStyle=FlatStyle.Flat};
        save.FlatAppearance.BorderSize=0;
        var cancel=new Button{Text="Cancel",Location=new(172,519),Size=new(96,42),FlatStyle=FlatStyle.Flat,DialogResult=DialogResult.Cancel};
        cancel.FlatAppearance.BorderSize=0;
        Controls.AddRange([apps,startup,cancel,save]);
        AcceptButton=save; CancelButton=cancel;
        save.Click+=(_,_)=>{
            try
            {
                using var run=Registry.CurrentUser.CreateSubKey(Key);
                if(startup.Checked) run.SetValue("Fuse","\""+Environment.ProcessPath+"\"");
                else if(run.GetValue("Fuse") is string old && old.Trim('"').EndsWith("Fuse.exe",StringComparison.OrdinalIgnoreCase)) run.DeleteValue("Fuse",false);
                prefs.Distance=(int)reach.Value;
                prefs.Gap=(int)gap.Value;
                prefs.Excluded=apps.Text.Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries)
                    .Select(s=>s.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)?s[..^4]:s).ToArray();
                bool previous=prefs.CheckForUpdates;
                prefs.CheckForUpdates=checks.Checked;
                try { prefs.Save(); }
                catch { prefs.CheckForUpdates=previous; throw; }
                Close();
            }
            catch(Exception e) {MessageBox.Show(e.Message,"Unable to save");}
        };
    }
}

sealed class Tray : ApplicationContext
{
    readonly NotifyIcon tray;
    readonly Manager manager;
    readonly WorkspaceController workspaces;
    readonly ContextMenuStrip menu=new();
    readonly UpdateController updates;
    Preferences? dialog;
    public Tray(Settings prefs, bool openWorkspaces)
    {
        var icon=Icon.ExtractAssociatedIcon(Environment.ProcessPath!)!;
        tray=new(){Icon=icon,Text="Fuse • Magnetic window groups",ContextMenuStrip=menu,Visible=true};
        manager=new(prefs,s=>tray.ShowBalloonTip(3000,"Fuse",s,ToolTipIcon.Info));
        workspaces=new(manager,icon,prefs,s=>tray.ShowBalloonTip(3500,"Fuse",s,ToolTipIcon.Info));
        void Open()
        {
            if(dialog is { IsDisposed:false }) {dialog.Activate(); return;}
            dialog=new(prefs,icon);
            dialog.FormClosed+=(_,_)=>updates!.SetEnabled(prefs.CheckForUpdates);
            dialog.Show();
            dialog.Activate();
        }
        tray.DoubleClick+=(_,_)=>Open();
        var status=menu.Items.Add("Fuse");
        status.Enabled=false;
        menu.Items.Add(new ToolStripSeparator());
        var save=menu.Items.Add("Save workspace…",null,(_,_)=>workspaces.Open(true));
        var restore=new ToolStripMenuItem("Restore workspace");
        menu.Items.Add(restore);
        menu.Items.Add("Workspaces…",null,(_,_)=>workspaces.Open());
        var stop=menu.Items.Add("Cancel startup restore",null,(_,_)=>workspaces.StopWaiting());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Preferences…",null,(_,_)=>Open());
        updates=new(menu,icon,prefs.CheckForUpdates,prefs.Only.Count!=0,
            ()=>!manager.Busy && !workspaces.Waiting && !menu.Visible && !Win.Down(1) &&
                !Application.OpenForms.Cast<Form>().Any(f=>f.Visible && f is not Glass));
        var pause=menu.Items.Add("Pause and release groups",null,(_,_)=>{ workspaces.StopWaiting(); manager.Pause(!manager.Paused); });
        var release=menu.Items.Add("Ungroup all",null,(_,_)=>manager.Release());
        menu.Opening+=(_,_)=>{
            status.Text=manager.Paused?"Fuse   •   Paused":$"Fuse   •   {manager.Count} active group{(manager.Count==1?"":"s")}";
            save.Enabled=manager.Count>0 && !manager.Busy && workspaces.Available;
            stop.Visible=workspaces.Waiting;
            pause.Enabled=!manager.ApplyingWorkspace;
            release.Enabled=manager.Count>0 && !manager.ApplyingWorkspace;
            restore.Enabled=!manager.Paused && !manager.Busy && workspaces.Library.Items.Length>0;
            while(restore.DropDownItems.Count>0) restore.DropDownItems[0].Dispose();
            foreach(var workspace in workspaces.Library.Items)
                restore.DropDownItems.Add(workspace.Name.Replace("&","&&"),null,async (_,_)=>await workspaces.Restore(workspace,null));
            pause.Text=manager.Paused?"Resume":"Pause and release groups";
        };
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit Fuse",null,(_,_)=>ExitThread());
        if(openWorkspaces) workspaces.Open();
        else if(prefs.Only.Count==0 && workspaces.Available && !workspaces.Waiting)
            tray.ShowBalloonTip(3500,"Fuse is ready","Drag windows together to group them. Right-click the tray icon to save a workspace.",ToolTipIcon.Info);
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing) {updates.Dispose(); workspaces.Dispose(); manager.Dispose(); tray.Visible=false; tray.Dispose(); menu.Dispose(); dialog?.Dispose();}
        base.Dispose(disposing);
    }
}
static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        using var mutex=new Mutex(true,@"Local\Fuse.WindowGroups.1",out bool first);
        if(!first) { MessageBox.Show("Fuse is already running in the notification area.","Fuse"); return; }
        var prefs=Settings.Load();
        bool openWorkspaces=args.Contains("--workspaces");
        args=args.Where(s=>s!="--workspaces").ToArray();
        if(args.Length>1 && args[0]=="--only-pids")
        {
            prefs=new();
            foreach(var id in args.Skip(1)) prefs.Only.Add(int.Parse(id));
        }
        using var tray = new Tray(prefs,openWorkspaces);
        Application.Run(tray);
    }
}
