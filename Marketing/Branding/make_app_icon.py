import sys
from PIL import Image, ImageFilter, ImageDraw
S=sys.argv[1]
art=Image.open('Marketing/SteamCapsules/v3/master/master_keyart_3840x2160.png').convert('RGB'); f=3840/900
logo=Image.open('Marketing/SteamCapsules/UPLOAD/2_library/library_logo_1280x315.png').convert('RGBA')
# split REEF / RUN by colour in the overlap band
px=logo.load(); W,H=logo.size
reef=Image.new('RGBA',logo.size); run=Image.new('RGBA',logo.size); pr=reef.load(); pu=run.load()
for y in range(H):
    for x in range(W):
        r,g,b,a=px[x,y]
        if not a: continue
        if x<690: is_run=False
        elif x>735: is_run=True
        else: is_run = (g+b)/2 - r > 25   # teal fill / teal shadow vs white / slate
        (pu if is_run else pr)[x,y]=(r,g,b,a)
reef=reef.crop(reef.getbbox()); run=run.crop(run.getbbox())

def bg(cx,cy,s,N=1024):
    return art.crop((int(cx*f),int(cy*f),int((cx+s)*f),int((cy+s)*f))).resize((N,N),Image.LANCZOS).convert('RGBA')
def shade(im,frac):  # darken the bottom for the title, like the capsule
    N=im.size[0]; g=Image.new('L',(1,N))
    for y in range(N): g.putpixel((0,y),int(150*max(0,(y/N-frac)/(1-frac))**1.3))
    return Image.alpha_composite(im,Image.merge('RGBA',[Image.new('L',(N,N),c) for c in (4,22,38)]+[g.resize((N,N))]))
def put(im,t,x,y):
    sh=Image.new('RGBA',im.size); m=Image.new('L',im.size); m.paste(t.getchannel('A'),(x+8,y+12))
    sh.putalpha(m.filter(ImageFilter.GaussianBlur(14)).point(lambda v:v*0.55)); im=Image.alpha_composite(im,sh)
    im.alpha_composite(t,(x,y)); return im
def sc(t,w): return t.resize((w,round(t.height*w/t.width)),Image.LANCZOS)

N=1024
# A: one line along the bottom
a=shade(bg(398,128,330),0.55); full=sc(logo.crop(logo.getbbox()),940)
a=put(a,full,(N-full.width)//2,N-full.height-60)
# B: stacked REEF / RUN, shark above
b=shade(bg(386,133,372),0.42); k=720/reef.width; R1=sc(reef,720); R2=sc(run,round(run.width*k))
gap=-18; top=N-(R1.height+R2.height+gap)-38
b=put(b,R1,(N-R1.width)//2,top); b=put(b,R2,(N-R2.width)//2,top+R1.height+gap)
sheet=Image.new('RGB',(2*296+20,256+20+80),(30,30,30))
for i,(n,im) in enumerate((('A',a),('B',b))):
    t=im.resize((256,256),Image.LANCZOS); t.save(f'{S}/icon_{n}.png'); X=20+i*296; sheet.paste(t,(X,20))
    for j,sz in enumerate((64,48,32,16)): sheet.paste(im.resize((sz,sz),Image.LANCZOS),(X+[0,72,128,168][j],290))
sheet.save(f'{S}/title_sheet.png')
