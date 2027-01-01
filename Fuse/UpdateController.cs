using System.Diagnostics;
using System.Text.Json;

namespace Fuse;

sealed class UpdatePrompt : FuseForm
{
    readonly bool background;
    protected override bool ShowWithoutActivation => background;
    public bool Skip { get; private set; }
    public UpdatePrompt(Icon icon, Version current, StableRelease release, Action<string> open, bool background)
        : base("Fuse  /  Software update",icon,510,230)
    {
        this.background=background;
        Caption($"Fuse {release.Version} is available",22,20,466,42,true);
        Caption($"You’re running Fuse {current}. Review the release notes on GitHub and choose the installer or portable download.",24,76,462,72);
        ActionButton("Skip this version",24,166,142,(_,_)=>{ Skip=true; Close(); });
        CancelButton=ActionButton("Remind me later",176,166,148,(_,_)=>Close());
        AcceptButton=ActionButton("View release",334,166,152,(_,_)=>{
            try { open(release.Page); Close(); }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
            {
                MessageBox.Show(this,"Could not open your browser. Visit "+release.Page,"Fuse updates");
            }
        },true);
    }
}

sealed class UpdateController : IDisposable
{
    readonly System.Windows.Forms.Timer timer=new() { Interval=30000 };
    readonly HttpClient client;
    readonly Action<string> open;
    readonly ToolStripItem item;
    readonly Icon icon;
    readonly Func<bool> canShow;
    readonly bool testing;
    readonly string path;
    UpdateState state;
    bool enabled, disposed;
    CancellationTokenSource? checking;
    UpdatePrompt? prompt;
    StableRelease? waiting;

    public UpdateController(ContextMenuStrip menu,Icon icon,bool enabled,bool testing,Func<bool> canShow)
        : this(menu,icon,enabled,testing,canShow,ReleaseFeed.CreateClient(),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Fuse","update-check.json"),
            url=>Process.Start(new ProcessStartInfo(url) { UseShellExecute=true })) { }

    internal UpdateController(ContextMenuStrip menu,Icon icon,bool enabled,bool testing,Func<bool> canShow,
        HttpClient client,string path,Action<string> open)
    {
        this.client=client;
        this.path=path;
        this.open=open;
        this.icon=icon;
        this.canShow=canShow;
        this.testing=testing;
        state=testing ? new() : UpdateState.Load(path);
        item=menu.Items.Add("Check for updates…",null,async (_,_)=>await Check(true));
        item.Enabled=!testing;
        timer.Tick+=async (_,_)=>await Tick();
        SetEnabled(enabled);
    }

    bool EnabledForSession => enabled && !testing && !disposed;

    internal async Task Tick()
    {
        if (!EnabledForSession || checking!=null || prompt!=null || !canShow()) return;
        if (waiting!=null) Show(waiting,false);
        else if(state.Due(DateTime.UtcNow)) await Check(false);
    }

    public void SetEnabled(bool value)
    {
        if (disposed || enabled==value) return;
        enabled=value;
        timer.Enabled=EnabledForSession;
        if (!enabled)
        {
            checking?.Cancel();
            waiting=null;
        }
    }

    void Show(StableRelease release, bool manual)
    {
        waiting=null;
        var dialog=new UpdatePrompt(icon,ReleaseFeed.Current,release,open,!manual);
        prompt=dialog;
        dialog.FormClosed+=(_,_)=>{
            prompt=null;
            if (disposed) return;
            state=state with { NextCheckUtc=DateTime.UtcNow.AddDays(1),
                SkippedTag=dialog.Skip ? release.Tag : null };
            if (!state.Save(path) && dialog.Skip)
                MessageBox.Show("Could not save your choice. This version will be skipped until you exit Fuse.","Fuse updates");
        };
        dialog.Show();
    }

    async Task Check(bool manual)
    {
        if (disposed || testing || checking!=null) return;
        if (prompt!=null) { prompt.Activate(); return; }
        using var operation=new CancellationTokenSource();
        checking=operation;
        item.Enabled=false;
        item.Text="Checking GitHub…";
        try
        {
            var release=await new ReleaseFeed(client).LatestStable(operation.Token);
            if (disposed || operation.IsCancellationRequested) return;
            state=state with { NextCheckUtc=DateTime.UtcNow.AddDays(1) };
            state.Save(path);
            waiting=null;
            if (state.ShouldPrompt(release,ReleaseFeed.Current,manual))
            {
                if (manual || canShow()) Show(release,manual);
                else waiting=release;
            }
            else if (manual) MessageBox.Show($"Fuse {ReleaseFeed.Current} is up to date.","Fuse updates");
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or InvalidDataException or JsonException or IOException)
        {
            if (disposed || operation.IsCancellationRequested) return;
            state=state with { NextCheckUtc=DateTime.UtcNow.AddHours(6) };
            state.Save(path);
            if (manual) MessageBox.Show("Could not check GitHub for a stable Fuse release. Please try again later.",
                "Fuse updates",MessageBoxButtons.OK,MessageBoxIcon.Information);
        }
        finally
        {
            checking=null;
            if(!disposed)
            {
                item.Enabled=true;
                item.Text="Check for updates…";
            }
        }
    }

    public void Dispose()
    {
        disposed=true;
        timer.Dispose();
        checking?.Cancel();
        client.Dispose();
        prompt?.Dispose();
    }
}
