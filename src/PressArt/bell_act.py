# Love and Peace. Bell, a tiny dairy guardian. Blender 5.2 headless.
# blender -b --factory-startup -t 16 -P bell_act.py
# To render selected poses append -- p0_4 p1_4 p2_4 k_6 w_4
import bpy, sys, math, os
from math import sin,cos,pi,radians as rad
from mathutils import Vector, Euler
from pathlib import Path
out = Path(__file__).resolve().parent/'frames'
out.mkdir(exist_ok=True)
scene=bpy.context.scene
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
scene.render.engine='CYCLES'
scene.cycles.samples=22
scene.cycles.use_denoising=True
scene.cycles.max_bounces=3
scene.cycles.diffuse_bounces=2
scene.cycles.glossy_bounces=2
scene.cycles.use_adaptive_sampling=True
scene.render.use_persistent_data=True
scene.render.resolution_x=320
scene.render.resolution_y=288
scene.render.resolution_percentage=200
scene.render.image_settings.file_format='PNG'
scene.render.image_settings.color_mode='RGBA'
scene.render.film_transparent=True
scene.view_settings.view_transform='AgX'
scene.view_settings.look='AgX - Medium High Contrast'
scene.view_settings.exposure=-.45
scene.world=bpy.data.worlds.new('Pearl bounce')
scene.world.color=(.56,.58,.65)
def mat(n,hex,rough=.38,metal=0,light=0):
    m=bpy.data.materials.new(n);m.use_nodes=True
    sh=m.node_tree.nodes.get('Principled BSDF')
    col=tuple((x/255.)**2.2 for x in bytes.fromhex(hex))+(1,)
    sh.inputs['Base Color'].default_value=col
    sh.inputs['Roughness'].default_value=rough
    sh.inputs['Metallic'].default_value=metal
    sh.inputs['Emission Color'].default_value=col
    sh.inputs['Emission Strength'].default_value=light
    return m
white=mat('Warm porcelain','fff7e9')
ink=mat('Ink spots','202536',.49)
boot=mat('Midnight hooves','242334',.3)
pupil=mat('Pupil','120e16',.19)
shine=mat('Catchlight','fffffc',.2,0,1)
rose=mat('Muzzle','ff94a6',.48)
blush=mat('Blush','ff8396')
nostril=mat('Nostrils','713148')
inner=mat('Ear','ff8392')
gold=mat('Butterscotch','ffbf38',.29,.25)
yellow=mat('Light gold','ffe489',.32,.13)
red=mat('Chilli silk','eb2034',.37)
orange=mat('Scarlet','ff483b')
deep=mat('Deep red','8d1022')
teal=mat('Jade','14747a')
rim=mat('Deep edge','29374d',.29,.4)
silver=mat('Sky silver','9cceee',.22,.36,.14)
ice=mat('Bright edge','eefbff',.15,.1,.6)
def attach(o,n,p,loc=(0,0,0),m=None):
    o.name=n;o.parent=p;o.location=loc
    if m: o.data.materials.append(m)
    return o
def group(n,p=None,loc=(0,0,0)):
    o=bpy.data.objects.new(n,None)
    scene.collection.objects.link(o)
    return attach(o,n,p,loc)
def ell(p,n,pos,s,m,angles=(0,0,0)):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=72,ring_count=28)
    o=attach(bpy.context.object,n,p,pos,m)
    o.scale=s;o.rotation_euler=tuple(map(rad,angles))
    for face in o.data.polygons:face.use_smooth=True
    return o
def mesh(parent,name,v,f,m,smooth=True):
    a=bpy.data.meshes.new(name);a.from_pydata(v,[],f);a.update()
    o=bpy.data.objects.new(name,a);scene.collection.objects.link(o)
    if smooth:
        for t in a.polygons:t.use_smooth=True
    return attach(o,name,parent,m=m)
