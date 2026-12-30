using Microsoft.Win32;

namespace Fuse;

class WorkspaceForm : Form
{
    protected readonly Color Muted, Accent, Surface;
    protected WorkspaceForm(string title, Icon icon, int width, int height)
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

sealed class WorkspaceName : WorkspaceForm
{
    readonly TextBox input;
    public string Value => input.Text.Trim();
    public WorkspaceName(Icon icon, string? existing) :
        base(existing == null ? "Save workspace" : "Rename workspace",icon,424,161)
    {
        StartPosition=FormStartPosition.CenterParent;
        Caption("Workspace name",22,16,366,24);
        input = new TextBox { Bounds=new(24,44,376,30), MaxLength=64, Text=existing ?? "", PlaceholderText="Design review" };
        Controls.Add(input);
        CancelButton = ActionButton("Cancel",180,98,100,(_,_)=>Close());
        var ok = ActionButton("Save",290,98,110,(_,_)=>DialogResult=DialogResult.OK,true);
        AcceptButton=ok;
        ok.Enabled=Value.Length>0;
        input.TextChanged+=(_,_)=>ok.Enabled=Value.Length>0;
        Shown+=(_,_)=>{ input.SelectAll(); input.Focus(); };
    }
}

sealed class WorkspaceDialog : WorkspaceForm
{
    readonly WorkspaceController controller;
    readonly ComboBox list;
    readonly Button save, update, rename, delete, restore;
    readonly CheckBox startup;
    readonly Label details, current;
    readonly PictureBox preview;
    readonly System.Windows.Forms.Timer refreshTimer = new() { Interval=400 };
    Workspace? Selected => list.SelectedItem as Workspace;
    public WorkspaceDialog(WorkspaceController controller) : base("Fuse  /  Workspaces", controller.Icon, 554, 526)
    {
        this.controller=controller;
        Caption("Workspaces",22,16,330,40,true);
        current=Caption("",24,61,340,27);
        save=ActionButton("Save current…",376,28,152,(_,_)=>SaveNew());
        list=new ComboBox { Bounds=new(26,102,502,32), DropDownStyle=ComboBoxStyle.DropDownList };
        Controls.Add(list);
        preview=new PictureBox { Bounds=new(26,146,502,116), BackColor=Surface };
        preview.Paint+=DrawPreview;
        Controls.Add(preview);
        details=Caption("",24,272,504,48);
        update=ActionButton("Update layout",26,325,148,(_,_)=>Edit("update"));
        rename=ActionButton("Rename…",184,325,122,(_,_)=>Edit("rename"));
        delete=ActionButton("Delete…",416,325,112,(_,_)=>Edit("delete"));
        startup=new CheckBox { Text="Restore this workspace when Fuse starts", Bounds=new(26,381,500,26) };
        Controls.Add(startup);
        startup.Click+=(_,_)=> {
            if (Selected is not { } selected) return;
            TryChange(()=>controller.Commit(controller.Library with { Startup=startup.Checked ? selected.Name : null }));
            ShowSelected();
        };
        Caption("Fuse waits up to two minutes for you to open the apps.",24,408,506,36);
        CancelButton=ActionButton("Close",260,464,100,(_,_)=>Close());
        restore=ActionButton("Restore",372,464,156,async (_,_)=>{
            if (Selected is not { } selected) return;
            Enabled=false;
            try { if (await controller.Restore(selected,this)) Close(); }
            finally { if (!IsDisposed) Enabled=true; }
        },true);
        AcceptButton=restore;
        list.SelectedIndexChanged+=(_,_)=>ShowSelected();
        Reload(controller.Library.Startup);
        refreshTimer.Tick+=(_,_)=>RefreshActions();
        refreshTimer.Start();
        FormClosed+=(_,_)=>refreshTimer.Dispose();
    }

