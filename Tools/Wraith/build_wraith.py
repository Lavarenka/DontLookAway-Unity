import bpy,os,sys,math
from pathlib import Path
from mathutils import Vector
bpy.ops.wm.read_factory_settings(use_empty=True)
s=bpy.context.scene
s.render.fps=30
# Ghost Girl Animated by Shaban Hafizsalim, CC BY 4.0. See CREDITS.md.
args=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
source=Path(args[0]) if args else Path.home()/'Downloads'/'ghost_girl_animated.glb'
bpy.ops.import_scene.gltf(filepath=str(source),bone_heuristic='TEMPERANCE')
arm=next(o for o in s.objects if o.type=='ARMATURE')
meshes=[o for o in s.objects if o.type=='MESH']
def rng(o):
    p=[o.matrix_world@Vector(x) for x in o.bound_box]
    return ' '.join('%.3f..%.3f'%(min(v[i] for v in p),max(v[i] for v in p)) for i in range(3))
from math import pi,cos,sin,exp,sqrt
import numpy as np,bmesh
dest=Path(__file__).resolve().parents[2]/'Assets'/'Wraith'
dest.mkdir(exist_ok=True)
s.frame_start=0;s.frame_end=315;s.frame_set(0)
arm.data.pose_position='REST'
bpy.context.view_layer.update()
body,face,lashes=meshes[2:5]
meshes=[body,face,lashes]
for o,name in zip(meshes,['Skin','Face','Lashes']):
    o.name=o.data.name=name
    while len(o.data.uv_layers)>1:o.data.uv_layers.remove(o.data.uv_layers[-1])
    o.data.materials.clear()
def smooth(v):
    v=max(0,min(1,v))
    return v*v*(3-2*v)
def bn(k):return next(b.name for b in arm.data.bones if 'mixamorig_'+k+'_' in b.name)
head=bn('Head');spine=bn('Spine2');hips=bn('Hips')
bpy.context.view_layer.objects.active=arm
bpy.ops.object.mode_set(mode='EDIT')
for name,co in [('Jaw',(0,-1.5,152.35)),('IrisL',(2.865,-8.106,156.26)),('IrisR',(-3.425,-8.06,156.18)),('Crown',(0,0,168)),('BrowAxis',(0,-10,148)),('Sternum',(0,-9,124.39)),('Waist',(0,-9,90.79))]:
    b=arm.data.edit_bones.new(name);b.head=co;b.tail=Vector(co)+Vector((0,0,1.1))
    b.parent=arm.data.edit_bones[spine if name=='Sternum' else hips if name=='Waist' else head]
bpy.ops.object.mode_set(mode='OBJECT')
# Connected shells including UV seams
ob=face
a=np.array([v.co[:] for v in ob.data.vertices])
parent=list(range(len(a)))
def root(i):
    while i!=parent[i]:parent[i]=parent[parent[i]];i=parent[i]
    return i
cache={}
for i,v in enumerate(a):
    key=tuple(v.round(3))
    if key in cache: parent[i]=cache[key]
    else:cache[key]=i
for e in ob.data.edges:
    i,j=e.vertices;parent[root(i)]=root(j)
parts={}
for i in range(len(parent)):parts.setdefault(root(i),[]).append(i)
groups=sorted(parts.values(),key=len,reverse=True)
shell=set(groups[0])
def weights(o,i,ws):
    for name,w in ws.items():
        if w>0:(o.vertex_groups.get(name) or o.vertex_groups.new(name=name)).add([i],w,'REPLACE')
def shape(o,key):
    if not o.data.shape_keys:o.shape_key_add(name='Basis')
    return o.shape_key_add(name=key,from_mix=False)