def stroke(p,n,pts,r,m,weights=None):
    cu=bpy.data.curves.new(n,'CURVE');cu.dimensions='3D';cu.resolution_u=6;cu.bevel_depth=r;cu.bevel_resolution=3
    sp=cu.splines.new('BEZIER');sp.bezier_points.add(len(pts)-1)
    for i,(a,pos) in enumerate(zip(sp.bezier_points,pts)):
        a.co=pos;a.handle_left_type='AUTO';a.handle_right_type='AUTO';a.radius=weights[i] if weights else 1
    o=bpy.data.objects.new(n,cu);scene.collection.objects.link(o)
    return attach(o,n,p,m=m)
def segment(p,n,a,b,r,m):
    a=Vector(a);b=Vector(b);d=b-a
    o=ell(p,n,(a+b)*.5,(r,r,d.length*.56),m)
    o.rotation_euler=d.to_track_quat('Z','Y').to_euler()
    return o
# irregular black patches following ellipsoidal surfaces
def patch(p,n,center,scale,u,v,a,b,colour,seed=0):
    verts=[];faces=[];s=48
    for j in range(13):
        for i in range(s):
            t=2*pi*i/s
            d=j/12*(1+.096*cos(t*3+seed)+.05*sin(t*5))
            x=u+a*cos(t)*d;z=v+b*sin(t)*d
            q=(sin(x)*cos(z),-cos(x)*cos(z),sin(z))
            verts.append(tuple(c+h*size*1.006 for c,h,size in zip(center,q,scale)))
            if j:
                k=j*s+i;l=j*s+(i+1)%s
                faces.append((k-s,k,l,l-s))
    mesh(p,n,verts,faces,colour)
root=group('Pelvis');chest=group('Chest',root)
head=group('Face',chest,(0,-.035,.633))
shape=(1.00,.804,.84)
ell(head,'Cream',(0,0,0),shape,white)
patch(head,'Eye patch',(0,0,0),shape,.56,.19,.396,.57,ink,1)
patch(head,'Forehead spot',(0,0,0),shape,-.42,1.04,.61,.5,ink,3)
ears=[];eyes=[];brows=[]
for s in (-1,1):
    ear=group('Ear',head,(s*.84,0,.27));ears.append(ear)
    ell(ear,'Outer ear',(s*.24,0,.036),(.375,.14,.19),ink,(0,s*9,0))
    ell(ear,'Inside ear',(s*.261,-.077,.02),(.282,.08,.126),inner,(0,s*9,0))
    stroke(head,'Honey horn',[(s*.615,.023,.47),(s*.77,.02,.68),(s*.797,0,.87),(s*.74,-.019,.98)],.148,gold,[1.2,.96,.57,.06])
    eye=group('Eye',head,(s*.445,-.721,.028));eye.rotation_euler.z=s*.34; eyes.append(eye)
    ell(eye,'Iris rim',(0,0,0),(.165,.068,.205),white)
    ell(eye,'Glossy eye',(-.026,-.04,.002),(.136,.07,.182),pupil)
    ell(eye,'Eye star',(-.061,-.107,.069),(.041,.016,.045),shine)
    ell(eye,'Eye dot',(.025,-.109,-.028),(.018,.009,.018),shine)
    brow=group('Brow',head,(s*.431,-.701,.25));brows.append(brow)
    stroke(brow,'Brow',[(-s*.134,-.038,-.03),(0,-.02,.028),(s*.112,.05,.057)],.042,ink if s<0 else white,[.58,1,.45])
    ell(head,'Cheek',(s*.649,-.588,-.173),(.136,.027,.061),blush,(0,0,s*36))
ell(head,'Marshmallow muzzle',(0,-.724,-.269),(.623,.292,.351),rose)
for s in (-1,1):
    ell(head,'Nostril',(s*.235,-.99,-.205),(.078,.03,.062),nostril,(0,s*12,s*9))
stroke(head,'Smile',[(-.15,-1.001,-.321),(-.038,-1.009,-.365),(.089,-1.0,-.356),(.185,-.986,-.305)],.0175,nostril,[.5,1,1,.53])
for i in range(3):
    ell(head,'Curl',(-.19+i*.13,-.405,.712),(.088,.122,.175),white,(26,25+i*13,0))
