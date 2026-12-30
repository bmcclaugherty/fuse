"""Windows integration test. Use a dedicated idle desktop. Only controls test processes."""
import ctypes as c
from ctypes import wintypes as wt
import json
import os
from pathlib import Path
import subprocess as sp
import tempfile
import time

u=c.windll.user32
u.SetThreadDpiAwarenessContext(c.c_void_p(-4))
d=c.windll.dwmapi
X,Y=map(int,os.getenv("FUSE_STAGE","2970,145").split(","))
exe=os.getenv("FUSE_BIN",r"dist\Fuse.exe")
showcase=r"Showcase\bin\Release\net10.0-windows\Showcase.exe"
stage=[(90,150,1),(945,165,2),(865,630,3),(1480,450,1)]
apps=[]
saved=wt.POINT()
u.GetCursorPos(c.byref(saved))
fuse=None
work=Path(tempfile.mkdtemp(prefix="fuse-workspace-"))
path=work/"workspaces.json"
trace=work/"trace.log"

def owner(h):
    p=wt.DWORD()
    u.GetWindowThreadProcessId(h,c.byref(p))
    return p.value

def title(h):
    s=c.create_unicode_buffer(512)
    u.GetWindowTextW(h,s,512)
    return s.value

def handles(proc, parent=0):
    out=[]
    @c.WINFUNCTYPE(wt.BOOL,wt.HWND,wt.LPARAM)
    def enum(h,_):
        if owner(h)==proc.pid and u.IsWindowVisible(h):out.append(h)
        return True
    if parent:u.EnumChildWindows(parent,enum,0)
    else:u.EnumWindows(enum,0)
    return out

def box(h):
    r=wt.RECT()
    d.DwmGetWindowAttribute(h,9,c.byref(r),16)
    return r.left,r.top,r.right,r.bottom

def wait(fn,desc,seconds=7):
    end=time.monotonic()+seconds
    while time.monotonic()<end:
        v=fn()
        if v:return v
        time.sleep(.08)
    if fuse:
        for h in handles(fuse):
            print(title(h),[(title(a),u.IsWindowEnabled(a)) for a in handles(fuse,h)])
    raise AssertionError(desc)

def find(name,parent=0):
    return wait(lambda: next((h for h in handles(fuse,parent) if title(h)==name),0),name)

def click(parent,name):
    h=find(name,parent)
    assert u.IsWindowEnabled(h),name
    u.PostMessageW(h,0xf5,0,0)
    time.sleep(.27)

def drag(x,y,dx,dy,expected):
    u.SetCursorPos(x,y)
    time.sleep(.12)
    assert owner(u.WindowFromPoint(wt.POINT(x,y)))==expected
    u.mouse_event(2,0,0,0,0)
    try:
        time.sleep(.12)
        for i in range(1,31):
            u.SetCursorPos(x+round(dx*i/30),y+round(dy*i/30))
            time.sleep(.014)
        time.sleep(.3)
    finally:u.mouse_event(4,0,0,0,0)
    time.sleep(.65)

def launch(i):
    x,y,mode=stage[i]
    p=sp.Popen([showcase,str(X+x),str(Y+y),str(mode)])
    apps.append(p)
    h=wait(lambda:next((h for h in handles(p) if box(h)[2]-box(h)[0]>250),0),"sample window")
    if i==3:u.SendMessageW(h,12,0,"Fourth window")
    return h

def start(dialog,window_ids):
    global fuse
    args=[exe]+(["--workspaces"] if dialog else [])+["--only-pids",*[str(owner(h)) for h in window_ids]]
    fuse=sp.Popen(args,env={**os.environ,"FUSE_TEST_DIR":str(work),"FUSE_TRACE":str(trace)})
    if dialog:return find("Fuse  /  Workspaces")
    time.sleep(.6)
    assert fuse.poll()==None

def stop():
    if fuse and fuse.poll()==None:
        fuse.terminate()
        fuse.wait(5)

def shot(h,name):
    if os.getenv("FUSE_TEST_SHOTS"):
        from PIL import ImageGrab
        Path("recording").mkdir(exist_ok=True)
        u.SetWindowPos(h,c.c_void_p(-1),X+60,Y+40,0,0,0x41)
        time.sleep(.45)
        ImageGrab.grab(box(h),all_screens=True).save(Path('recording')/name)
        u.SetWindowPos(h,c.c_void_p(-2),0,0,0,0,0x13)

