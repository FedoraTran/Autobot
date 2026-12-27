"""Create volumetric fallback meshes from the supplied item art where a 3D bundle is absent."""
import json
import struct
import math
import numpy as np
from UnityPy.helpers.MeshHelper import MeshHandler

def shapes(env,target,objects):
    folder=target/'Shapes'
    folder.mkdir(exist_ok=True)
    def save(key,vertices,tex,faces):
        with (folder/(key+'.bytes')).open('wb') as f:
            f.write(struct.pack('<i',len(vertices)))
            f.write(np.array(vertices,dtype='<f4').tobytes())
            f.write(np.array(tex,dtype='<f4').tobytes())
            f.write(struct.pack('<i',len(faces)))
            f.write(np.array(faces,dtype='<i4').tobytes())
    entry=next(o.read() for o in objects(env('model/gun/pve_mine_a01'),'Mesh') if o.peek_name()=='RW_Mine_A01')
    m=MeshHandler(entry)
    m.process()
    save('RW_Mine_A01',m.m_Vertices,m.m_UV0,np.vstack(m.get_triangles()).flatten())
    for key in ('paodan_jipao','paodan_jianong','paodan_huojiandan'):
        projectile=MeshHandler(next(objects(env('model/gun/'+key),'Mesh')).read())
        projectile.process()
        save(key,projectile.m_Vertices,projectile.m_UV0,np.vstack(projectile.get_triangles()).flatten())
    rows=json.loads((target/'Rules.json').read_text('utf8'))['fits']
    for key in sorted({r['weaponArt'] for r in rows}|{r['skillArt'] for r in rows if r['skillType'] in (2,3,8)}):
        rgba=np.asarray(next(objects(env('ui/images/icon/item/'+key),'Texture2D')).read().image)
        height,width=rgba.shape[:2]
        mask=rgba[:,:,3]>155
        vertices,tex,faces=[],[],[]
        steps=16
        # Each contiguous silhouette span becomes a separate rounded section.
        def ring(x,lo,hi):
            radius=max(.5,(hi-lo+1)*.5)
            center=(hi+lo)*.5
            z=(x-width*.442)*.009
            depth=min(21,max(2,radius*.86))
            code=len(vertices)
            for n in range(steps):
                angle=n*math.tau/steps
                a,b=math.cos(angle),math.sin(angle)
                a=math.copysign(abs(a)**.68,a)
                b=math.copysign(abs(b)**.68,b)
                y=center-b*radius
                vertices.append((a*depth*.009,(height*.44-y)*.009,z))
                tex.append(((x+.5)/width,1-(center-b*(radius-.95)+.5)/height))
            return code
        def cover(code):
            for j in range(1,steps-1):faces.extend([code,code+j,code+j+1])
        prior=[]
        for x in range(width+1):
            fresh=[]
            if x<width:
                indices=np.where(mask[:,x])[0]
                for run in np.split(indices,np.where(np.diff(indices)>2)[0]+1):
                    if len(run)<2:continue
                    lo,hi=int(run[0]),int(run[-1])
                    code=ring(x,lo,hi)
                    fresh.append((lo,hi,code))
                    best=max(prior,key=lambda p:min(hi,p[1])-max(lo,p[0]),default=None)
                    if best and min(hi,best[1])-max(lo,best[0])>=0:
                        prior.remove(best)
                        prev=best[2]
                        for j in range(steps):
                            k=(j+1)%steps
                            faces.extend([prev+j,prev+k,code+j,code+j,prev+k,code+k])
                    else:cover(code)
            for _,_,code in prior:cover(code)
            prior=fresh
        assert 0<len(vertices)<65535
        save(key,vertices,tex,faces)
    print('Archive item meshes exported')
