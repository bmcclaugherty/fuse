using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Fuse;

// Only the process name and a title fingerprint cross the session boundary.
sealed record WindowKey(string App, string Fingerprint)
{
    public static WindowKey Create(string app, string title) =>
        new(app.ToLowerInvariant(), Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(title.Trim()))));
}

sealed record LiveWindow(nint Handle, WindowKey Key, string Title, int Pid)
{
    public override string ToString() => string.IsNullOrWhiteSpace(Title) ? $"{Key.App} ({Pid})" : Title;
}

sealed record SavedTile(WindowKey? Window, bool Across = false, double Ratio = .5,
                        SavedTile? A = null, SavedTile? B = null)
{
    public static SavedTile Capture(Node tree, Func<nint, WindowKey> identify) => tree switch
    {
        Leaf leaf => new(identify(leaf.Id)),
        Split s => new(null, s.Across, s.Ratio, Capture(s.A, identify), Capture(s.B, identify)),
        _ => throw new InvalidOperationException()
    };

    [System.Text.Json.Serialization.JsonIgnore]
    public IEnumerable<WindowKey> Windows => Window != null ? [Window] : A!.Windows.Concat(B!.Windows);

    public Node Rebuild(Func<Leaf> next) => Window != null
        ? next()
        : new Split(Across, Ratio, A!.Rebuild(next), B!.Rebuild(next));

    public bool Valid() => Window is { } key
        ? A == null && B == null && !string.IsNullOrWhiteSpace(key.App) && key.Fingerprint?.Length == 64
        : Ratio is >= 0 and <= 1 && A?.Valid() == true && B?.Valid() == true;
}

sealed record SavedGroup(string Display, Rectangle Work, Rectangle Bounds, int Gap, int Dpi, SavedTile Tree)
{
    public static SavedGroup Capture(Layout layout, string display, Rectangle work, int dpi, Func<nint, WindowKey> identify)
        => new(display, work, layout.Bounds, layout.Gap, dpi, SavedTile.Capture(layout.Tree, identify));

    public Layout? Restore(Rectangle target, int dpi, Func<Leaf> next)
    {
        // Keep exact pixels on the same desktop and proportions on a resized one.
        int X(int x) => target.Left + (int)Math.Round((x - Work.Left) * (double)target.Width / Work.Width);
        int Y(int y) => target.Top + (int)Math.Round((y - Work.Top) * (double)target.Height / Work.Height);
        var box = Rectangle.FromLTRB(X(Bounds.Left), Y(Bounds.Top), X(Bounds.Right), Y(Bounds.Bottom));
        int gap = Math.Clamp((int)Math.Round(Gap * (double)dpi / Dpi), 4, 128);
        return new Layout(Tree.Rebuild(next), box, gap).Fit(target);
    }

    public bool Valid() => !string.IsNullOrWhiteSpace(Display) && Work.Width > 0 && Work.Height > 0 &&
        Bounds.Width > 0 && Bounds.Height > 0 && Dpi is >= 48 and <= 960 && Gap is > 0 and <= 256 &&
        Tree is { Window: null } && Tree.Valid();
}

sealed record Workspace(string Name, SavedGroup[] Groups)
{
    public WindowKey[] Slots() => Groups.SelectMany(g => g.Tree.Windows).ToArray();
    public override string ToString() => Name;

    // Reserve every unambiguous exact title first. A renamed tab must never take
    // another slot's exact match. The remaining process must be unique on both sides.
    public LiveWindow?[] Match(IEnumerable<LiveWindow> windows)
    {
        var keys = Slots();
        var available = windows.DistinctBy(w => w.Handle).ToList();
        var result = new LiveWindow?[keys.Length];
        foreach (bool exact in new[] {true, false})
        {
            for (int i = 0; i < keys.Length; i++)
            {
                if (result[i] != null) continue;
                bool Fits(WindowKey k) => exact ? k == keys[i] : k.App == keys[i].App;
                if (keys.Where((k, j) => result[j] == null && Fits(k)).Take(2).Count() != 1) continue;
                var choices = available.Where(w => Fits(w.Key)).Take(2).ToList();
                if (choices.Count != 1) continue;
                result[i] = choices[0];
                available.Remove(choices[0]);
            }
        }
        return result;
    }

    public bool Valid() => !string.IsNullOrWhiteSpace(Name) && Name.Length <= 64 &&
        Groups is { Length: > 0 } && Groups.All(g => g?.Valid() == true);
}

sealed record WorkspaceLibrary(int Version, string? Startup, Workspace[] Items)
{
    public static readonly WorkspaceLibrary Empty = new(1, null, []);
    public Workspace? Find(string? name) => Items.FirstOrDefault(w =>
        string.Equals(w.Name, name, StringComparison.OrdinalIgnoreCase));

    public WorkspaceLibrary Put(Workspace item, string? previous = null)
    {
        if (!item.Valid()) throw new InvalidDataException("Enter a workspace name of up to 64 characters.");
        var old = Find(previous);
        if (Find(item.Name) is { } other && other != old)
            throw new InvalidOperationException("That name is already in use. Choose another name or update the existing workspace.");
        return this with {
            Items = Items.Where(w => w != old).Append(item).OrderBy(w => w.Name, StringComparer.OrdinalIgnoreCase).ToArray(),
            Startup = old != null && old.Name == Startup ? item.Name : Startup
        };
    }

    public WorkspaceLibrary Delete(string name) => this with {
        Items = Items.Where(w => w.Name != name).ToArray(),
        Startup = Startup == name ? null : Startup
    };

    public bool Valid() => Version == 1 && Items != null && Items.All(w => w?.Valid() == true) &&
        Items.Select(w => w.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() == Items.Length &&
        (Startup == null || Items.Any(w => w.Name == Startup));
}

sealed class WorkspaceStore(string path)
{
    private static readonly JsonSerializerOptions Options = new()
        { IgnoreReadOnlyProperties = true, WriteIndented = true, MaxDepth = 128 };

    public WorkspaceLibrary Load()
    {
        try
        {
            var library = JsonSerializer.Deserialize<WorkspaceLibrary>(File.ReadAllText(path), Options);
            if (library?.Valid() == true) return library;
        }
        catch (FileNotFoundException) { return WorkspaceLibrary.Empty; }
        catch (DirectoryNotFoundException) { return WorkspaceLibrary.Empty; }
        catch (JsonException) { }
        throw new InvalidDataException($"Cannot read saved workspaces. The file was left unchanged. Check {path}");
    }

    public void Save(WorkspaceLibrary library)
    {
        if (!library.Valid()) throw new InvalidDataException("Invalid workspace data.");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(library, Options));
            File.Move(temp, path, true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