def deform(o):
    blink=shape(o,'Blink')
    glare=shape(o,'Hollow')
    fear=shape(o,'Snarl')
    for v in o.data.vertices:
        i=v.index;x,y,z=v.co
        if o==face and i not in shell:continue
        side=1 if x>-.28 else -1
        dx=x-(2.865 if side==1 else -3.425)
        dz=z-(156.14 if side==1 else 156.05)
        eye=smooth((2.6-abs(dx))/1.15)*smooth((2.15-abs(dz))/1.25)*smooth((-y-7)/1.3)
        if eye:
            upper=smooth((dz+.22)/.44)
            blink.data[i].co.z+=eye*(-.68*upper+.32*(1-upper))
            blink.data[i].co.y-=eye*.19
            glare.data[i].co.z+=eye*(.29*upper-.29*(1-upper))
            glare.data[i].co.y-=eye*.055
        if o==face and y<-5:
            hollow=exp(-((z-153.6)/1.6)**2-((abs(x)-4.1)/2.2)**2)
            glare.data[i].co.y+=.63*hollow
            glare.data[i].co.z-=.37*exp(-((z-157.96)/.96)**2-(dx/2.7)**2)
            corner=exp(-((z-149.9)/1.45)**2-((abs(x)-2.3)/1.55)**2)
            fear.data[i].co.x+=side*.65*corner
            fear.data[i].co.z+=.76*corner+.3*exp(-((z-150.24)/.54)**2-(x/1.8)**2)
deform(face);deform(lashes)
# Coordinates in rest space for material baking
attrs=face.data.color_attributes.new(name="Anatomy",type='FLOAT_COLOR',domain='POINT')
for v in face.data.vertices:
    x,y,z=v.co
    attrs.data[v.index].color=((x+13)/26,(y+14)/26,(z-135)/35,1)
# Weights follow connected lip loops; the closed lips overlap in height.
import heapq
edges=[[] for _ in a]
for e in face.data.edges:
    i,j=e.vertices
    if i in shell and j in shell:
        length=float(np.linalg.norm(a[i]-a[j]))
        edges[i].append((j,length));edges[j].append((i,length))
for i in shell:
    j=cache[tuple(a[i].round(3))]
    if j!=i:edges[i].append((j,0));edges[j].append((i,0))
def distance(seed):
    dist=[1e6]*len(a);dist[seed]=0;q=[(0,seed)]
    while q:
        d,i=heapq.heappop(q)
        if d!=dist[i]:continue
        for j,w in edges[i]:
            nd=d+w
            if nd<dist[j]:dist[j]=nd;heapq.heappush(q,(nd,j))
    return dist
lowerLip=distance(3491);upperLip=distance(8957)
print('LIP',[(i,round(upperLip[i]-lowerLip[i],3)) for i in [3181,3188,3491,8957,8959,8960]])
lowerTeeth=set()
for island in groups[3:]:
    patch=a[island]
    if patch[:,2].min()<149.5 and patch[:,2].max()<150.5:lowerTeeth.update(island)
jawgroup=face.vertex_groups.new(name='Jaw')
for v in face.data.vertices:
    i=v.index;x,y,z=v.co
    if i in shell:
        zone=smooth((z-143)/3.2)*smooth((-y+1.4)/5.3)
        edge=149.67+.13*(abs(x)/2.6)**2
        fall=.13+2.85*smooth((abs(x)-1.75)/3.5)
        w=zone*smooth(.5+(edge-z)/fall)*smooth((7.1-abs(x))/3)
        if y<-5.7 and 146<z<153.2:
            influence=smooth((4.4-abs(x))/2.25)*smooth((-5.7-y)/1.7)*smooth((z-146)/1.9)*smooth((153.2-z)/2.3)
            sep=smooth(.5+(upperLip[i]-lowerLip[i])/(.48+.19*abs(x)))
            w=w*(1-influence)+sep*influence
    else:
        w=1 if i in lowerTeeth else 0
    if w>.0001:
        for g in list(v.groups):
            face.vertex_groups[g.group].add([i],g.weight*(1-w),'REPLACE')
        jawgroup.add([i],w,'REPLACE')
# Remove static eyeballs to replace with articulated eyes
def cut(o,cond):
    bm=bmesh.new();bm.from_mesh(o.data)
    bmesh.ops.delete(bm,geom=[v for v in bm.verts if cond(v)],context='VERTS')
    bm.to_mesh(o.data);bm.free();o.data.update()
