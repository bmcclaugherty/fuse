namespace Fuse;

sealed class WorkspaceController : IDisposable
{
    readonly WorkspaceStore store;
    readonly Action<string> notify;
    readonly System.Windows.Forms.Timer startupTimer = new() { Interval = 2000 };
    readonly long deadline = Environment.TickCount64 + 120000;
    WorkspaceDialog? dialog;
    public readonly Manager Manager;
    public readonly Icon Icon;
    public WorkspaceLibrary Library { get; private set; } = WorkspaceLibrary.Empty;
    public bool Available { get; private set; }
    public bool Waiting => startupTimer.Enabled;

    public WorkspaceController(Manager manager, Icon icon, Settings settings, Action<string> notify)
    {
        Manager = manager;
        Icon = icon;
        this.notify = notify;
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Fuse");
        if (settings.Only.Count > 0)
            dir = Environment.GetEnvironmentVariable("FUSE_TEST_DIR") ?? Path.Combine(Path.GetTempPath(), "FuseTests", Environment.ProcessId.ToString());
        store = new(Path.Combine(dir, "workspaces.json"));
        try
        {
            Library = store.Load();
            Available = true;
        }
        catch (Exception ex) { notify(ex.Message); }
        startupTimer.Tick += async (_,_) => await TryStartup();
        if (Library.Startup != null) startupTimer.Start();
    }

    public void StopWaiting() => startupTimer.Stop();

    async Task TryStartup()
    {
        var saved = Library.Find(Library.Startup);
        if (saved == null || Manager.Paused || Manager.Count > 0)
        {
            StopWaiting();
            return;
        }
        if (Environment.TickCount64 > deadline)
        {
            StopWaiting();
            notify("Some windows were unavailable. Open Workspaces to restore when ready.");
            return;
        }
        if (Manager.Busy || Win.Down(1)) return;
        try
        {
            var match = saved.Match(Manager.Candidates(saved));
            if (match.Any(w => w == null)) return;
            StopWaiting();
            await Manager.RestoreWorkspace(saved, match.Cast<LiveWindow>().ToArray(), true);
            notify($"Restored {saved.Name}.");
        }
        catch (Exception ex) { StopWaiting(); notify(ex.Message); }
    }

    public void Commit(WorkspaceLibrary updated)
    {
        store.Save(updated);
        Library = updated;
        StopWaiting();
    }

    public void Open(bool save = false)
    {
        StopWaiting();
        if (!Available)
        {
            MessageBox.Show("Cannot load workspaces.json. Check the file in %LOCALAPPDATA%\\Fuse and restart Fuse. Your data was left unchanged.", "Fuse");
            return;
        }
        if (dialog == null || dialog.IsDisposed)
        {
            dialog = new WorkspaceDialog(this);
            dialog.Show();
        }
        if (dialog.WindowState == FormWindowState.Minimized) dialog.WindowState = FormWindowState.Normal;
        dialog.Activate();
        if (save && !Manager.ApplyingWorkspace) dialog.SaveNew();
    }

    public async Task<bool> Restore(Workspace saved, IWin32Window? owner)
    {
        StopWaiting();
        try
        {
            var live = Manager.Candidates(saved);
            var match = saved.Match(live);
            if (match.Any(w => w == null))
            {
                using var picker = new WindowPicker(saved, Manager, Icon);
                if (picker.ShowDialog(owner) != DialogResult.OK) return false;
                match = picker.Selection;
            }
            await Manager.RestoreWorkspace(saved, match.Cast<LiveWindow>().ToArray(), false);
            notify($"Restored {saved.Name} · {match.Length} windows");
            return true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(owner, ex.Message, "Cannot restore workspace", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return false;
        }
    }
    public void Dispose()
    {
        startupTimer.Dispose();
        dialog?.Dispose();
    }
}
