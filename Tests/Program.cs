using Fuse;

if (args is ["--update-ui"])
{
    UpdateTests.ExerciseUI();
    return;
}
if (args is ["--verify-release", var expected])
{
    await UpdateTests.VerifyPublished(expected);
    return;
}
static void Expect(bool value)
{
    if (!value) throw new Exception("Geometry assertion failed");
}
var screen=new Rectangle(-2560,0,2560,1392);
var seed=new Layout(new Leaf(1,new(200,150)),new(-2050,150,700,400),10);
var pair=seed.Join(1,new(2,new(200,150)),new(0,0,400,270),Edge.Right,screen)!;
var triple=pair.Join(2,new(3,new(200,150)),new(0,0,420,300),Edge.Bottom,screen)!;
var boxes=triple.Plan.Tiles;
Expect(boxes[1]==new Rectangle(-2050,150,700,710));
Expect(boxes[2]==new Rectangle(-1340,150,400,400));
Expect(boxes[3]==new Rectangle(-1340,560,400,300));
Expect(triple.Tree.Replace(3,null)==pair.Tree);
Expect(triple.Fit(new(0,0,409,309))==null);
Expect(triple.Fit(new(0,0,410,310))!=null);
foreach(var side in Enum.GetValues<Edge>())
{
    var two=seed.Join(1,new(2,new(100,100)),new(0,0,180,200),side,screen)!;
    var tiles=two.Plan.Tiles;
    Expect(Layout.Near(tiles[2],tiles[1],30).Single()==(side,10));
}
var rnd=new Random(42);
for (int run=0;run<300;run++)
{
    var state=seed;
    for (int id=2;id<=15;id++)
    {
        var prev=state.Tree.Members.ToList();
        var next=state.Join(prev[rnd.Next(prev.Count)],new Leaf(id,new(rnd.Next(120,300),rnd.Next(80,190))),
            new(0,0,rnd.Next(200,1000),rnd.Next(180,700)),(Edge)rnd.Next(4),screen);
        if (next==null) continue;
        var bar=next.Plan.Bars[rnd.Next(next.Plan.Bars.Count)];
        state=next with { Tree=next.Tree.Adjust(bar.Pivot,rnd.NextDouble()) };
        var plan=state.Plan;
        var all=plan.Tiles.Values.Concat(plan.Bars.Select(b=>b.Bar)).ToList();
        Expect(all.All(screen.Contains));
        Expect(all.Sum(b=>b.Width*b.Height)==state.Bounds.Width*state.Bounds.Height);
        for(int i=0;i<all.Count;i++) for(int j=0;j<i;j++) Expect(!all[i].IntersectsWith(all[j]));
    }
}
Console.WriteLine("PASS • Four edges, sample layout, collapse, minimums, 300 randomized sequences");
WorkspaceTests.Run(triple,screen);
await UpdateTests.Run();
