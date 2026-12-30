"""Desktop integration test. Run on an unlocked, idle Windows desktop."""
import ctypes as c, ctypes.wintypes as wt, os, time, math, subprocess as sp, sys, pathlib
from pathlib import Path
u=c.windll.user32
u.SetThreadDpiAwarenessContext(c.c_void_p(-4))
d=c.windll.dwmapi
capture='--record' in sys.argv
X,Y=map(int,os.environ.get("FUSE_STAGE","2970,145").split(","))
out=Path('recording').resolve()
out.mkdir(exist_ok=True)
trace=out/'trace.log'
trace.write_text('')
speed=1 if capture else .48
def pos():
    p=wt.POINT()
    u.GetCursorPos(c.byref(p))
    return p.x,p.y
def owner(h):
    p=wt.DWORD()
    u.GetWindowThreadProcessId(h,c.byref(p))
    return p.value
def rect(h):
    r=wt.RECT()
    d.DwmGetWindowAttribute(h,9,c.byref(r),16)
    return (r.left-X,r.top-Y,r.right-X,r.bottom-Y)
def at(x,y):
    return u.WindowFromPoint(wt.POINT(x+X,y+Y))
def wait(t): time.sleep(t*speed)
def pointer(x,y,sec):
    x0,y0=pos()
    x+=X;y+=Y
    t0=time.perf_counter()
    while True:
        f=min(1,(time.perf_counter()-t0)/(sec*speed))
        k=f*f*(3-2*f)
        u.SetCursorPos(round(x0+(x-x0)*k),round(y0+(y-y0)*k))
        if f==1: break
        time.sleep(.008)
def shot(name):
    if capture:return
    from PIL import ImageGrab
    ImageGrab.grab((X,Y,X+1680,Y+1080),all_screens=True).resize((1008,648)).save(out/(name+'.png'))
def mark(i):
    u.SendMessageW(bg,0x8051,i,0)
    wait(.28)
def drag(x,y,dx,dy,t=1,hold=.32,key=False):
    pointer(x,y,.59)
    wait(.14)
    h=at(x,y)
    print('drag',x,y,dx,dy,'hwnd',h,'pid',owner(h),flush=True)
    assert owner(h) in allowed and h!=bg
    if key: u.keybd_event(17,0,0,0)
    u.mouse_event(2,0,0,0,0)
    try:
        wait(.14)
        pointer(x+dx,y+dy,t)
        wait(hold)
        if hold>.5:shot('preview')
    finally:
        u.mouse_event(4,0,0,0,0)
        time.sleep(.13)
        if key:u.keybd_event(17,0,2,0)
    time.sleep(.65)
    print('tiles',rect(a),rect(b),rect(k),flush=True)
def get(title):
    for i in range(100):
        hwnd=u.FindWindowW(None,title)
        if hwnd and owner(hwnd)==demo.pid and u.IsWindowVisible(hwnd):return hwnd
        time.sleep(.05)
    raise Exception(title)
def check():
    l,m,n=map(rect,(a,b,k))
    assert abs(l[2]+10-m[0])<=2 and abs(m[0]-n[0])<=2 and abs(m[2]-n[2])<=2
    assert abs(m[3]+10-n[1])<=2 and abs(l[1]-m[1])<=2 and abs(l[3]-n[3])<=2

saved=pos()
demo=fuse=ff=None
try:
    demo=sp.Popen([r"Showcase\bin\Release\net10.0-windows\Showcase.exe",str(X),str(Y)])
    bg,a,b,k=map(get,["Fuse / Studio","Fieldnotes   –   Madeira","Trip checklist","Contact sheet"])
    fuse=sp.Popen([r"Fuse\bin\Release\net10.0-windows\win-x64\Fuse.exe" if os.getenv("FUSE_DEV") else r"dist\Fuse.exe","--only-pids",str(demo.pid)],env={**os.environ,"FUSE_TRACE":str(trace)})
    allowed={demo.pid,fuse.pid}
    time.sleep(1.5)
    for h in [bg,a,b,k]:u.SetWindowPos(h,0,0,0,0,0,0x43)
    time.sleep(.32)
    print('initial',rect(bg),rect(a),rect(b),rect(k),u.GetDpiForWindow(bg),flush=True)
    assert rect(bg)==(0,0,1680,1080) and fuse.poll()==None
    for x in (5,1675):
        for y in (5,1075):assert at(x,y)==bg
    pointer(994,370,.16)
    shot('start')
    if capture:
        ff=sp.Popen(['ffmpeg','-hide_banner','-loglevel','error','-y','-f','gdigrab','-framerate','30','-offset_x',str(X),'-offset_y',str(Y),'-video_size','1680x1080','-draw_mouse','1','-i','desktop','-vf','fps=30','-c:v','libx264','-preset','veryfast','-crf','16','-pix_fmt','yuv420p','-movflags','+faststart',str(out/'raw.mp4')],stdin=sp.PIPE)
        time.sleep(1.25)
        assert ff.poll()==None
    l,m,n=map(rect,(a,b,k))
    drag(m[0]+165,m[1]+15,l[2]+27-m[0],3,1.23,.83)
    shot('pair')
    l,m,n=map(rect,(a,b,k))
    assert abs(l[2]+10-m[0])<=2 and abs(l[3]-m[3])<=2
    mark(1)
    drag(n[0]+165,n[1]+15,m[0]+8-n[0],m[3]+26-n[1],1.12,.86)
    shot('three')
    check()
    mark(2)
    l,m,n=map(rect,(a,b,k))
    drag(l[2]+5,(l[1]+l[3])//2,-158,0,1.07)
    shot('resize')
    check()
    assert abs(rect(a)[2]-l[2]+158)<5
    mark(3)
    l,m,n=map(rect,(a,b,k))
    drag((m[0]+m[2])//2,m[3]+5,0,-84,.9)
    check()
    assert abs(rect(b)[3]-m[3]+84)<5
    mark(4)
    l,m,n=map(rect,(a,b,k))
    drag(l[0]+240,l[1]+15,145,22,1.22)
    shot('move')
    check()
    assert abs(rect(k)[0]-n[0]-145)<4
    mark(5)
    l=rect(a)
    pointer(l[2]-115,l[1]+15,.65)
    wait(.36)
    assert at(l[2]-115,l[1]+15)==a
    u.mouse_event(2,0,0,0,0)
    time.sleep(.09)
    u.mouse_event(4,0,0,0,0)
    time.sleep(.86)
    assert all(u.IsIconic(h) for h in (a,b,k))
    mark(6)
    wait(.54)
    u.ShowWindowAsync(a,9)
    time.sleep(1.08)
    check()
    mark(7)
    n=rect(k)
    drag(n[0]+185,n[1]+15,205,38,1.1,.32,True)
    assert abs(rect(k)[0]-n[0]-205)<5 and abs(rect(b)[3]-rect(a)[3])<=2
    pointer(1520,880,.5)
    shot('detached')
    wait(1.38)
    print('PASS')
finally:
    if ff and ff.poll()==None:
        ff.communicate(b'q',timeout=15)
    u.SetCursorPos(*saved)
    if fuse is not None and fuse.poll()==None:fuse.terminate()
    if demo is not None and demo.poll()==None:demo.terminate()
    print("\n".join(row for row in trace.read_text().splitlines() if "applying" not in row))