body=(.565,.468,.641)
ell(chest,'Pear body',(0,0,-.506),body,white)
patch(chest,'Belly spot',(0,0,-.506),body,.966,-.33,.53,.65,ink)
patch(chest,'Bib',(0,0,-.506),body,-.98,-.59,.52,.49,ink)
ell(chest,'Kerchief',(0,0,-.071),(.628,.507,.17),red)
ell(chest,'Silk fold',(0,-.105,-.14),(.562,.463,.133),orange,(0,-10,0))
ell(chest,'Knot',(.542,.135,-.035),(.17,.16,.18),red)
ell(chest,'Bell',(0,-.601,-.305),(.143,.096,.141),gold)
ell(chest,'Bell rim',(0,-.606,-.356),(.159,.106,.044),yellow)
ell(chest,'Bell dot',(0,-.695,-.283),(.028,.014,.028),ink)
def ribbon(scale,material):
    v=[];f=[]
    for i in range(19):
        t=i/18;x=1.28*t*scale;z=.1*sin(7.5*t)+.22*t
        for k in (-1,1):
            v.append((x-(.10 if i==18 and k==-1 else 0),.12*t-.09*sin(t*4),z+k*(.11+.047*t)))
        if i:f.append((2*i-2,2*i-1,2*i+1,2*i))
    o=mesh(chest,'Ribbon',v,f,material);o.location=(.515,.214,-.035)
    mod=o.modifiers.new('Cloth','SOLIDIFY');mod.thickness=.04
    mod=o.modifiers.new('Round trim','BEVEL');mod.width=.018;mod.segments=3
    return o
streamers=[ribbon(.918,red),ribbon(.73,orange)]
legs=[]
for s in (-1,1):
    leg=group('Hip',root,(s*.266,.055,-.881));legs.append(leg)
    segment(leg,'Leg',(0,0,.075),(s*.044,0,-.465),.157,white)
    ell(leg,'Boot',(s*.042,-.077,-.467),(.214,.261,.19),boot)
    ell(leg,'Hoof trim',(s*.039,-.003,-.353),(.173,.175,.046),gold)
tail=group('Tail',root,(.35,.25,-.736))
stroke(tail,'Tail curl',[(0,0,0),(.36,.05,-.084),(.61,.073,-.012),(.723,.07,.168)],.042,white)
ell(tail,'Tassel',(.74,.07,.205),(.078,.073,.177),ink,(0,25,0))

# Springy cartoon mitts with a five-point patch
cherry=mat('Cherry leather','ee0525',.255)
sherbet=mat('Scarlet leather','ff1830',.24)
cuff=mat('Vanilla cuff','fff9df',.38)
def star(parent,x,y,z,size,material):
    v=[(x,y-.029,z)]
    for i in range(10):
        a=i*pi*.2+.25; r=size*(.49 if i%2 else 1)
        v.append((x+r*sin(a),y,z+r*cos(a)))
    mesh(parent,'Patch',v,[(i+1,0,(i+1)%10+1) for i in range(10)],material,True)
gloves=[];arms=[];hands=[]
for s in (-1,1):
    o=group('Bounce',root)
    gloves.append(o)
    arms.append(ell(root,'Arm',(0,0,0),(.14,.14,.32),white))
    hands.append(ell(root,'Hoof',(0,0,0),(.18,.18,.17),boot))
    ell(o,'Wristband',(.285,.0,0),(.134,.239,.225),deep)
    ell(o,'Wristband',(.294,.0,0),(.099,.245,.233),cuff)
    ell(o,'Gold piping',(.379,.0,0),(.042,.204,.196),gold)
    ell(o,'Cherry puff',(0,0,0),(.351,.306,.32),cherry)
    ell(o,'Thumb',(.048,-.098,-.227),(.189,.19,.132),sherbet,(0,-21,0))
    star(o,-.035,-.305,.06,.115,yellow)
