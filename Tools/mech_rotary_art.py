"""Make independent, textured G3 game art in the coordinates of the inventory illustrations."""
import math
import numpy as np


class Surface:
    """Faceted sprite-space profiles. Pixel x runs along local Z in Unity."""
    def __init__(self,origin,scale):
        self.origin,self.scale=origin,scale
        self.v,self.uv,self.faces=[],[],[]

    def face(self,points,tex):
        i=len(self.v)
        self.v.extend(points)
        self.uv.extend(tex)
        self.faces.append((i,i+1,i+2))
        if len(points)==4:self.faces.append((i,i+2,i+3))

    def loft(self,sections,rect,shape,offset=(0,0),repeat=0):
        x0,y0,x1,y1=rect
        ox,oy=offset
        count=len(shape)
        a,b=sections[0][0],sections[-1][0]
        def ring(section):
            z,w,h=section[:3]
            dy=section[3] if len(section)>3 else 0
            dx=section[4] if len(section)>4 else 0
            return [(ox+dx+w*x,oy+dy+h*y,z) for x,y in shape]
        def side(z,index):
            f=(1-shape[index%count][1])*.5
            if repeat:
                # Wrap the same painted stripe around the top as well as the sides.
                f=(index%repeat)/repeat if (index//repeat)%2==0 else 1-(index%repeat)/repeat
            return (x0+(x1-x0)*(z-a)/(b-a),y0+(y1-y0)*f)
        for lo,hi in zip(sections,sections[1:]):
            r,s=ring(lo),ring(hi)
            for i in range(count):
                j=(i+1)%count
                self.face([r[i],r[j],s[j],s[i]],
                    [side(lo[0],i),side(lo[0],i+1),side(hi[0],i+1),side(hi[0],i)])
        for section,step in ((sections[0],-1),(sections[-1],1)):
            pts=ring(section)
            center=np.mean(pts,axis=0)
            mid=((x0+x1)*.5,(y0+y1)*.5)
            cap=[(mid[0]+x*(x1-x0)*.47,mid[1]-y*(y1-y0)*.47) for x,y in shape]
            for i in range(count):
                j=(i+step)%count
                self.face([center,pts[i],pts[j]],[mid,cap[i],cap[j]])

    def round(self,sections,rect,offset=(0,0),repeat=0,steps=16):
        angles=[math.tau*i/steps for i in range(steps)]
        self.loft([(z,r,r) for z,r in sections],rect,[(math.cos(t),math.sin(t)) for t in angles],offset,repeat)

    def panel(self,start,end,w,h,rect,offset=(0,0),rise=0,bevel=.7):
        shape=[(1,.7),(.7,1),(-.7,1),(-1,.7),(-1,-.7),(-.7,-1),(.7,-1),(1,-.7)]
        e=min(bevel,w*.35,h*.35,(end-start)*.24)
        self.loft([(start,w-e,h-e),(start+e,w,h),(end-e,w,h,rise),(end,w-e,h-e,rise)],rect,shape,offset)

    def export(self,save,name,source):
        p=(np.array(self.v)-[0,0,self.origin])*self.scale
        uv=np.asarray(self.uv)/[260,110]
        uv[:,1]=1-uv[:,1]
        faces=np.asarray(self.faces)
        a,b,c=p[faces].transpose(1,0,2)
        n=np.zeros_like(p)
        flat=np.cross(b-a,c-a)
        for idx in faces.T:np.add.at(n,idx,flat)
        n/=np.maximum(1e-9,np.linalg.norm(n,axis=1,keepdims=True))
        save(name,p,n,uv,[faces],source)


def make_art(lib,folder,save):
    # The A04 item links to sketch 3. Its matching full-color icon is absent.
    # Sample the finish from the verified fourth G3 illustration for that variant.
    items=lib.rows('Item')
    for version,item_id in [(1,882101),(2,882113),(4,1882101)]:
        record=items[item_id]
        key='G3_A0'+str(version)
        assert record['resource'].startswith('RW_3Gatlin_A0'+str(version)+'_')
        art='ui/images/icon/item/icon_wp_3gatlin_'+str(version)
        sketch='ui/images/gunsketch/'+record['sketchSprite'].lower()
        lib.read(sketch)
        texture=next(o.read().image for o in lib.read(art).objects if o.type.name=='Texture2D')
        assert texture.size==(260,110)
        if version==4:texture.save(folder/'G3_A04Paint.png')
        source='Reconstructed / '+record['resource']+' / '+sketch+' / finish '+art
        # Silhouette landmarks are measured on the 260 by 110 sprite canvas.
        start,tip={1:(129,237),2:(117,241),4:(144,250)}[version]
        origin={1:82,2:73,4:89}[version]
        scale=1.065/(tip-origin)
        body=Surface(origin,scale)
        wheel=Surface(origin,scale)
        trim={1:(106,36,123,47),2:(95,36,112,46),4:(73,50,85,57)}[version]
        silver={1:(56,31,74,55),2:(51,29,75,54),4:(36,28,65,48)}[version]
        dark={1:(105,52,121,63),2:(83,54,93,60),4:(39,51,64,59)}[version]
        steel={1:(85,25,103,39),2:(75,27,94,37),4:(73,48,85,57)}[version]
        line={1:(76,33,82,62),2:(27,32,33,60),4:(40,45,60,51)}[version]
        if version==1:
            body.panel(24,56,16,14,(26,31,53,53))
            body.round([(43,16),(49,20),(53,21),(74,21),(78,18)],silver)
            body.round([(52,20),(53,21.6),(56,21.6),(57,21)],dark)
            body.round([(74,20),(75,22),(82,22),(83,20)],line,repeat=4)
        elif version==2:
            body.round([(20,14),(25,19),(31,20),(73,20),(78,17)],silver)
            body.round([(25,19),(26,21),(32,21),(33,20)],line,repeat=4)
            body.round([(47,20),(48,21),(51,21),(52,20)],dark)
            for u in range(56,73,4):
                body.panel(u,u+2,7,1.5,dark,(0,19.5))
        else:
            body.panel(14,81,18,17,(25,29,69,60))
            body.panel(19,31,19,18,steel)
            body.panel(32,68,18.6,15,(35,28,65,58))
            body.round([(68,16),(70,19),(79,19),(81,16)],silver)
            # The A04 painting shows a white chevron below a dark crown.
            ivory=(38,31,61,39)
            saffron=(101.5,35.5,103.5,36.5)
            for side in (-1,1):
                x=side*16
                body.panel(84,116,2.8,2.7,steel,(x,-8),rise=25)
                body.panel(85,110,2.8,2.6,ivory,(x,-6),rise=24)
                body.panel(97,111,2.9,2.9,ivory,(x,35),rise=-17)
                body.panel(86,92,3.3,3.4,saffron,(x,-5),rise=6)
                body.panel(95,117,2.8,2.5,dark,(x,-16))
                body.panel(91,118,1.5,1.1,line,(x,-18))
            body.panel(94,101,18.8,1.9,steel,(0,35))
            body.panel(94,101,19,1,dark,(0,37))
        # Rectangular faceplates, inset dark ribs and lower silhouette.
        c=start-25
        body.panel(c-28,c+5,14,14,steel)
        body.panel(c-2,start,17,20,steel if version==4 else (c+2,27,start-4,60))
        body.panel(c-2,c+1,17.8,20.5,dark)
        body.panel(start-4,start,17.7,19.6,steel)
        body.panel(c+2,start-5,10,1.5,trim,(0,20))
        body.panel(c-23,c+1,8,2,steel,(0,15))
        for d in (-19,-14,-9,-4):
            body.panel(c+d,c+d+2,8.8,2.7,dark,(0,15))
        for sign in (-1,1):
            body.panel(c+1,start-5,1.5,7,trim,(sign*17,3))
            for j in range(4):
                body.panel(c+2,start-5,1.5,1,steel,(sign*17,-6-j*3))
            body.panel(c-25,c,2,3.3,silver,(sign*13,-8))
        body.panel(c-42,c-22,5,4,steel,(0,-47),rise=31)
        body.panel(c-43,c-34,6,3,dark,(0,-48))
        if version==4:
            body.panel(65,111,4,2,steel,(0,-47))
            body.panel(106,124,4,2.5,dark,(0,-47),rise=31)
            for u in (124,134):
                body.panel(u,u+2.8,18.9,20.7,dark)
            for sign in (-1,1):
                body.panel(145,235,1.4,1.5,steel,(sign*7,-11))
            body.panel(239,243,1.7,4.2,dark,(0,14.6))
        body.round([(start-2,14),(start,15),(start+3,15),(start+5,13)],steel)
        bands={1:[186,221],2:[138,181,226],4:[169,198,228]}[version]
        for z in bands:
            body.round([(z-2.7,11.6),(z-1.8,12.6),(z+1.8,12.6),(z+2.7,11.6)],steel)
            body.round([(z-1,12.8),(z+1,12.8)],trim)
        # One painted moving strip, instantiated three times by the visual rig.
        strip={1:(139,34,182,40),2:(143,34,177,40),4:(151,45,168,50)}[version]
        wheel.round([(start,4.3),(tip-7,4.3)],strip,(0,7.3),steps=12)
        wheel.round([(tip-9,4.4),(tip-8,5),(tip-2,5),(tip,4.4)],trim,(0,7.3),steps=12)
        wheel.round([(tip-.2,3.5),(tip+.2,3.5)],dark,(0,7.3),steps=12)
        body.export(save,key,source)
        wheel.export(save,key+'_Spin',source)
