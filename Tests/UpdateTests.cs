using Fuse;
using System.Net;
using System.Text.Json;

static class UpdateTests
{
    static void Check(bool ok,string message)
    {
        if (!ok) throw new Exception(message);
    }

    sealed class Stub : HttpMessageHandler
    {
        public int Calls;
        public HttpStatusCode Status=HttpStatusCode.OK;
        public string Json=Metadata("v9.1.2");
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct)
        {
            Calls++;
            Check(request.Method==HttpMethod.Get && request.RequestUri!.AbsoluteUri==ReleaseFeed.Latest,
                "Only the fixed release metadata endpoint should be requested");
            Check(!request.Headers.Contains("Authorization") && request.Headers.UserAgent.Count>0,"anonymous check");
            return Task.FromResult(new HttpResponseMessage(Status){ Content=new StringContent(Json) });
        }
    }

    static string Metadata(string tag,bool draft=false,bool prerelease=false) =>
        JsonSerializer.Serialize(new{tag_name=tag,draft,prerelease,html_url="https://example.invalid/untrusted"});

    public static async Task VerifyPublished(string expected)
    {
        using var client=ReleaseFeed.CreateClient();
        var release=await new ReleaseFeed(client).LatestStable(CancellationToken.None);
        Check(release.Tag==expected,"GitHub returned "+release.Tag);
        Console.WriteLine($"PASS - public feed {release.Tag} -> {release.Page}");
    }

    public static async Task Run()
    {
        var stub=new Stub();
        using var client=new HttpClient(stub);
        var feed=new ReleaseFeed(client);
        var now=DateTime.UtcNow;
        var current=new Version(0,9,0);
        var state=new UpdateState();
        foreach (var (tag,newer) in new[] {("v0.10.0",true),("v0.9.1",true),("v1.0.0",true),("v0.9.0",false),("v0.8.99",false)})
        {
            stub.Json=Metadata(tag);
            var release=await feed.LatestStable(default);
            Check(state.ShouldPrompt(release,current,false)==newer,"version "+tag);
            Check(release.Page=="https://github.com/bmcclaugherty/fuse/releases/tag/"+tag,"release page");
        }
        foreach (var invalid in new[] {Metadata("v0.10.0",true),Metadata("v1.0.0",false,true),Metadata("v1.0.0-rc1"),
            Metadata("v01.1.0"),Metadata("v4.0.0/../../other"),Metadata("v1.0"),"{}", "not json"})
        {
            stub.Json=invalid;
            try { await feed.LatestStable(default); throw new Exception("Accepted "+invalid); }
            catch(Exception ex) when (ex is InvalidDataException or JsonException) { }
        }
        foreach(var status in new[] {HttpStatusCode.NotFound,HttpStatusCode.Redirect,HttpStatusCode.Forbidden,
            HttpStatusCode.TooManyRequests,HttpStatusCode.ServiceUnavailable})
        {
            stub.Status=status;
            try { await feed.LatestStable(default); throw new Exception("Accepted HTTP "+status); }
            catch(HttpRequestException ex){Check(ex.StatusCode==status,"HTTP status");}
        }
        var dir=Directory.CreateTempSubdirectory("fuse-check-test-");
        string path=Path.Combine(dir.FullName,"update-check.json");
        try
        {
            var next=new StableRelease(new Version(0,10,0));
            var skip=new UpdateState(now.AddDays(1),next.Tag);
            Check(skip.Save(path) && UpdateState.Load(path)==skip,"persistence");
            Check(!skip.Due(now) && skip.Due(now.AddDays(1)),"cadence");
            Check(!skip.ShouldPrompt(next,current,false) && skip.ShouldPrompt(next,current,true),"manual override");
            Check(skip.ShouldPrompt(new(new Version(0,10,1)),current,false),"skip just one version");
            File.WriteAllText(path,"{");
            Check(UpdateState.Load(path).Due(now),"bad state");
        }
        finally { File.Delete(path); dir.Delete(); }
        Console.WriteLine("PASS - release versions, metadata, HTTP errors, fixed URL, daily schedule and skip");
    }

    // Run on demand on a Windows desktop. No live URLs are opened.
    public static void ExerciseUI()
    {
        Exception? failure=null;
        var thread=new Thread(()=>{
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            Application.EnableVisualStyles();
            using var menu=new ContextMenuStrip();
            var folder=Directory.CreateTempSubdirectory("fuse-prompt-");
            string path=Path.Combine(folder.FullName,"check.json");
            var handler=new Stub();
            var links=new List<string>();
            bool idle=false;
            using var controller=new UpdateController(menu,SystemIcons.Application,true,false,()=>idle,
                new HttpClient(handler),path,links.Add);
            using var start=new System.Windows.Forms.Timer {Interval=100};
            start.Tick+=async (_,_)=>{
                start.Stop();
                try
                {
                    UpdatePrompt Prompt()=>Application.OpenForms.OfType<UpdatePrompt>().Single();
                    void Press(string name)=>Prompt().Controls.OfType<Button>().Single(b=>b.Text==name).PerformClick();
                    await controller.Tick();
                    Check(handler.Calls==0,"busy desktop");
                    idle=true;
                    controller.SetEnabled(false);
                    await controller.Tick();
                    Check(handler.Calls==0,"disabled checks");
                    controller.SetEnabled(true);
                    await controller.Tick();
                    await Task.Delay(350);
                    Check(handler.Calls==1 && links.Count==0,"metadata only");
                    if(Environment.GetEnvironmentVariable("FUSE_PROMPT_CAPTURE") is string image)
                    {
                        using var view=new Bitmap(Prompt().Width,Prompt().Height);
                        Prompt().DrawToBitmap(view,new Rectangle(Point.Empty,view.Size));
                        view.Save(image,System.Drawing.Imaging.ImageFormat.Png);
                    }
                    Press("Skip this version");
                    Check(UpdateState.Load(path).SkippedTag=="v9.1.2" && links.Count==0,"skip");
                    await controller.Tick();
                    Check(handler.Calls==1,"daily throttle");
                    menu.Items[0].PerformClick();
                    await Task.Delay(100);
                    Press("Remind me later");
                    Check(UpdateState.Load(path).SkippedTag==null && links.Count==0,"remind");
                    menu.Items[0].PerformClick();
                    await Task.Delay(100);
                    Press("View release");
                    Check(links.Single()=="https://github.com/bmcclaugherty/fuse/releases/tag/v9.1.2","open after click only");
                    Check(handler.Calls==3,"no package downloads");
                }
                catch(Exception ex){failure=ex;}
                finally
                {
                    File.Delete(path);
                    folder.Delete();
                    Application.ExitThread();
                }
            };
            start.Start();
            Application.Run();
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure!=null) throw failure;
        Console.WriteLine("PASS - real prompt, disabled checks, skip, remind, view and no downloads");
    }
}