joint=ell(root,'Shoulder',(0,0,0),(.15,.15,.15),white)
bend=stroke(root,'Bouncy elbow',[(0,0,0),(.46,0,0),(.45,0,.6)],.15,white,[1,.988,.9])
kick=group('Shoe',root)
shin=ell(root,'Spring',(0,0,0),(.23,.23,.48),white)
ell(kick,'High top',(.204,0,-.137),(.214,.244,.307),boot,(0,-18,0))
ell(kick,'Sneaker',(-.03,0,.03),(.278,.278,.473),boot)
ell(kick,'Toe',(-.05,0,.27),(.252,.258,.263),cherry)
ell(kick,'Sole',(-.226,.0,.042),(.142,.26,.502),cuff)
ell(kick,'Grip',(-.307,.0,.044),(.081,.242,.475),gold)
for z in [-.267,-.12,.027,.174,.321]:
    ell(kick,'Grip',(-.314,0,z),(.074,.228,.032),orange)
for i in range(3):
    ell(kick,'Lace',(.151+i*.013,-.082,.179-i*.097),(.066,.171,.03),white,(0,12,0))
star(kick,-.015,-.276,-.043,.119,yellow)
def look(o,at):
    o.rotation_euler=(Vector(at)-o.location).to_track_quat('-Z','Y').to_euler()
bpy.ops.object.camera_add(location=(0,-15,1.57));cam=bpy.context.object;cam.data.type='ORTHO';cam.data.ortho_scale=4.72
look(cam,(0,0,.12));scene.camera=cam
def studio(loc,colour,power,size):
    bpy.ops.object.light_add(type='AREA',location=loc);a=bpy.context.object
    a.data.color=colour;a.data.energy=power;a.data.shape='DISK';a.data.size=size
    look(a,(0,0,0))
studio((-3.4,-4.4,5.8),(1,.835,.69),640,4.2)
studio((4,-3,2),(.68,.81,1),360,3.5)
studio((3,2.7,3.9),(1,.865,.65),1100,2.8)
studio((-3,1.9,1),(.62,.8,1),410,2.0)

def connect(obj,a,b,r):
    a,b=Vector(a),Vector(b); d=b-a
    obj.location=(a+b)*.5;obj.scale=(r,r,d.length*.59)
    obj.rotation_euler=d.to_track_quat('Z','Y').to_euler()
def visible(obj,active):
    for c in obj.children:c.hide_render=not active
