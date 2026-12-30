namespace Fuse;

sealed class Group(Layout layout)
{
    public Layout State = layout;
    public bool Minimized, Restoring;
    public long QuietUntil;
    public IEnumerable<nint> Members => State.Tree.Members;
}

sealed record Match(nint Target, Rectangle Box, Edge Edge, Layout Result);
sealed partial class Manager : IDisposable
{
    readonly Settings prefs;
    readonly List<Group> groups = [];
    readonly List<Grip> grips = [];
    readonly Preview preview = new();
    readonly Win.EventHandler onEvent;
    readonly List<nint> hooks = [];
    readonly Control queue = new();
    readonly System.Windows.Forms.Timer timer = new() { Interval = 150 };
    readonly Action<string> warn;
    readonly Dictionary<nint,Leaf> measures = [];
    List<(nint H,Rectangle Box,bool Candidate)> targets = [];
    nint moving;
    Rectangle start;
    int initialDpi;
    Group? snapping;
    Dictionary<nint,Rectangle> from=[];
    long animationStart;
    Layout? original;
    Group? draggedGroup;
    bool bypass, detached, disposed;
    Match? match;
    Grip? resizing;
    long lastCheck;
    public bool Paused { get; private set; }
    public int Count => groups.Count;
    static long Now => Environment.TickCount64;
    static readonly string? LogPath = Environment.GetEnvironmentVariable("FUSE_TRACE");
    static void Trace(string s)
    {
        if (LogPath != null) try { File.AppendAllText(LogPath, Now+" "+s+Environment.NewLine); } catch { }
    }

    public Manager(Settings prefs,Action<string> warn)
    {
        this.prefs = prefs;
        this.warn = warn;
        _ = queue.Handle;
        onEvent = (_,ev,h,obj,child,_,_) => {
            if (disposed || h==0 || obj!=0 || child!=0) return;
            queue.BeginInvoke(() => HandleEvent(ev,h));
        };
        foreach (var (a,b) in new (uint,uint)[]{(3,3),(10,11),(22,23),(0x8001,0x8001)})
        {
            nint hook = Win.SetWinEventHook(a,b,0,onEvent,0,0,2);
            if (hook==0) throw new InvalidOperationException("Windows event hook failed.");
            hooks.Add(hook);
        }
        timer.Tick += (_,_) => Tick();
        timer.Start();
    }
    Group? Find(nint h) => groups.FirstOrDefault(g=>g.Members.Contains(h));
    void HandleEvent(uint ev,nint h)
    {
        if (disposed || Paused || ApplyingWorkspace) return;
        if (snapping!=null && (ev==10 || (ev is 22 or 0x8001 && snapping.Members.Contains(h)))) FinishSnap();
        if (ev==10)
        {
            if (!Win.Eligible(h,prefs) || resizing!=null) return;
            Start(h);
        }
        else if(ev==11 && moving==h) End();
        else if (Find(h) is Group g)
        {
            if(ev==0x8001) Remove(g,h);
            else if(ev is 22 or 23) Minimize(g,h,ev==22);
            else if(ev==3 && !g.Minimized && moving==0 && Win.GetForegroundWindow()==h)
                Win.Raise(g.Members,h);
        }
        if (ev==3) Refresh();
    }
    void Minimize(Group g,nint source,bool down)
    {
        if (g.Minimized==down || Now < g.QuietUntil && Win.IsIconic(source)!=down) return;
        g.Minimized=down;
        g.Restoring=!down;
        g.QuietUntil=Now+450;
        Trace("minimized="+down);
        foreach(var h in g.Members)
            if(h!=source && Win.IsIconic(h)!=down) Win.ShowWindowAsync(h,down ? 7 : 4);
        Refresh();
    }
    void Remove(Group g,nint h)
    {
        var root=g.State.Tree.Replace(h,null);
        if (root is null) { groups.Remove(g); return; }
        g.State=g.State with { Tree=root };
        if (root is Leaf) groups.Remove(g);
        if (!g.Minimized) Apply(g);
        Trace("removed "+h);
        Refresh();
    }
    void Start(nint h)
    {
        if (moving!=0) End();
        moving=h;
        start=Win.Bounds(h);
        initialDpi=Win.Px(h,96);
        draggedGroup=Find(h);
        original=draggedGroup?.State;
        bypass=Win.Down(16);
        detached=false;
        match=null;
        measures.Clear();
        targets=Win.Targets(h,prefs);
        timer.Interval=15;
        HideGrips();
        Trace($"start {h} {start} group={original!=null} targets={targets.Count(t=>t.Candidate)}");
    }

