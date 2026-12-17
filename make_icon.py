from PIL import Image, ImageDraw
import math,sys
S=1024; im=Image.new('RGBA',(S,S),(0,0,0,0)); d=ImageDraw.Draw(im); d.rounded_rectangle((40,40,984,984),220,fill='#1B1D21')
def pen(p,w,c):
    d.line(p,fill=c,width=w,joint='curve')
    for x,y in (p[0],p[-1]): d.ellipse((x-w/2,y-w/2,x+w/2,y+w/2),fill=c)
pts=[]; t=-2.4
while t<math.pi*1.72: pts.append((500+(300+t*13)*math.cos(t),500+(268+t*11)*math.sin(t))); t+=.03
pen(pts,64,'#FF6A13')
c=[(448,372),(448,742),(540,658),(604,800),(684,764),(620,626),(744,616)]
d.polygon(c,fill='white'); d.line(c+[c[0],c[1]],fill='white',width=26,joint='curve')
im=im.resize((512,512),Image.LANCZOS); im.save(sys.argv[1]+'/icon.png'); im.save(sys.argv[1]+'/icon.ico',sizes=[(16,16),(24,24),(32,32),(48,48),(64,64),(128,128),(256,256)])
