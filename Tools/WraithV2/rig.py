"""Build the Wraith II authoring rig and game mesh, from the CC BY source credited in CREDITS.md.
Blender 4.5 --background --python Tools/WraithV2/rig.py -- path/to/ghost_girl_animated.glb
"""
from pathlib import Path
folder=Path(__file__).resolve().parent
src=(folder.parent/'Wraith'/'build_wraith.py').read_text(encoding='utf-8-sig')
src=src.split('bpy.ops.export_scene.fbx(')[0].replace("/'Assets'/'Wraith'","/'Assets'/'WraithV2'")
# Insert before the original eye shells are removed so we still have the connected lip loops.
def expressions():
    for obj in (face,lashes):
        keys='Close Wide Squint LowerLid'.split()
        if obj==face:keys+=' BrowUp BrowDown InnerUp Sneer Cheek Smile Frown Stretch UpperLip LowerLip Dimple'.split()
        morph={name+side:shape(obj,name+side) for side in 'LR' for name in keys}
        for v in obj.data.vertices:
            i=v.index
            if obj==face and i not in shell:continue
            x,y,z=v.co
            if y>-4.1 or z<145:continue
            sign=1 if x>-.28 else -1
            suffix='L' if sign>0 else 'R'
            dx=x-(2.865 if sign==1 else -3.425)
            dz=z-(156.14 if sign==1 else 156.05)
            skinfade=smooth((-y-4.1)/2.9)
            def add(k,w,xx,yy,zz):
                morph[k+suffix].data[i].co+=Vector((sign*xx,yy,zz))*(w*skinfade)
            e=smooth((2.53-abs(dx))/1.19)*smooth((2.0-abs(dz))/1.25)*smooth((-y-7)/1.3)
            top=smooth((dz+.22)/.44)
            add('Close',e,0,-.195,.34-1.09*top)
            add('Wide',e,0,-.053,.51*top-.19)
            add('Squint',e,.05,-.072,.245-.49*top)
            add('LowerLid',e*(1-top),0,-.105,.22)
            if obj!=face:continue
            def g(cx,cz,rx,rz):
                return exp(-((abs(x+.28)-cx)/rx)**2-((z-cz)/rz)**2)*smooth(abs(x+.28)/.65)
            add('BrowUp',g(3.5,158.6,2.2,1.22),.13,-.1,.7)
            add('BrowDown',g(2.1,158.17,2.02,1.09),-.29,-.19,-.5)
            add('InnerUp',g(1.39,158.16,1.25,1.1),-.14,-.04,.64)
            add('Sneer',g(1.39,152.33,1.12,1.23),.14,-.23,.46)
            add('Cheek',g(4.24,153.72,2.1,1.62),.09,-.32,.37)
            c=g(2.26,149.9,1.33,1.17)
            add('Smile',c,.63,.49,.83)
            add('Frown',c,.18,.12,-.56)
            add('Stretch',g(2.56,149.72,1.8,1.36),.74,.24,.06)
            add('Dimple',g(3.16,150.45,.76,.89),.05,.43,.26)
            lower=smooth(.5+(upperLip[i]-lowerLip[i])/(.48+.19*abs(x)))
            add('UpperLip',g(1.12,150.12,1.24,.8)*(1-lower),0,-.17,.45)
            add('LowerLip',g(1.12,149.36,1.47,.78)*lower,0,-.14,-.45)
exec(compile((folder/'anatomy.py').read_text(encoding='utf-8-sig'),'anatomy.py','exec'))
exec(compile(src.replace('cut(face,lambda','expressions()\ndetail_model()\ncut(face,lambda'),'build_wraith.py','exec'))
arm.animation_data_clear()
arm.location=(0,0,0)
bpy.context.view_layer.update()
arm.data.pose_position='REST'
for pb in arm.pose.bones:pb.matrix_basis.identity()
for obj in meshes:
    if obj.data.shape_keys:obj.data.shape_keys.animation_data_clear()
    obj.matrix_world=arm.matrix_world.copy()
bpy.context.view_layer.update()
# Shorten the imported terminal bones that point to the scene origin.
sides=['Left','Right']
bpy.ops.object.mode_set(mode='EDIT')
eb=arm.data.edit_bones
for b in list(eb):
    if b.head.length<.001 and b.parent and b.name!='_rootJoint':
        p=b.parent
        if 'Hand' in b.name or 'Toe' in b.name or 'Head' in b.name:
            vec=(p.head-p.parent.head).normalized()
            p.tail=p.head+vec*(2 if 'Hand' in b.name else 5 if 'Toe' in b.name else 16)
            b.head=p.tail;b.tail=b.head+vec*.65