    Leaf Measure(nint h)
    {
        if (!measures.TryGetValue(h,out var l)) measures[h]=l=Win.Measure(h);
        return l;
    }
    Match? Locate(Rectangle box)
    {
        var blocked=new List<Rectangle>();
        Match? best=null;
        int score=int.MaxValue;
        foreach (var (h,b,ok) in targets)
        {
            if (ok && Win.IsWindow(h) && !Win.IsIconic(h))
            {
                int radius=Win.Px(h,prefs.Distance);
                foreach(var (edge,d) in Layout.Near(box,b,radius))
                {
                    int x=(Math.Max(b.Left,box.Left)+Math.Min(b.Right,box.Right))/2;
                    int y=(Math.Max(b.Top,box.Top)+Math.Min(b.Bottom,box.Bottom))/2;
                    var point=edge switch {
                        Edge.Left => new Point(b.Left+6,y), Edge.Right => new Point(b.Right-6,y),
                        Edge.Top => new Point(x,b.Top+6), _ => new Point(x,b.Bottom-6) };
                    int cost=Math.Abs(d-Win.Px(h,prefs.Gap));
                    if (cost>=score || blocked.Any(r=>r.Contains(point))) continue;
                    var layout=Find(h)?.State ?? new Layout(Measure(h),b,Win.Px(h,prefs.Gap));
                    var result=layout.Join(h,Measure(moving),box,edge,Screen.FromHandle(h).WorkingArea);
                    if (result==null) continue;
                    score=cost;
                    best=new(h,b,edge,result);
                }
            }
            blocked.Add(b);
        }
        return best;
    }
    void UpdateDrag()
    {
        var b=Win.Bounds(moving);
        if (b.Width<1 || b.Height<1 || Win.IsIconic(moving) || Win.IsZoomed(moving)) { match=null; preview.Hide(); return; }
        bool sized = Win.Px(moving,96)==initialDpi &&
            (Math.Abs(b.Width-start.Width)>2 || Math.Abs(b.Height-start.Height)>2);
        if (draggedGroup!=null && original!=null && groups.Contains(draggedGroup))
        {
            if (!sized && (Win.Down(17) || bypass) && b.Location!=start.Location)
            {
                detached=true;
                Remove(draggedGroup,moving);
                draggedGroup=null;
                original=null;
                return;
            }
            var outer=original.Bounds;
            if (!sized)
            {
                var anchor=original.Plan.Tiles[moving];
                outer.Offset(b.X-anchor.X,b.Y-anchor.Y);
                draggedGroup.State=original with { Bounds=outer };
            }
            else
            {
                // A native resize on an outer border changes the group's envelope.
                var min=original.Tree.Minimum(original.Gap);
                int l=start.Left==outer.Left ? Math.Min(b.Left,outer.Right-min.Width) : outer.Left;
                int r=start.Right==outer.Right ? Math.Max(b.Right,l+min.Width) : outer.Right;
                int t=start.Top==outer.Top ? Math.Min(b.Top,outer.Bottom-min.Height) : outer.Top;
                int bottom=start.Bottom==outer.Bottom ? Math.Max(b.Bottom,t+min.Height) : outer.Bottom;
                draggedGroup.State=original with { Bounds=Rectangle.FromLTRB(l,t,r,bottom) };
            }
            Apply(draggedGroup,moving);
            return;
        }
        match = sized || detached || bypass || Win.Down(16) || b==start ? null : Locate(b);
        if(match is null) preview.Hide();
        else preview.Connect(match.Box,b,match.Edge,Win.Px(moving,100)/100f);
    }
    void End()
    {
        if (moving==0) return;
        var h=moving;
        if (Win.IsWindow(h)) UpdateDrag(); else match=null;
        Trace($"end {h} {Win.Bounds(h)} edge={match?.Edge}");
        moving=0;
        timer.Interval=150;
        preview.Hide();
        if (draggedGroup!=null && groups.Contains(draggedGroup))
        {
            var g=draggedGroup;
            if (Win.IsZoomed(h)) Remove(g,h);
            else if (g.State.Fit(Screen.FromRectangle(g.State.Bounds).WorkingArea) is Layout fit)
            {
                g.State=fit;
                Apply(g);
            }
            else groups.Remove(g);
        }
        else if (match!=null && Win.Eligible(match.Target,prefs) && Win.Eligible(h,prefs)
                 && match.Result.Tree.Members.All(Win.IsWindow))
        {
            var g=Find(match.Target);
            if (g==null) { g=new Group(match.Result); groups.Add(g); }
            g.State=match.Result;
            Win.Raise(g.Members,h);
            if (SystemInformation.IsMenuAnimationEnabled)
            {
                snapping=g;
                from=g.Members.ToDictionary(id=>id,Win.Bounds);
                animationStart=Now;
                timer.Interval=15;
            }
            else Apply(g);
        }
        draggedGroup=null;
        original=null;
        match=null;
        Refresh();
    }
    void FinishSnap()
    {
        var g=snapping;
        snapping=null;
        timer.Interval=150;
        if (g!=null && groups.Contains(g)) Apply(g);
        Refresh();
    }
    void Animate()
    {
        var g=snapping!;
        double t=(Now-animationStart)/160.0;
        if(t>=1 || !groups.Contains(g)) { FinishSnap(); return; }
        double ease=1-Math.Pow(1-t,3);
        int Mix(int a,int b)=>(int)Math.Round(a+(b-a)*ease);
        var tiles=g.State.Plan.Tiles;
        foreach(var (id,b) in tiles)
        {
            if(!from.TryGetValue(id,out var a)) { FinishSnap(); return; }
            tiles[id]=Rectangle.FromLTRB(Mix(a.Left,b.Left),Mix(a.Top,b.Top),
                Mix(a.Right,b.Right),Mix(a.Bottom,b.Bottom));
        }
        if(!Win.Apply(tiles)) FinishSnap();
    }
    void Apply(Group g,nint skip=0)
    {
        if(!Win.Apply(g.State.Plan.Tiles,skip))
        {
            groups.Remove(g);
            Trace("apply failed");
            warn("Windows declined a layout change. The group has been released.");
        }
        g.QuietUntil=Now+400;
    }
    void Tick()
    {
        if (Paused || ApplyingWorkspace) return;
        if (snapping!=null) { Animate(); return; }
        if (moving!=0)
        {
            if (!Win.IsWindow(moving)) End();
            else UpdateDrag();
            return;
        }
        if(resizing!=null || groups.Count==0) return;
        foreach (var g in groups.Where(g=>g.Restoring))
        {
            if (g.Members.Any(Win.IsIconic) && Now<g.QuietUntil) continue;
            g.Restoring=false;
            var active=Win.GetForegroundWindow();
            if (g.Members.Contains(active)) Win.Raise(g.Members,active);
        }
        if(Now-lastCheck>250)
        {
            lastCheck=Now;
            foreach(var group in groups.ToArray())
            {
                if (Now<group.QuietUntil) continue;
                foreach(var (h,expected) in group.State.Plan.Tiles)
                {
                    if(!Win.IsWindow(h) || !Win.IsWindowVisible(h) || Win.IsZoomed(h)) { Remove(group,h); break; }
                    if(Win.Cloaked(h)) continue;
                    if(Win.IsIconic(h)!=group.Minimized) { Minimize(group,h,!group.Minimized); break; }
                    if(group.Minimized) continue;
                    var actual=Win.Bounds(h);
                    if (Math.Abs(expected.Left-actual.Left)>4 || Math.Abs(expected.Top-actual.Top)>4 ||
                        Math.Abs(expected.Width-actual.Width)>4 || Math.Abs(expected.Height-actual.Height)>4)
                    {
                        Trace($"external change {h} expected {expected} actual {actual}");
                        // Native Snap, a self-sizing app or a display change takes precedence.
                        groups.Remove(group);
                        break;
                    }
                }
            }
        }
        Refresh();
    }
    void HideGrips() { foreach(var grip in grips) if(grip.Visible) grip.Hide(); }
    void Refresh()
    {
        if(resizing!=null || disposed) return;
        var group=Find(Win.GetForegroundWindow());
        if (Paused || ApplyingWorkspace || snapping!=null || moving!=0 || group==null || group.Minimized || group.Members.Any(Win.Cloaked))
        { HideGrips(); return; }
        var state=group.State;
        var bars=state.Plan.Bars;
        for(int i=0;i<bars.Count;i++)
        {
            if (grips.Count<=i) grips.Add(new Grip());
            var grip=grips[i];
            var bar=bars[i];
            int index=i;
            grip.Dragging=p=>{
                if(!groups.Contains(group)) return;
                resizing=grip;
                var next=state.Tree.Adjust(bar.Pivot,bar.RatioAt(p,state.Gap));
                group.State=state with {Tree=next};
                Apply(group);
                var rects=group.State.Plan.Bars;
                grip.Follow(rects[index].Bar);
                for (int j=0;j<rects.Count;j++) if(j!=index) grips[j].Place(rects[j]);
            };
            grip.Finished=()=>{
                if(resizing!=grip) return;
                Trace("resized "+group.State.Bounds);
                resizing=null;
                Refresh();
            };
            grip.Place(bar);
        }
        for(int i=bars.Count;i<grips.Count;i++) grips[i].Hide();
    }
    public void Release()
    {
        if (snapping!=null) FinishSnap();
        groups.Clear();
        resizing=null; moving=0; draggedGroup=null; match=null;
        timer.Interval=150;
        preview.Hide();
        HideGrips();
    }
    public void Pause(bool value) { Release(); Paused=value; }
    public void Dispose()
    {
        disposed=true;
        foreach(var hook in hooks) Win.UnhookWinEvent(hook);
        timer.Dispose();
        queue.Dispose();
        preview.Dispose();
        foreach(var grip in grips) grip.Dispose();
    }
}