    void RefreshActions()
    {
        var m=controller.Manager;
        string count=m.Count==1 ? "1 active group" : $"{m.Count} active groups";
        current.Text=m.Paused ? "Resume Fuse to save or restore." : count;
        save.Enabled=!m.Paused && !m.Busy && m.Count>0;
        update.Enabled=save.Enabled && Selected!=null;
        restore.Enabled=!m.Paused && !m.Busy && Selected!=null;
    }

    void Reload(string? select)
    {
        list.Items.Clear();
        list.Items.AddRange(controller.Library.Items);
        list.Enabled=list.Items.Count>0;
        if (list.Enabled) list.SelectedItem=controller.Library.Find(select) ?? list.Items[0];
        ShowSelected();
    }

    void ShowSelected()
    {
        var w=Selected;
        rename.Enabled=delete.Enabled=startup.Enabled=w!=null;
        startup.Checked=w!=null && controller.Library.Startup==w.Name;
        details.Text=w==null ? "Drag windows together to group them. Choose Save current to capture all your active groups."
            : $"{w.Groups.Length} group{(w.Groups.Length==1?"":"s")}   ·   {w.Slots().Length} windows   ·   "+
              string.Join(", ",w.Slots().Select(k=>k.App).Distinct());
        preview.Invalidate();
        RefreshActions();
    }

