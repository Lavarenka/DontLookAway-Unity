"""Wraith II anatomy pass. Loaded by rig.py in Blender; units here are centimetres."""
from mathutils.bvhtree import BVHTree

def detail_model():
    def zone(x,z,u,v,w,h):
        return exp(-((x-u)/w)**2-((z-v)/h)**2)
    # Apply identical rest offsets to all 33 expression targets, including Basis.
    for v in face.data.vertices:
        x,y,z=v.co;u=abs(x+.23)
        d=smooth((-y-4.6)/3.9)
        malar=zone(u,z,4.72,154.28,1.65,1.12)
        hollow=zone(u,z,4.83,151.50,1.78,1.54)
        brow=zone(u,z,2.67,157.84,2.1,.82)
        crease=zone(u,z,1.68+.43*(152.0-z),151.1,.29,1.19)
        tendon=zone(u,z,1.25+.26*(z-140),142.7,.47,3.2)
        throat=zone(u,z,0,142.5,.82,1.27)
        delta=Vector((0,d*(.26*hollow-.164*malar-.089*brow+.057*crease)
             -smooth((-y-.6)/2.6)*(.142*tendon+.092*throat),.044*malar*d))
        for key in face.data.shape_keys.key_blocks:key.data[v.index].co+=delta
    # Split dental crowns, roots and gum beds by their original connected shells.
    # The lower arch inherits the Jaw transform. The upper arch stays with Head.
    def write(name,verts,faces,bind,tex):
        data=bpy.data.meshes.new(name)
        data.from_pydata(verts,[],faces);data.update()
        o=bpy.data.objects.new(name,data);s.collection.objects.link(o)
        o.parent=arm;o.modifiers.new('Deform','ARMATURE').object=arm
        uv=data.uv_layers.new(name='UV')
        for l in data.loops:uv.data[l.index].uv=tex[l.vertex_index]
        for p in data.polygons:p.use_smooth=True
        for idx,group in enumerate(bind):weights(o,idx,{group:1})
        data.materials.append(bpy.data.materials.new(name='Wraith_'+name))
        meshes.append(o)
        return o
    global writeNail
    writeNail=write
    delete=set()
    for dental in [True,False]:
        verts=[];faces=[];bind=[];tex=[]
        for island in groups[3:]:
            pts=a[island]
            if pts[:,2].max()>152 or pts[:,2].min()<147:continue
            if dental!=(len(island)<100):continue
            ids=set(island);delete.update(ids)
            if len(island)==466:continue # source tongue replaced by the articulated one
            upper=not (island[0] in lowerTeeth)
            center=pts.mean(axis=0)
            lo,hi=pts[:,2].min(),pts[:,2].max()
            remap={}
            for idx in island:
                x,y,z=a[idx]; edge=(hi-z if upper else z-lo)/max(hi-lo,.001)
                if dental:
                    canine=exp(-((abs(center[0])-1.72)/.34)**2)
                    extra=.061+.168*canine+.042*sin(8*center[0])
                    z+=(-1 if upper else 1)*extra*edge**2
                    y-=.07*edge
                    x+=.039*sin(center[0]*7)*edge
                remap[idx]=len(verts)
                verts.append((x,y,z));bind.append(head if upper else 'Jaw')
                tex.append((.5+.137*x,.045+.91*edge))
            for p in face.data.polygons:
                if p.vertices[0] in ids:faces.append(tuple(remap[i] for i in p.vertices))
        o=write('Enamel' if dental else 'Gingiva',verts,faces,bind,tex)
        bm=bmesh.new();bm.from_mesh(o.data)
        bmesh.ops.remove_doubles(bm,verts=bm.verts[:],dist=.0005)
        bmesh.ops.recalc_face_normals(bm,faces=bm.faces[:])
        bm.to_mesh(o.data);bm.free()
        sub=o.modifiers.new('Round','SUBSURF');sub.levels=1
        bpy.context.view_layer.objects.active=o
        bpy.ops.object.modifier_move_up(modifier=sub.name)
        bpy.ops.object.modifier_apply(modifier=sub.name)
        bpy.context.view_layer.objects.active=arm
        print('SHELL',o.name,len(o.data.vertices))
    eyeIDs.update(delete)

