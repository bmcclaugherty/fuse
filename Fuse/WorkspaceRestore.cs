namespace Fuse;

sealed partial class Manager
{
    public bool ApplyingWorkspace { get; private set; }
    public bool Busy => ApplyingWorkspace || moving != 0 || resizing != null || snapping != null;

    public Workspace CaptureWorkspace(string name)
    {
        if (Busy || Paused || Count == 0)
            throw new InvalidOperationException("Group two or more windows first, then save the workspace.");

        WindowKey Identify(nint h)
        {
            if (!Win.IsWindow(h)) throw new InvalidOperationException("A window closed. Try saving again.");
            var key = Win.Describe(h).Key;
            if (key.App.Length == 0) throw new InvalidOperationException("A grouped app could not be identified.");
            return key;
        }

        var layouts = groups.Select(group => {
            var state = group.State;
            var screen = Screen.FromRectangle(state.Bounds);
            return SavedGroup.Capture(state, screen.DeviceName, screen.WorkingArea, Win.Dpi(screen), Identify);
        }).ToArray();
        return new(name.Trim(), layouts);
    }

    public List<LiveWindow> Candidates(Workspace workspace) =>
        Win.Candidates(prefs, workspace.Slots().Select(k => k.App).ToHashSet());

    static bool SameWindow(LiveWindow w) =>
        Win.IsWindow(w.Handle) && Win.Pid(w.Handle) == w.Pid && Win.Describe(w.Handle).Key.App == w.Key.App;

    static bool NearBounds(Rectangle a, Rectangle b) =>
        Math.Abs(a.Left-b.Left) <= 4 && Math.Abs(a.Top-b.Top) <= 4 &&
        Math.Abs(a.Width-b.Width) <= 4 && Math.Abs(a.Height-b.Height) <= 4;

    public async Task RestoreWorkspace(Workspace workspace, LiveWindow[] windows, bool automatic)
    {
        if (disposed || Busy || Paused) throw new InvalidOperationException("Resume Fuse and finish any drag before restoring.");
        var slots = workspace.Slots();
        var handles = windows.Select(w => w.Handle).ToHashSet();
        if (slots.Length != windows.Length || handles.Count != slots.Length ||
            windows.Where((w,i) => w.Key.App != slots[i].App).Any())
            throw new InvalidOperationException("Choose a different window for each position.");
        if (!windows.All(w => SameWindow(w) && Win.Eligible(w.Handle, prefs, true) &&
            !prefs.Excluded.Contains(w.Key.App, StringComparer.OrdinalIgnoreCase) && !Win.IsHungAppWindow(w.Handle)))
            throw new InvalidOperationException("A window is unavailable. Check the apps and your exclusions, then try again.");

        // All groups must fit before committing any window moves. Roll back if an app
        // enforces different bounds or a display changes during the operation.
        ApplyingWorkspace = true;
        HideGrips();
        var oldStates = windows.ToDictionary(w => w.Handle, w =>
            (Minimized: Win.IsIconic(w.Handle), Maximized: Win.IsZoomed(w.Handle)));
        Dictionary<nint,Rectangle>? originalBounds = null;
        bool moved = false;
        try
        {
            foreach (var (h,state) in oldStates)
                if (state.Minimized || state.Maximized) Win.ShowWindowAsync(h, 9);
            for (int i=0; i<24 && handles.Any(h => Win.IsIconic(h) || Win.IsZoomed(h)); i++)
            {
                await Task.Delay(45);
                if (disposed) return;
                if (i == 6)
                    foreach (var h in handles.Where(Win.IsZoomed)) Win.ShowWindowAsync(h, 9);
            }
            if (oldStates.Values.Any(s => s.Minimized || s.Maximized)) await Task.Delay(180);
            if (disposed) return;
            if (!windows.All(w => SameWindow(w) && Win.Eligible(w.Handle, prefs)))
                throw new InvalidOperationException("Restore the app windows to normal size and try again.");

            originalBounds = handles.ToDictionary(h => h, Win.Bounds);
            int index = 0;
            List<Group> pending = [];
            Dictionary<nint,Rectangle> target = [];
            foreach (var saved in workspace.Groups)
            {
                var screen = Screen.AllScreens.FirstOrDefault(s => s.DeviceName == saved.Display) ?? Screen.PrimaryScreen!;
                var layout = saved.Restore(screen.WorkingArea, Win.Dpi(screen), () => Win.Measure(windows[index++].Handle));
                if (layout == null) throw new InvalidOperationException("The apps’ minimum sizes exceed the available display area.");
                foreach (var (h,rect) in layout.Plan.Tiles) target.Add(h,rect);
                pending.Add(new Group(layout));
            }

            bool Aligned() => target.All(pair => NearBounds(Win.Bounds(pair.Key),pair.Value));
            moved = true;
            for (int pass = 0; pass < 2; pass++)
            {
                if (!Win.Apply(target)) break;
                await Task.Delay(140);
                if (disposed) return;
                if (!windows.All(SameWindow)) break;
                if (Aligned())
                {
                    groups.RemoveAll(g => g.Members.Any(handles.Contains));
                    foreach (var g in pending) g.QuietUntil = Now + 450;
                    groups.AddRange(pending);
                    Trace($"workspace restored groups={pending.Count} windows={handles.Count}");
                    if (!automatic)
                    {
                        foreach (var w in windows.Reverse()) Win.SetWindowPos(w.Handle, 0, 0, 0, 0, 0, 0x4213);
                    }
                    return;
                }
            }
            throw new InvalidOperationException("An app declined the saved layout. Fuse tried to return the windows to their previous positions.");
        }
        catch
        {
            var valid = windows.Where(SameWindow).Select(w => w.Handle).ToHashSet();
            if (moved && originalBounds != null)
                Win.Apply(originalBounds.Where(kv => valid.Contains(kv.Key)).ToDictionary());
            foreach (var (h,state) in oldStates)
            {
                if (!valid.Contains(h)) continue;
                if (state.Maximized) Win.ShowWindowAsync(h,3);
                if (state.Minimized) Win.ShowWindowAsync(h,7);
            }
            throw;
        }
        finally
        {
            ApplyingWorkspace = false;
            Refresh();
        }
    }
}