eyeIDs=set(groups[1]+groups[2])
cut(face,lambda v:v.index in eyeIDs)
def concealed(v):
    x,y,z=v.co
    return (65<z<134 and abs(x)<40) or (z>105 and abs(x)>25 and abs(x)<44)
cut(body,concealed)
def mesh(name,rows,cols,point,reverse=False):
    verts=[];faces=[];uv=[];ws=[]
    for j in range(rows+1):
        t=j/rows
        for i in range(cols+1):
            u=i/cols
            p,w=point(t,2*pi*u)
            verts.append(p);uv.append((u,t));ws.append(w)
            if i<cols and j<rows:
                a=j*(cols+1)+i
                q=(a,a+1,a+cols+2,a+cols+1)
                faces.append(q[::-1] if reverse else q)
    m=bpy.data.meshes.new(name);m.from_pydata(verts,[],faces);m.update()
    layer=m.uv_layers.new(name="UV")
    for loop in m.loops:layer.data[loop.index].uv=uv[loop.vertex_index]
    for p in m.polygons:p.use_smooth=True
    o=bpy.data.objects.new(name,m);s.collection.objects.link(o);o.parent=arm
    o.modifiers.new('Skin','ARMATURE').object=arm
    for i,w in enumerate(ws):weights(o,i,w)
    meshes.append(o)
    return o
for side in ['L','R']:
    key='Iris'+side
    center=arm.data.bones[key].head_local.copy()
    def eye(t,a):
        theta=.001+t*(pi-.002)
        return center+1.195*Vector((sin(theta)*cos(a),-cos(theta),sin(theta)*sin(a))),{key:1}
    mesh('Eye'+side,44,48,eye,True)
def lining(t,a):
    return (2.63*cos(a)*(.75+.25*sin(t*pi)),-5.3+2.1*sin(a),150.8-3.15*t),{head:1-t,'Jaw':t}
mesh('Mouth',10,32,lining,True)
# Gathered nightdress, a shaped yoke and sleeves
def between(k,keys):
    for i in range(1,len(keys)):
        if k<=keys[i][0]:
            a,b=keys[i-1],keys[i]
            u=(k-a[0])/(b[0]-a[0])
            return [x*(1-u)+y*u for x,y in zip(a[1:],b[1:])]
    return keys[-1][1:]
def trunk(z):
    ww=[(83,hips),(100,bn('Spine')),(111,bn('Spine1')),(126,spine)]
    for (a,k),(b,l) in zip(ww,ww[1:]):
        if z<=b:
            t=smooth((z-a)/(b-a))
            return {k:1-t,l:t}
    return {spine:1}
def gown(t,a):
    z=31+110*t
    rx,ry,c=between(z,[(31,36,27,.1),(32,35.8,26.8,.1),(46,32,24,0),(72,24.5,19,1),(89,20.6,15,1),(101,16,13,.1),(112,14.4,11.8,-.5),(115,13.6,11.2,-.5),(116,14,11.5,-.7),(124,15.7,12.3,-.7),(131,16.8,10.9,.4),(135,17.5,9.2,1.2),(137,15.4,8,1.8),(139,11.5,6.8,1.7),(141,5.2,5.35,1.45)])
    w=.51+1.28*smooth((116-z)/60)
    f=a+.023*sin(z*.11+a*4)+.026*cos(z*.18+a*3)
    fold=(sin(f*16+.77*cos(a*3))+.5*cos(f*27+.3)+.42*sin(11*f+2)+.13*sin(40*f))*w
    fold*=1-.85*smooth((z-120)/18)
    fold+=.38*sin(z*2+a*3)*exp(-((z-114)/4)**2)
    z+=smooth((58-z)/27)*(1.74*sin(6*a)+.8*sin(21*a)+1.75*cos(3*a)+.43*sin(51*a))
    return ((rx+fold)*sin(a),c-(ry+fold)*cos(a),z),trunk(z)
