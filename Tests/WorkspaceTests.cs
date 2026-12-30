using Fuse;

static class WorkspaceTests
{
    static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    public static void Run(Layout triple, Rectangle screen)
    {
        WindowKey[] keys = [WindowKey.Create("Chrome","Draft notes"), WindowKey.Create("Chrome","Project"),
            WindowKey.Create("Calculator","Calculator")];
        var group = SavedGroup.Capture(triple,"Display",screen,96,id=>keys[(int)id-1]);
        var saved = new Workspace("Work", [group]);
        var library = WorkspaceLibrary.Empty.Put(saved) with {Startup=saved.Name};
        var folder = Path.Combine(Path.GetTempPath(),"fuse-test-"+Guid.NewGuid().ToString("N"));
        string path = Path.Combine(folder,"workspaces.json");
        var store = new WorkspaceStore(path);
        try
        {
            Check(store.Load().Items.Length==0,"empty start");
            store.Save(library);
            string json = File.ReadAllText(path);
            Check(!json.Contains("Draft notes") && !json.Contains("Handle"),"raw title or handle persisted");
            var loaded = store.Load();
            var item = loaded.Find(loaded.Startup)!;
            Check(item.Name=="Work" && item.Slots().SequenceEqual(keys),"restart");
            int i=0;
            var restored = item.Groups[0].Restore(screen,96,()=>new Leaf(++i,new(200,150)))!;
            Check(restored.Plan.Tiles.All(p=>triple.Plan.Tiles[p.Key]==p.Value),"nested geometry");
            var smaller = new Rectangle(0,30,1200,790);
            i=0;
            var scaled=group.Restore(smaller,144,()=>new Leaf(++i,new(120,100)))!;
            Check(scaled.Gap==15 && smaller.Contains(scaled.Bounds),"changed resolution and DPI");
            Check(group.Restore(smaller,96,()=>new Leaf(1,new(800,180)))==null,"minimum size");

            var a = new LiveWindow(51,keys[0],"Draft notes",501);
            var b = new LiveWindow(52,keys[1],"Project",502);
            var c = new LiveWindow(53,keys[2],"Calculator",503);
            var changed = a with { Key=WindowKey.Create("chrome","Another tab") };
            var extra = a with { Handle=54 };
            Check(item.Match([b,c,a]).SequenceEqual([a,b,c]),"new handles in different order");
            Check(item.Match([b,c,changed]).SequenceEqual([changed,b,c]),"reserve exact first");
            Check(item.Match([b,a]).SequenceEqual([a,b,null]),"missing app");
            Check(item.Match([b,c,a,extra]).SequenceEqual([null,b,c]),"ambiguous title");
            Check(item.Match([b,b,c]).SequenceEqual([null,b,c]),"never reuse a window");
            var other = new Workspace("Home",[group,group]);
            Check(other.Match([a,b,c]).All(w=>w==null),"no cross-group reuse");
            try { loaded.Put(saved with {Name="WORK"}); throw new Exception("duplicate name"); }
            catch (InvalidOperationException) { }
            store.Save(loaded.Put(other).Put(item with {Name="Office"}, "Work"));
            loaded=store.Load();
            Check(loaded.Items.Length==2 && loaded.Startup=="Office" && loaded.Find("home")!.Groups.Length==2,"rename and save multiple");
            store.Save(loaded.Delete("Office"));
            Check(store.Load().Startup==null && store.Load().Items.Length==1,"delete clears startup");
            var broken = group with { Tree=group.Tree with { Ratio=2 } };
            Check(!(saved with {Groups=[broken]}).Valid(),"invalid tree");
            File.WriteAllText(path,"{broken");
            try { store.Load(); throw new Exception("bad JSON accepted"); }
            catch (InvalidDataException) { }
            Check(File.ReadAllText(path)=="{broken","damaged file preserved");
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
            if (Directory.Exists(folder)) Directory.Delete(folder);
        }
        Console.WriteLine("PASS • Workspace round trips, matching, ambiguity, monitor changes, CRUD, corrupt data");
    }
}