def pose(name):
    act,num=name.split('_')
    i=int(num)
    kickPose=act=='k';win=act=='w';bare=act=='t'
    jab=act in ('p0','p1','p2')
    left=act=='p0'
    high=act=='p2'
    if jab:
        wind=[0,.47,1,.36,0,0,0,0][i]
        extend=[0,0,0,.47,1,.84,.29,0][i]
    elif kickPose:
        wind=[0,.34,.75,1,.61,.18,0,0,0,.31,.24,0][i]
        extend=[0,0,0,0,.14,.66,1,.96,.78,.4,.09,0][i]
    else: wind=extend=0
    t=2*pi*i/(7 if not kickPose else 11)
    e=extend;w=wind
    x=.367+.047*w+(.012 if kickPose else -.059)*e
    z=-.102*w+(.048 if high else -.022)*e
    tilt=-3+8*w+e*(18 if kickPose else -3 if left else 4 if high else -9)
    pitch=-3*w+2*e
    yaw=-29+7*w+e*(4 if left else -6)
    looktilt=-2+(-8 if kickPose else -12 if high else -3)*e+3*w
    blink=1
    if win:
        z=[0,-.07,.01,.049,.02,0,.014,.019][i]
        pitch=[0,4,-3,-9,-8,-6,-6,-6][i]
        tilt=-3+min(1,i*.36)*4
        yaw=-29+min(1,i*.39)*24
        looktilt=[-2,1,3,9,11,8,7,7][i]
        blink=[1,.57,1,1,.083,.1,.86,1][i]
    root.location=(x,0,z)
    chest.rotation_euler=(0,rad(tilt),rad(yaw*.55))
    head.rotation_euler=(rad(pitch),rad(looktilt),rad(yaw*.45))
    tail.rotation_euler.y=rad(15*sin(t-.25)-11*e)
    for j,r in enumerate(streamers):
        r.rotation_euler.y=rad(sin(t-j*.4)*7-11+j*28-7*e)
    joint.hide_render=True
    bend.hide_render=True
    for idx,s in enumerate((-1,1)):
        ears[idx].rotation_euler.y=rad(s*(sin(t*2-.65)*10-9*w+12*e))
        eyes[idx].scale.z=blink if s>0 else 1
        brows[idx].rotation_euler.y=rad(s*(23 if win and i>1 else -7-13*e))
        legs[idx].rotation_euler=(rad(-4*s),rad(-s*(15+13*w+7*e)),rad(-24))
        legs[idx].location=(s*(.266+.08*w+.052*e),.055,-.881-z*.93)
        visible(legs[idx],not(kickPose and i in range(1,11) and idx==0))
        visible(gloves[idx],not bare)
        hands[idx].hide_render=not bare
        guard=Vector((-.774 if idx==0 else .49,-.813 if idx==0 else -.88,-.234 if idx==0 else -.329))
        angle=58 if idx==0 else 76
        hand=guard.copy()
        if jab:
            if idx==(0 if left else 1):
                offset=Vector((.14 if left else .35,.0,-.54 if high else .175 if left else -.11))
                hand+=w*offset
                if high:
                    hand+=(Vector((-1.893,-1.02,.33))-guard)*e
                    hand.z+=[0,0,0,-.38,0,.071,-.068,0][i]
                    angle+=w*8+e*4
                else:
                    hand+=(Vector((-1.908,-.74 if left else -1.05,.35 if left else .382))-guard)*e
                    hand.z+=(-.16 if left else .25)*sin(pi*e)
                    angle+=(4 if left else -6)*e-angle*e-21*w
            else:
                hand+=Vector((s*.146*e-s*.18*w,.15*e if left else .47*e,-.231*e+.08*w))
                angle-=27*e
        if kickPose:
            hand+=Vector(((.227 if idx==0 else .217)*w+(.38 if idx==0 else .67)*e,.22*e,-.07*w+(.032 if idx==0 else -.199)*e))
            angle+=(63 if idx==0 else 109)*e
        if win:
            v=min(i/3,1)
            hand+=(Vector((-.565,-.57,-.663) if idx==0 else (.78,-.679,-.185))-guard)*v
            hand.z+=([0,-.16,.14,.292,.12,0,-.055,0][i] if idx==1 else .035*sin(t))
            angle+=(20 if idx==1 else -71)*v
        if bare:
            hand=Vector((s*(.532+.122*i),-.69,-.542+.419*i))
        gloves[idx].location=hand
        gloves[idx].rotation_euler=(0,rad(angle),0)
        scale=.88+.22*e if jab and idx==(0 if left else 1) else .88
        gloves[idx].scale=(scale,)*3
        hands[idx].location=hand
        shoulder=chest.rotation_euler.to_matrix()@Vector((s*.383,-.276,-.319))
        if jab and idx==1 and not left:
            shoulder.y-=.338*e
            shoulder.x-=.27*e
        connect(arms[idx],shoulder,hand,.151)
        arms[idx].hide_render=False
        if jab and idx==1 and not left and e>0:
            elbow=shoulder.lerp(hand,.63 if high else .49)
            elbow.z-=(.44 if high else .164)*e
            elbow.y-=.101
            for pt,co in zip(bend.data.splines[0].bezier_points,(shoulder,elbow,hand)):
                pt.co=co
            joint.location=shoulder
            joint.hide_render=False
            bend.hide_render=False
            arms[idx].hide_render=True
    show=kickPose and i in range(1,11)
    visible(kick,show);shin.hide_render=not show
    if show:
        kick.location=Vector((-.47,-.236,-1.252))+Vector((-1.556,-.24,1.118))*e+Vector((-.303,-.13,.794))*w
        kick.rotation_euler=(0,rad(-76+69*e+34*w),rad(-11+10*e))
        kick.scale=(.545+.455*e+.28*w,)*3
        connect(shin,(-.165,-.19,-.833),kick.location,.197+.045*e)
    bpy.context.view_layer.update()
names=[a+'_'+str(i) for a,n in [('p0',8),('p1',8),('p2',8),('k',12),('w',8),('t',2)] for i in range(n)]
for name in (sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else names):
    pose(name)
    scene.render.filepath=str(out/(name+'.png'))
    bpy.ops.render.render(write_still=True)