    void DrawPreview(object? sender, PaintEventArgs e)
    {
        var area=preview.ClientRectangle;
        using var ink=new SolidBrush(Accent);
        if (Selected is not { } workspace)
        {
            TextRenderer.DrawText(e.Graphics,"No saved workspaces",Font,area,Muted,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
            return;
        }
        int count=workspace.Groups.Length;
        int width=area.Width/count;
        foreach (var (group,i) in workspace.Groups.Select((g,index)=>(g,index)))
        {
            int id=0;
            var plan=group.Tree.Rebuild(()=>new Leaf(++id,Size.Empty)).Arrange(group.Bounds,0);
            float scale=Math.Min((width-24f)/group.Bounds.Width,(area.Height-24f)/group.Bounds.Height);
            if (scale<=0) break;
            int x=(int)((width-group.Bounds.Width*scale)/2)+width*i;
            int y=(int)((area.Height-group.Bounds.Height*scale)/2);
            foreach (var b in plan.Tiles.Values)
            {
                e.Graphics.FillRectangle(ink,x+(b.X-group.Bounds.X)*scale,y+(b.Y-group.Bounds.Y)*scale,
                    Math.Max(1,b.Width*scale-3),Math.Max(1,b.Height*scale-3));
            }
        }
    }

    void TryChange(Action action)
    {
        try { action(); }
        catch (Exception ex) { MessageBox.Show(this,ex.Message,"Workspaces",MessageBoxButtons.OK,MessageBoxIcon.Information); }
    }

    public void SaveNew() => TryChange(()=>{
        using var prompt=new WorkspaceName(Icon!,null);
        if (prompt.ShowDialog(this)!=DialogResult.OK) return;
        controller.Commit(controller.Library.Put(controller.Manager.CaptureWorkspace(prompt.Value)));
        Reload(prompt.Value);
    });

    void Edit(string action) => TryChange(()=>{
        if (Selected is not { } w) return;
        if (action=="rename")
        {
            using var prompt=new WorkspaceName(Icon!,w.Name);
            if (prompt.ShowDialog(this)!=DialogResult.OK) return;
            controller.Commit(controller.Library.Put(w with { Name=prompt.Value },w.Name));
            Reload(prompt.Value);
            return;
        }
        bool remove=action=="delete";
        string question=remove ? $"Delete “{w.Name}”? Open windows will stay in place."
            : $"Replace “{w.Name}” with all current groups?";
        if (MessageBox.Show(this,question,"Workspaces",MessageBoxButtons.YesNo,MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
        controller.Commit(remove ? controller.Library.Delete(w.Name)
            : controller.Library.Put(controller.Manager.CaptureWorkspace(w.Name),w.Name));
        Reload(w.Name);
    });
}

sealed class WindowPicker : WorkspaceForm
{
    readonly Panel rows;
    readonly List<ComboBox> selectors=[];
    readonly Workspace saved;
    readonly Manager manager;
    readonly Button restore;
    readonly Label hint;
    public LiveWindow?[] Selection => selectors.Select(c=>c.SelectedItem as LiveWindow).ToArray();

    public WindowPicker(Workspace saved, Manager manager, Icon icon) : base("Fuse  /  Match windows",icon,610,460)
    {
        this.saved=saved;
        this.manager=manager;
        Caption("Match windows",22,16,550,40,true);
        Caption("Open missing apps, then refresh. Choose one window for each position.",24,64,570,38);
        rows=new Panel { Bounds=new(24,108,562,226), AutoScroll=true };
        Controls.Add(rows);
        hint=Caption("",24,342,560,46);
        ActionButton("Refresh",24,398,116,(_,_)=>Populate());
        CancelButton=ActionButton("Cancel",346,398,100,(_,_)=>Close());
        restore=ActionButton("Restore",456,398,130,(_,_)=>DialogResult=DialogResult.OK,true);
        Populate();
    }

    void Populate()
    {
        selectors.Clear();
        while (rows.Controls.Count>0) rows.Controls[0].Dispose();
        var live=manager.Candidates(saved);
        var choices=saved.Match(live);
        int groupNo=0;
        foreach (var group in saved.Groups)
        {
            groupNo++;
            foreach (var (key,position) in Positions(group.Tree,""))
            {
                int index=selectors.Count;
                int y=index*54;
                int width=rows.ClientSize.Width;
                string prefix = saved.Groups.Length > 1 ? $"{groupNo} · " : "";
                rows.Controls.Add(new Label { Bounds=new(0,y,170,22), AutoEllipsis=true, UseMnemonic=false,
                    Text=prefix+key.App });
                rows.Controls.Add(new Label { Bounds=new(0,y+21,170,24), AutoEllipsis=true, ForeColor=Muted,
                    Text=position });
                var box=new ComboBox { Bounds=new(174,y+6,Math.Max(170,width-200),32),
                    DropDownStyle=ComboBoxStyle.DropDownList, FormattingEnabled=true, DropDownWidth=480 };
                var matches=live.Where(w=>w.Key.App==key.App).ToArray();
                box.Format+=(_,e)=>{
                    if (e.ListItem is LiveWindow window && matches.Count(w=>w.Title==window.Title)>1)
                    {
                        var b=Win.Bounds(window.Handle);
                        e.Value=$"({b.X}, {b.Y})  {window}";
                    }
                };
                box.Items.Add(matches.Length==0 ? "Open this app and refresh" : "Choose a window…");
                box.Items.AddRange(matches);
                box.SelectedIndex=choices[index] is { } w ? Array.IndexOf(matches,w)+1 : 0;
                box.Enabled=matches.Length>0;
                box.SelectedIndexChanged+=(_,_)=>ValidateSelection();
                selectors.Add(box);
                rows.Controls.Add(box);
            }
        }
        ValidateSelection();
    }
    static IEnumerable<(WindowKey Key,string Position)> Positions(SavedTile tile,string path)
    {
        if (tile.Window is { } key) return [(key,path)];
        string prefix=path.Length==0 ? "" : path+" / ";
        return Positions(tile.A!,prefix+(tile.Across ? "Left" : "Top"))
            .Concat(Positions(tile.B!,prefix+(tile.Across ? "Right" : "Bottom")));
    }
    void ValidateSelection()
    {
        var matches=Selection;
        restore.Enabled=matches.All(w=>w!=null) && matches.Select(w=>w!.Handle).Distinct().Count()==matches.Length;
        hint.Text=restore.Enabled ? "Ready to restore all groups." : "Every tile needs a different window. No windows will move until all are matched.";
    }
}