def fingertips():
    def joint(name):return arm.data.bones[bn(name)].head_local.copy()
    verts=[];faces=[];bind=[];tex=[]
    for side,sign in [('Left',1),('Right',-1)]:
        base=side+'Hand'
        wrist=joint(base);palm=(joint(base+'Middle1')-wrist).normalized()
        across=(joint(base+'Index1')-joint(base+'Pinky1')).normalized()
        dorsal=-sign*palm.cross(across).normalized()
        # Tendons taper out at the wrist. Small radial displacement at each joint.
        chains=[[joint(base+f+str(j)) for j in [1,2,3]] for f in ['Index','Middle','Ring','Pinky']]
        for v in body.data.vertices:
            if v.co.x*sign<48:continue
            p=v.co-wrist;t=p.dot(palm)
            sideWeight=smooth((p.dot(dorsal)+.08)/.93)
            if sideWeight<.01:continue
            delta=0
            for chain in chains:
                line=chain[0]-wrist;step=max(0,min(1,t/line.dot(palm)))
                dist=(p-line*step).dot(across)
                delta+=.071*exp(-(dist/.26)**2)*sin(pi*step)**.7
                for n,j in enumerate(chain):
                    q=v.co-j
                    delta+=(.098 if n==0 else .055)*exp(-(q.dot(palm)/.61)**2-(q.dot(across)/.68)**2)
            v.co+=dorsal*sideWeight*delta
        body.data.update()
        for n,finger in enumerate(['Thumb','Index','Middle','Ring','Pinky']):
            name=base+finger
            nail=bn(name+'3')
            start=joint(name+'3')
            axis=(start-joint(name+'2')).normalized()
            group=body.vertex_groups[nail].index
            ids=[v.index for v in body.data.vertices if any(g.group==group and g.weight>.18 for g in v.groups)]
            idx=set(ids)
            tris=[tuple(p.vertices) for p in body.data.polygons if all(i in idx for i in p.vertices)]
            tree=BVHTree.FromPolygons([v.co for v in body.data.vertices],tris)
            tip=max((body.data.vertices[i].co-start).dot(axis) for i in ids)
            center=sum((body.data.vertices[i].co for i in ids),Vector())/len(ids)
            center-=axis*(center-start).dot(axis)
            out=dorsal if n else (.45*dorsal+across).normalized()
            out=(out-axis*out.dot(axis)).normalized()
            width=axis.cross(out).normalized()
            half=[.45,.35,.361,.329,.29][n]
            length=min(tip*.78,half*3.68)
            first=len(verts)
            misses=0
            for row in range(13):
                r=row/12
                for col in range(11):
                    u=col/5-1
                    h=half*u*(.92+.08*sin(r*pi))
                    end=tip-.27+.127*u*u*(1-2*r)
                    along=end-length*(1-r)+.15*u*u*(1-r)
                    at=center+axis*along+width*h
                    hit=tree.ray_cast(at+out*2,-out,3)[0]
                    if hit is None:
                        misses+=1
                        hit=at+out*(half*.9)
                    at=hit+out*(.035+.044*(1-u*u)-.053*abs(u)**6-.057*(1-r)**8)
                    at+=axis*r**6*(.39+.066*cos(n*3.1+u*4)+.028*sin(u*13))
                    verts.append(at);bind.append(nail);tex.append((col/10,r))
                    if col and row:
                        k=len(verts)-1;faces.append((k-12,k-11,k,k-1))
            print('NAIL',nail,round(tip,3),'miss',misses)
    writeNail('Nails',verts,faces,bind,tex)

# Common skinned material layers. The second UV carries the original vertical
# rest coordinate and local depth even when a character is upside down.
def anatomyUV(o):
    uv=o.data.uv_layers.new(name='Rest')
    for l in o.data.loops:
        x,y,z=o.data.vertices[l.vertex_index].co
        uv.data[l.index].uv=(z*.005,.5-y*.025)
    o.data.uv_layers.active_index=0

