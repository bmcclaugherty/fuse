"""Exercise two different processes on an idle, unlocked desktop with Chrome installed."""
import ctypes as c,ctypes.wintypes as wt, time,sys,os,subprocess as sp
from pathlib import Path
u=c.windll.user32
u.SetThreadDpiAwarenessContext(c.c_void_p(-4))
D=c.windll.dwmapi
def pid(h):
    p=wt.DWORD()
    u.GetWindowThreadProcessId(h,c.byref(p))
    return p.value
def box(h):
    r=wt.RECT()
    D.DwmGetWindowAttribute(h,9,c.byref(r),16)
    return r.left,r.top,r.right,r.bottom
def find(process):
    for _ in range(125):
        hits=[]
        @c.WINFUNCTYPE(wt.BOOL,wt.HWND,wt.LPARAM)
        def test(h,l):
            if pid(h)==process.pid and u.IsWindowVisible(h) and box(h)[2]-box(h)[0]>300:hits.append(h)
            return True
        u.EnumWindows(test,0)
        if hits:return hits[0]
        time.sleep(.08)
    raise Exception('no window')
def drag(x,y,dx,dy,proc,shift=False):
    u.SetCursorPos(x,y)
    time.sleep(.15)
    assert pid(u.WindowFromPoint(wt.POINT(x,y)))==proc.pid
    if shift:u.keybd_event(16,0,0,0)
    u.mouse_event(2,0,0,0,0)
    try:
        time.sleep(.12)
        for i in range(1,51):
            u.SetCursorPos(x+round(dx*i/50),y+round(dy*i/50))
            time.sleep(.012)
        time.sleep(.35)
    finally:
        u.mouse_event(4,0,0,0,0)
        if shift:
            time.sleep(.14)
            u.keybd_event(16,0,2,0)
    time.sleep(.83)
profile=Path('recording/chrome').resolve()
profile.mkdir(parents=True,exist_ok=True)
site=profile/'sample.html'
site.write_text('<title>Fuse interoperability</title><h1>Browser window</h1>')
trace=profile/'log.txt'
trace.write_text('')
saved=wt.POINT()
u.GetCursorPos(c.byref(saved))
browser=sample=fuse=None
try:
    sample=sp.Popen([r'Showcase\bin\Release\net10.0-windows\Showcase.exe','3220','420','2'])
    a=find(sample)
    browser=sp.Popen([r'C:\Program Files\Google\Chrome\Application\chrome.exe','--user-data-dir='+str(profile),'--no-first-run','--no-default-browser-check','--disable-background-networking','--disable-sync','--app='+site.as_uri()],stderr=sp.DEVNULL)
    b=find(browser)
    fuse=sp.Popen([os.getenv("FUSE_BIN",r"Fuse\bin\Release\net10.0-windows\win-x64\Fuse.exe"),"--only-pids",str(browser.pid),str(sample.pid)],env={**os.environ,"FUSE_TRACE":str(trace)})
    time.sleep(1.3)
    for X in (3150,-2240):
        for h,dx in [(a,0),(b,880)]:
            u.ShowWindow(h,9)
            for _ in range(2):
                u.SetWindowPos(h,0,X+dx,380+dx//15,635,475,0x40)
                time.sleep(.28)
        l,r=box(a),box(b)
        dpi=u.GetDpiForWindow(a)
        gap=round(dpi*10/96)
        print('DPI',dpi,'positions',l,r,flush=True)
        drag(r[0]+230,r[1]+16,l[2]+35-r[0],0,browser,True)
        assert box(a)==l and box(b)[1]!=l[1]
        r=box(b)
        drag(r[0]+230,r[1]+16,-10,0,browser)
        l,r=box(a),box(b)
        print('joined',l,r,flush=True)
        assert abs(l[2]+gap-r[0])<=2 and abs(l[1]-r[1])<=2 and abs(l[3]-r[3])<=2
        drag(l[2]+gap//2,(l[1]+l[3])//2,74,0,fuse)
        assert abs(box(a)[2]-l[2]-74)<4 and abs(box(b)[0]-r[0]-74)<4
        u.ShowWindowAsync(b,6)
        time.sleep(.75)
        assert u.IsIconic(a)
        u.ShowWindowAsync(a,9)
        time.sleep(.95)
        assert not u.IsIconic(b)
        r=box(b)
        print("restore",box(a),r,"foreground",pid(u.GetForegroundWindow()),"sample",sample.pid,"actual owner",pid(u.WindowFromPoint(wt.POINT(r[0]+230,r[1]+16))),"expected",browser.pid,flush=True)
        if X>0:
            drag(r[0]+230,r[1]+16,106,80,browser,True)
            assert abs(box(a)[2]-r[2])<3
    u.PostMessageW(b,0x10,0,0)
    time.sleep(1)
    assert abs(box(a)[2]-r[2])<3
    print("PASS")
finally:
    u.SetCursorPos(saved.x,saved.y)
    if sample:sample.terminate()
    if browser and 'b' in globals() and pid(b)==browser.pid:u.PostMessageW(b,0x10,0,0)
    if fuse:fuse.terminate()
    print(trace.read_text())
