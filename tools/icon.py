import numpy as np, math
from PIL import Image, ImageDraw, ImageFont, ImageFilter
S=2048
def grad(stops,h,w):
    y=np.linspace(0,1,h)[:,None]
    out=np.zeros((h,w,3))
    for i in range(len(stops)-1):
        a,ca=stops[i]; b,cb=stops[i+1]
        m=((y>=a)&(y<=b)).astype(float); k=np.clip((y-a)/(b-a),0,1)
        out+=m[:,:,None]*(np.array(ca)*(1-k[:,:,None])+np.array(cb)*k[:,:,None])
    return out
def background(w,h):
    sky=grad([(0,(18,10,48)),(0.38,(92,22,78)),(0.64,(214,74,52)),(0.78,(250,160,60)),(1.0,(250,160,60))],h,w)
    im=Image.fromarray(np.clip(sky,0,255).astype(np.uint8))
    d=ImageDraw.Draw(im)
    # the sun, low behind the city
    cx,cy,r=w*0.62,h*0.66,w*0.20
    glow=Image.new('L',(w,h),0); gd=ImageDraw.Draw(glow)
    gd.ellipse([cx-r*1.7,cy-r*1.7,cx+r*1.7,cy+r*1.7],fill=120)
    glow=glow.filter(ImageFilter.GaussianBlur(w*0.05))
    im=Image.composite(Image.new('RGB',(w,h),(255,200,110)),im,glow)
    d=ImageDraw.Draw(im)
    d.ellipse([cx-r,cy-r,cx+r,cy+r],fill=(255,214,120))
    # the skyline in black: pyramids, buildings, minaret, dome, Cairo Tower
    ink=(16,10,22); g=h*0.86
    d.polygon([(w*-0.05,g),(w*0.13,h*0.60),(w*0.31,g)],fill=(40,20,36))
    d.polygon([(w*0.16,g),(w*0.27,h*0.66),(w*0.38,g)],fill=(30,16,30))
    import random; random.seed(4)
    x=w*0.0
    while x<w:
        bw=w*random.uniform(0.05,0.09); bh=h*random.uniform(0.05,0.15)
        d.rectangle([x,g-bh,x+bw,h],fill=ink)
        for wy in np.arange(g-bh+h*0.012,g-h*0.008,h*0.022):
            for wx in np.arange(x+bw*0.15,x+bw*0.85,bw*0.25):
                if random.random()<0.45: d.rectangle([wx,wy,wx+bw*0.1,wy+h*0.008],fill=(255,190,90))
        x+=bw+w*0.004
    # a minaret and a dome on the left
    mx=w*0.40; d.rectangle([mx,h*0.55,mx+w*0.022,g],fill=ink); d.polygon([(mx-w*0.004,h*0.55),(mx+w*0.011,h*0.50),(mx+w*0.026,h*0.55)],fill=ink)
    d.rectangle([mx-w*0.008,h*0.62,mx+w*0.030,h*0.63],fill=ink)
    d.pieslice([w*0.43,h*0.66,w*0.55,h*0.78],180,360,fill=ink); d.rectangle([w*0.43,h*0.72,w*0.55,g],fill=ink)
    # Cairo Tower: a lattice shaft and the lotus top
    tx=w*0.80
    d.polygon([(tx-w*0.028,g),(tx-w*0.016,h*0.40),(tx+w*0.016,h*0.40),(tx+w*0.028,g)],fill=ink)
    d.polygon([(tx-w*0.05,h*0.40),(tx-w*0.030,h*0.34),(tx+w*0.030,h*0.34),(tx+w*0.05,h*0.40)],fill=ink)
    d.rectangle([tx-w*0.004,h*0.27,tx+w*0.004,h*0.34],fill=ink)
    d.rectangle([0,g,w,h],fill=ink)
    return im
def text_layer(w,h):
    lay=Image.new('RGBA',(w,h),(0,0,0,0))
    d=ImageDraw.Draw(lay)
    fL=ImageFont.truetype('/usr/share/fonts/truetype/google-fonts/ofl/anton/Anton-Regular.ttf',int(h*0.33))
    fA=ImageFont.truetype('/home/claude/elosta-game/assets/f/kufi_b.ttf',int(h*0.17),layout_engine=ImageFont.Layout.RAQM)
    def put(txt,font,cy,fill,stroke,sw,**kw):
        bb=d.textbbox((0,0),txt,font=font,stroke_width=sw,**kw)
        x=(w-(bb[2]-bb[0]))/2-bb[0]; y=cy-(bb[3]-bb[1])/2-bb[1]
        d.text((x+w*0.012,y+h*0.016),txt,font=font,fill=(0,0,0,170),stroke_width=sw,stroke_fill=(0,0,0,170),**kw)
        d.text((x,y),txt,font=font,fill=fill,stroke_width=sw,stroke_fill=stroke,**kw)
    put('GTA',fL,h*0.27,(255,255,255,255),(20,8,30,255),int(h*0.012))
    put('مصري',fA,h*0.53,(255,206,84,255),(40,12,20,255),int(h*0.010),direction='rtl',language='ar')
    return lay
bg=background(S,S); tl=text_layer(S,S)
full=bg.convert('RGBA'); full.alpha_composite(tl)
full.resize((1024,1024),Image.LANCZOS).convert('RGB').save('icon_1024.png')
# Android adaptive layers: 432 px, art inside the middle 66 %
bgA=background(S,S).resize((432,432),Image.LANCZOS); bgA.save('adaptive_bg.png')
fg=Image.new('RGBA',(S,S),(0,0,0,0)); inner=text_layer(int(S*0.66),int(S*0.66))
fg.alpha_composite(inner,(int(S*0.17),int(S*0.17)))
fg.resize((432,432),Image.LANCZOS).save('adaptive_fg.png')
print('ok')