dress=mesh('Dress',148,160,gown)
for name,sgn in [('SweepLeft',1),('SweepRight',-1)]:
    skirt=shape(dress,name)
    for v in dress.data.vertices:
        x,y,z=v.co;w=smooth((94-z)/65)
        if w>0:
            angle=math.atan2(x,-y)
            skirt.data[v.index].co+=w*Vector((sgn*2.8+.72*sin(7*angle+sgn),2.3+sgn*3.2*sin(angle)+.94*cos(14*angle+sgn),1.62*(1+sin(3*angle+sgn*1.7))))
def collar(t,a):
    r=5.67+t*6.7+.19*sin(a*39)*t
    return (r*1.16*sin(a),1.36-(5.65+3.75*t)*cos(a),142-5.3*t+.13*t*sin(a*35)-1.65*t*max(0,cos(a))**4),{spine:1}
mesh('Lace',12,120,collar,True)
for n in range(6):
    z=118.5+n*3.35
    x,y,h=gown((z-31)/110,0)[0]
    def button(t,a):
        theta=.001+t*(pi-.002)
        return (x+.53*sin(theta)*cos(a),y-.43-.36*cos(theta),z+.53*sin(theta)*sin(a)),trunk(z)
    mesh('Button'+str(n),8,14,button,True)
for side,sgn in [('Left',1),('Right',-1)]:
    upper,lower=bn(side+'Arm'),bn(side+'ForeArm')
    shoulder=bn(side+'Shoulder')
    arm0=arm.data.bones[upper].head_local.copy()
    elbow=arm.data.bones[lower].head_local.copy()
    hand=arm.data.bones[lower].tail_local.copy()
    def sleeve(t,a):
        center=arm0.lerp(elbow,2*t) if t<.5 else elbow.lerp(hand,2*t-1)
        axis=(hand-arm0).normalized()
        center-=axis*(4.65*(1-t)+.17)
        binorm=axis.cross(Vector((0,1,0))).normalized()
        tangent=binorm.cross(axis)
        r=between(t,[(0,3.7),(.052,6.25),(.105,6.89),(.18,6.67),(.33,5.7),(.55,5.4),(.7,5.6),(.82,5.3),(.88,4.65),(.9,3.12),(.97,3.24),(1,3.85)])[0]
        puff=(.26*sin(9*a+t*5)+.1*sin(14*a+t*8)+.26*sin(t*42+1.45*sin(a*2+t*4))+.13*cos(t*72+a*3))*(1-.77*smooth((t-.86)/.04))
        r+=puff+.22*sin(a*12)*smooth((t-.97)/.03)
        p=center+r*(binorm*sin(a)+tangent*cos(a))
        f=smooth((t-.42)/.19);g=1-smooth((t-.016)/.145)
        return p,{upper:1-f-g,lower:f,shoulder:g}
    mesh('Sleeve'+side,85,72,sleeve)
# A matte fitted cap under the simulated hair
def cap(t,a):
    end=.785+1.51*smooth((1.01-cos(a))/.93)+.051*sin(11*a)+.036*sin(27*a)
    th=.001+end*t
    return (9.5*sin(th)*sin(a),-.96-10.42*sin(th)*cos(a),156.25+12.66*cos(th)),{head:1}
mesh('Roots',28,76,cap,True)
for ob in meshes:
    ob.data.materials.append(bpy.data.materials.new(name='Wraith_'+ob.name))
arm.data.pose_position='POSE'
world=arm.matrix_world.copy()
arm.parent=None;arm.matrix_world=world
arm.name='VisitorRig'
s.frame_set(0)
bpy.context.view_layer.update()
bpy.ops.object.select_all(action='DESELECT')
for o in meshes+[arm]:o.select_set(True)
bpy.context.view_layer.objects.active=arm
for o in meshes:print('OUT',o.name,rng(o))
bpy.ops.export_scene.fbx(filepath=str(dest/'Wraith.fbx'),use_selection=True,use_mesh_modifiers=False,object_types={'MESH','ARMATURE'},add_leaf_bones=False,apply_scale_options='FBX_SCALE_UNITS',bake_anim=True,bake_anim_use_all_actions=False,bake_anim_use_nla_strips=False,bake_anim_simplify_factor=0.15,bake_anim_step=1,axis_forward='-Z',axis_up='Y',path_mode='STRIP')