def geometry(windows):return [box(h) for h in windows]

try:
    a,b,k,j=windows=[launch(i) for i in range(4)]
    dialog=start(True,windows)
    u.SetWindowPos(dialog,0,X+10,Y+4,0,0,0x41)
    time.sleep(.6)
    l,m,n,r=geometry(windows)
    drag(m[0]+185,m[1]+16,l[2]+26-m[0],0,owner(b))
    l,m,n,r=geometry(windows)
    assert l[2]+10==m[0] and l[1]==m[1]
    drag(n[0]+160,n[1]+16,m[0]+20-n[0],m[3]+22-n[1],owner(k))
    l,m,n,r=geometry(windows)
    assert n[0]==m[0] and m[3]+10==n[1]
    # Add the fourth tile on the left, then adjust an internal divider.
    drag(r[0]+130,r[1]+16,l[0]+18-r[0],l[3]+23-r[1],owner(j))
    l,m,n,r=geometry(windows)
    assert l[3]+10==r[1] and l[0]==r[0],geometry(windows)
    drag(l[2]+5,l[1]+165,83,0,fuse.pid)
    expected=geometry(windows)
    assert expected[0][2]==l[2]+83
    print("Grouped four independent processes",expected,flush=True)
    click(dialog,"Save current…")
    prompt=find("Save workspace")
    def edit():
        for h in handles(fuse,prompt):
            t=c.create_unicode_buffer(256)
            u.GetClassNameW(h,t,256)
            if "EDIT" in t.value.upper():return h
    u.SendMessageW(wait(edit,"name field"),12,0,"Research")
    click(prompt,"Save")
    wait(path.exists,"saved layout")
    click(dialog,"Restore this workspace when Fuse starts")
    wait(lambda:json.loads(path.read_text())["Startup"]=="Research","startup opt-in")
    shot(dialog,"workspace.png")
    click(dialog,"Rename…")
    prompt=find("Rename workspace")
    u.SendMessageW(wait(edit,"rename field"),12,0,"Planning")
    click(prompt,"Save")
    wait(lambda:json.loads(path.read_text())["Startup"]=="Planning","rename startup workspace")
    click(dialog,"Update layout")
    confirm=find("Workspaces")
    u.PostMessageW(confirm,0x111,6,0)
    time.sleep(.4)
    assert not u.IsWindow(confirm)
    print("Saved workspace and enabled automatic restore",flush=True)
    stop()
    for p in apps:p.terminate();p.wait(5)
    a,b,k,j=windows=[launch(i) for i in range(4)]
    initial=geometry(windows)
    assert initial!=expected
    dialog=start(True,windows[:3])
    click(dialog,"Restore")
    picker=find("Fuse  /  Match windows")
    assert not u.IsWindowEnabled(find("Restore",picker))
    assert geometry(windows)==initial
    shot(picker,"missing.png")
    click(picker,"Cancel")
    stop()
    print("Missing-window check passed",flush=True)
    u.ShowWindow(k,0)
    start(False,windows)
    time.sleep(2.35)
    assert geometry(windows[:2])==initial[:2]
    u.ShowWindow(k,4)
    wait(lambda:geometry(windows)==expected,"startup restore",10)
    time.sleep(.8)
    print("Restarted Fuse and all apps, recovered exact layout",flush=True)
    l,m,n,r=expected
    drag(l[2]+5,l[1]+130,-47,0,fuse.pid)
    assert box(a)[2]==l[2]-47 and box(b)[0]==m[0]-47
    stop()
    u.ShowWindowAsync(b,6)
    time.sleep(.55)
    dialog=start(True,windows)
    click(dialog,"Restore")
    wait(lambda:geometry(windows)==expected,"manual restore")
    wait(lambda:not u.IsWindow(dialog),"manual restore completed")
    stop()
    dialog=start(True,windows)
    click(dialog,"Delete…")
    confirm=find("Workspaces")
    u.PostMessageW(confirm,0x111,6,0)
    wait(lambda:json.loads(path.read_text())["Items"]==[],"delete workspace")
    assert json.loads(path.read_text())["Startup"]==None and geometry(windows)==expected
    print("PASS - Save, rename, update, delete, manual and automatic restore, minimized member, new handles and divider interaction")
finally:
    stop()
    for p in apps:
        if p.poll()==None:p.terminate()
    u.SetCursorPos(saved.x,saved.y)
    if trace.exists():print(trace.read_text())
    print("Test data:",work)
