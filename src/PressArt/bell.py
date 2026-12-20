# Love and Peace. Bell, a tiny dairy guardian. Blender 5.2 headless.
# blender -b --factory-startup -t 16 -P bell.py
# To render selected poses append -- 0 20 25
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
# Separate cartoon prop and hands
prop=group('Moonbeam',root)
arms=[]
for s in (-1,1):
    arms.append(ell(root,'Sleeve',(0,0,0),(.138,.138,.32),white))
    ell(prop,'Mittens',(s*.171,0,0),(.149,.161,.154),boot)
segment(prop,'Blue grip',(-.326,0,0),(.354,0,0),.077,teal)
ell(prop,'Gold tip',(.343,0,0),(.062,.092,.094),gold)
ell(prop,'Sun guard',(-.34,0,0),(.065,.225,.238),gold)
ell(prop,'Guard highlight',(-.355,-.178,0),(.046,.041,.116),yellow)
def crescent():
    v=[];f=[];cols=[]
    for i in range(25):
        t=i/24;z=.17*t*t;th=.11*(1-.18*t)*(1-max(0,(t-.82)/.18)**2)
        for yy,zz in [(0,1),(-.04,.77),(-.05,-.12),(-.026,-.92),(0,-1),(.034,0)]:
            v.append((-.367-t*1.52,yy,z+zz*th))
        if i:
            for k in range(6):
                a=i*6+k;b=i*6+(k+1)%6
                f.append((a-6,a,b,b-6));cols.append([0,1,2,0,2,1][k])
    o=mesh(prop,'Moonbeam',v,f,rim,False);o.data.materials.append(silver);o.data.materials.append(ice)
    for idx,c in enumerate(cols):o.data.polygons[idx].material_index=c
crescent()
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
def pose(i):
    t=i*2*pi/12
    run=i<12
    kf={
        0:(0,0,-7,0,-30,0,-.54,-.36,32),
        12:(0,0,-7,0,-30,0,-.54,-.36,32),
        14:(.04,-.14,9,0,-23,7,-.28,-.16,53),
        17:(.08,-.18,11,3,-21,6,.04,-.07,90),
        18:(.06,-.12,8,1,-23,4,-.16,-.04,69),
        19:(.01,.015,-4,0,-31,-6,-.42,-.16,41),
        20:(-.068,.031,-10,-1,-35,-7,-.589,-.24,11),
        21:(-.093,-.105,-12,1,-38,-7,-.565,-.333,-12),
        22:(-.09,-.14,-13,3,-40,-8,-.49,-.355,-26),
        23:(-.06,-.125,-10,2,-37,-6,-.466,-.345,-29),
        25:(0,.028,0,0,-12,0,-.562,-.427,-12),
        27:(0,.018,0,-5,-5,8,-.608,-.44,1),
        29:(0,0,1,-6,-4,10,-.611,-.434,2),
        31:(0,.025,1,-3,-5,8,-.605,-.437,0),
        33:(0,-.16,4,3,-15,2,-.48,-.423,-11),
        35:(0,.008,4,-3,5,6,-.505,-.278,12),
        37:(.03,.097,7,-5,20,7,-.511,-.226,23),
        39:(.03,.034,11,-6,25,6,-.46,-.172,34)}
    a=max(j for j in kf if j<=i);b=min(j for j in kf if j>=i)
    x,z,tilt,pitch,yaw,looktilt,px,pz,angle=[v+(w-v)*(i-a)/max(1,b-a) for v,w in zip(kf[a],kf[b])]
    if run:
        z=.044-.088*cos(t*2);pitch=3*sin(t*2);tilt-=3*sin(t)
        yaw+=6*sin(t);px+=.093*sin(t);pz+=.071*sin(t*2);angle+=7*sin(t)
    root.location=(.367+x,0,z)
    chest.rotation_euler=(0,rad(tilt),rad(yaw*.55))
    head.rotation_euler=(rad(pitch),rad(looktilt),rad(yaw*.45))
    blink=.07 if i in (14,28,29) else .63 if i in (13,15,27,30) else 1
    for idx,s in enumerate((-1,1)):
        ears[idx].rotation_euler.y=rad(s*(sin(t*2-.65)*10+(10 if i==17 else 0)))
        eyes[idx].scale.z=blink if s>0 else .55 if i==14 else 1
        brows[idx].rotation_euler.y=rad(s*(-11 if i<23 else 26))
        spin=47*s*sin(t) if run else s*(20 if i<24 else 3 if i<34 else 36)
        legs[idx].rotation_euler=(rad(spin*.75),rad(spin+s*9),rad(-24 if i<34 else 20))
    tail.rotation_euler.y=rad(10*sin(t-.3)+3)
    for j,r in enumerate(streamers):
        r.rotation_euler.y=rad((sin(t-j*.4)*7-12)+j*28)
    prop.location=(px,-1.08,pz)
    prop.rotation_euler=(0,rad(angle),0)
    for idx,s in enumerate((-1,1)):
        o=arms[idx]
        shoulder=chest.rotation_euler.to_matrix()@Vector((s*.465,-.17,-.315))
        hand=prop.location+prop.rotation_euler.to_matrix()@Vector((s*.171,0,0))
        d=hand-shoulder
        o.location=(shoulder+hand)*.5;o.scale=(.148,.148,d.length*.546)
        o.rotation_euler=d.to_track_quat('Z','Y').to_euler()
    bpy.context.view_layer.update()
indices=[int(v) for v in sys.argv[sys.argv.index('--')+1:]] if '--' in sys.argv else range(26)
for i in indices:
    pose(i);scene.render.filepath=str(out/('%03d.png'%i))
    bpy.ops.render.render(write_still=True)
