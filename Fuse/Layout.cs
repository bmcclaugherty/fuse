namespace Fuse;

enum Edge { Left, Top, Right, Bottom }

abstract record Node
{
    public abstract IEnumerable<nint> Members { get; }
    public abstract Size Minimum(int gap);
    public abstract Node? Replace(nint id, Node? replacement);
    public abstract void Render(Rectangle box, int gap, Plan plan);

    public Plan Arrange(Rectangle box, int gap)
    {
        var plan = new Plan();
        Render(box, gap, plan);
        return plan;
    }
    public Node Adjust(Split pivot, double ratio)
    {
        if (ReferenceEquals(this, pivot)) return pivot with { Ratio = ratio };
        if (this is not Split s) return this;
        return s with { A = s.A.Adjust(pivot, ratio), B = s.B.Adjust(pivot, ratio) };
    }
}

sealed record Leaf(nint Id, Size Min) : Node
{
    public override IEnumerable<nint> Members { get { yield return Id; } }
    public override Size Minimum(int gap) => Min;
    public override Node? Replace(nint id, Node? replacement) => id == Id ? replacement : this;
    public override void Render(Rectangle box, int gap, Plan plan) => plan.Tiles.Add(Id, box);
}

sealed record Split(bool Across, double Ratio, Node A, Node B) : Node
{
    public override IEnumerable<nint> Members => A.Members.Concat(B.Members);
    public override Size Minimum(int gap)
    {
        var a = A.Minimum(gap);
        var b = B.Minimum(gap);
        return Across ? new(a.Width + gap + b.Width, Math.Max(a.Height, b.Height))
                      : new(Math.Max(a.Width, b.Width), a.Height + gap + b.Height);
    }
    public override Node? Replace(nint id, Node? replacement)
    {
        var a = A.Replace(id, replacement);
        var b = B.Replace(id, replacement);
        if (a is null || b is null) return a ?? b;
        return this with { A = a, B = b };
    }
    public override void Render(Rectangle box, int gap, Plan plan)
    {
        var a = A.Minimum(gap);
        var b = B.Minimum(gap);
        int room = (Across ? box.Width : box.Height) - gap;
        int first = Math.Clamp((int)Math.Round(room * Ratio),
            Across ? a.Width : a.Height, room - (Across ? b.Width : b.Height));
        var left = box;
        var right = box;
        var bar = box;
        if (Across)
        {
            left.Width = first;
            bar.X = left.Right;
            bar.Width = gap;
            right.X = bar.Right;
            right.Width = room - first;
        }
        else
        {
            left.Height = first;
            bar.Y = left.Bottom;
            bar.Height = gap;
            right.Y = bar.Bottom;
            right.Height = room - first;
        }
        plan.Bars.Add(new(this, bar, box));
        A.Render(left, gap, plan);
        B.Render(right, gap, plan);
    }
}

sealed record Divider(Split Pivot, Rectangle Bar, Rectangle Box)
{
    public double RatioAt(Point p, int gap)
    {
        double offset = Pivot.Across ? p.X - Box.X : p.Y - Box.Y;
        return Math.Clamp((offset - gap / 2.0) / ((Pivot.Across ? Box.Width : Box.Height) - gap), 0, 1);
    }
}

sealed class Plan
{
    public readonly Dictionary<nint, Rectangle> Tiles = [];
    public readonly List<Divider> Bars = [];
}

sealed record Layout(Node Tree, Rectangle Bounds, int Gap)
{
    public Plan Plan => Tree.Arrange(Bounds, Gap);
    public Layout? Fit(Rectangle work)
    {
        var min = Tree.Minimum(Gap);
        if (min.Width > work.Width || min.Height > work.Height) return null;
        int w = Math.Clamp(Bounds.Width, min.Width, work.Width);
        int h = Math.Clamp(Bounds.Height, min.Height, work.Height);
        return this with { Bounds = new(Math.Clamp(Bounds.X, work.Left, work.Right - w),
            Math.Clamp(Bounds.Y, work.Top, work.Bottom - h), w, h) };
    }

    public Layout? Join(nint target, Leaf incoming, Rectangle other, Edge edge, Rectangle work)
    {
        var tile = Plan.Tiles[target];
        bool across = edge is Edge.Left or Edge.Right;
        bool before = edge is Edge.Left or Edge.Top;
        bool outside = edge switch
        {
            Edge.Left => tile.Left == Bounds.Left, Edge.Right => tile.Right == Bounds.Right,
            Edge.Top => tile.Top == Bounds.Top, _ => tile.Bottom == Bounds.Bottom
        };
        var box = Bounds;
        if (outside)
        {
            int add = Math.Min(across ? work.Width - box.Width : work.Height - box.Height,
                Gap + (across ? other.Width : other.Height));
            if (across) { if (before) box.X -= add; box.Width += add; }
            else { if (before) box.Y -= add; box.Height += add; }
        }
        double oldSize = across ? tile.Width : tile.Height;
        double newSize = across ? other.Width : other.Height;
        var old = Find(Tree, target);
        var pair = new Split(across, (before ? newSize : oldSize) / (oldSize + newSize),
            before ? incoming : old, before ? old : incoming);
        return new Layout(Tree.Replace(target, pair)!, box, Gap).Fit(work);
    }
    private static Leaf Find(Node node, nint id) => node is Leaf l ? l :
        node is Split s ? Find(s.A.Members.Contains(id) ? s.A : s.B, id) : throw new InvalidOperationException();

    public static IEnumerable<(Edge Edge, int Distance)> Near(Rectangle moving, Rectangle target, int reach)
    {
        int x = Math.Min(moving.Right, target.Right) - Math.Max(moving.Left, target.Left);
        int y = Math.Min(moving.Bottom, target.Bottom) - Math.Max(moving.Top, target.Top);
        bool Accept(int d) => d >= -reach / 2 && d <= reach;
        if (y > Math.Min(moving.Height, target.Height) * .24)
        {
            int d = target.Left - moving.Right;
            if (Accept(d)) yield return (Edge.Left, d);
            d = moving.Left - target.Right;
            if (Accept(d)) yield return (Edge.Right, d);
        }
        if (x > Math.Min(moving.Width, target.Width) * .24)
        {
            int d = target.Top - moving.Bottom;
            if (Accept(d)) yield return (Edge.Top, d);
            d = moving.Top - target.Bottom;
            if (Accept(d)) yield return (Edge.Bottom, d);
        }
    }
}