for side in sides:
    for seg in ['Arm','ForeArm']:
        srcbone=eb[bn(side+seg)]
        b=eb.new('Roll'+side+seg)
        b.head=srcbone.head.lerp(srcbone.tail,.57);b.tail=srcbone.tail
        b.roll=srcbone.roll;b.parent=srcbone
bpy.ops.object.mode_set(mode='OBJECT')
for side in sides:
    for seg in ['Arm','ForeArm']:
        name=bn(side+seg)
        b=arm.data.bones[name]
        axis=b.tail_local-b.head_local
        for obj in [body,bpy.data.objects['Sleeve'+side]]:
            old=obj.vertex_groups.get(name)
            if not old:continue
            roll=obj.vertex_groups.new(name='Roll'+side+seg)
            for v in obj.data.vertices:
                wt=next((g.weight for g in v.groups if g.group==old.index),0)
                if wt<.001:continue
                w=.78*smooth(((v.co-b.head_local).dot(axis)/axis.length_squared-.33)/.65)
                if w>.001:
                    old.add([v.index],wt*(1-w),'REPLACE')
                    roll.add([v.index],wt*w,'REPLACE')
fingertips()
anatomyUV(face);anatomyUV(body)
# A dark, rounded tongue behind the lower teeth.
def tongue(t,a):
    r=sin(pi*t)*1.54
    return ((r*cos(a)-.13,-4.3-3.44*t,148.02+.28*r*sin(a)+.42*t-.13*abs(cos(a))),{'Jaw':1})
mesh('Tongue',28,36,tongue,True)
arm.data.pose_position='POSE'
s.frame_set(0)
bpy.context.view_layer.update()
bpy.ops.object.select_all(action='DESELECT')
for obj in meshes+[arm]:obj.select_set(True)
bpy.context.view_layer.objects.active=arm
for obj in meshes:print("REST",obj.name,rng(obj))
bpy.ops.export_scene.fbx(filepath=str(dest/'Visitor.fbx'),use_selection=True,use_mesh_modifiers=False,object_types={'MESH','ARMATURE'},add_leaf_bones=False,apply_scale_options='FBX_SCALE_UNITS',bake_anim=False,axis_forward='-Z',axis_up='Y',path_mode='STRIP')

# Authoring-only handles, excluded from game skeleton. Neutral pose is FK.
for obj in list(s.objects):
    if obj not in meshes+[arm]:bpy.data.objects.remove(obj,do_unlink=True)
bpy.context.view_layer.objects.active=arm
bpy.ops.object.mode_set(mode='EDIT')
controls=arm.data.collections.new('Pose controls')
pairs=[]
def control(label,at,size):
    c=eb.new('CTRL_'+label)
    c.head=at;c.tail=Vector(at)+Vector((0,0,size))
    c.use_deform=False;c.color.palette='THEME04'
    controls.assign(c)
    return c.name
for side,sign in zip(sides,[1,-1]):
    for end,mid,offset in [('Hand','ForeArm',(12*sign,39,-10)),('Foot','Leg',(2*sign,-43,0))]:
        target=control(side+end,eb[bn(side+end)].head.copy(),9)
        pole=control(side+mid+'Pole',eb[bn(side+mid)].head+Vector(offset),5)
        pairs.append((bn(side+mid),target,pole))
look=control('Gaze',(0,-75,156),6)
for part in ['Hips','Spine','Spine1','Spine2','Neck','Head','LeftShoulder','RightShoulder','LeftHand','RightHand']:
    eb[bn(part)].color.palette='THEME03'
bpy.ops.object.mode_set(mode='POSE')
for name,target,pole in pairs:
    b=arm.pose.bones[name]
    b.ik_stretch=0;b.parent.ik_stretch=0
    c=b.constraints.new('IK');c.target=arm;c.subtarget=target
    c.pole_target=arm;c.pole_subtarget=pole
    c.chain_count=2;c.use_stretch=False;c.influence=0
    # Calibrate pole so enabling IK doesn't reverse knees or elbows.
    a=b.parent.bone;axis=b.bone.tail_local-a.head_local
    projected=axis.cross(arm.data.bones[pole].head_local-a.head_local).cross(a.vector)
    c.pole_angle=math.atan2(a.vector.normalized().dot(a.x_axis.cross(projected)),a.x_axis.dot(projected))
for name in ['IrisL','IrisR']:
    c=arm.pose.bones[name].constraints.new('DAMPED_TRACK')
    c.target=arm;c.subtarget=look;c.track_axis='TRACK_Z';c.influence=0
bpy.ops.object.mode_set(mode='OBJECT')
arm.show_in_front=True
arm.data.display_type='STICK'
s.frame_end=180
s.render.fps=30
bpy.ops.object.select_all(action='DESELECT')
arm.select_set(True)
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(folder/'Visitor.blend'))

