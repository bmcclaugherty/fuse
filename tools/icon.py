from PIL import Image, ImageDraw
img=Image.new('RGBA',(256,256))
pen=ImageDraw.Draw(img)
pen.rounded_rectangle((4,4,251,251),59,fill='#122535')
for box,col in [((40,46,128,210),'#72F2CB'),((143,46,216,120),'#B5FFF1'),((143,135,216,210),'#65BBFB')]:
    pen.rounded_rectangle(box,15,fill=col)
img.save("Fuse/Fuse.ico",sizes=[(n,n) for n in (16,20,24,32,40,48,64,128,256)])
