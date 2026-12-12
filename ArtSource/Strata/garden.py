# Compact evergreen cushions rooted on upward rock faces, shaped in local crown space.
import bmesh,random,math
rng=random.Random(17)
uniform=rng.uniform
palette=[mat('Leaf_Shadow',(.071,.135,.042)),mat('Leaf_Moss',(.18,.26,.036)),mat('Leaf_Lime',(.34,.429,.051)),mat('Leaf_Tip',(.755,.689,.071))]
template=bmesh.new()
bmesh.ops.create_icosphere(template,subdivisions=1,radius=1)
template.verts.index_update()
base=[v.co.copy() for v in template.verts]
faces=[[v.index for v in f.verts] for f in template.faces]
template.free()
def cushion(pos,size,tone):
    start=len(vs)
    for v in base:
        r=uniform(.86,1.14)
        vs.append((pos.x+v.x*r*size,pos.y+v.y*r*size*.88,pos.z+v.z*size*r*.65))
    for f in faces:
        fs.append([i+start for i in f])
        idx.append(tone)
palette.extend([mat('Petal_Apricot',(1,.387,.277)),mat('Petal_Cream',(1,.909,.624)),mat('Petal_Gold',(1,.616,.056))])
def leaves(origin,scale,count,tone):
    for i in range(count):
        a=i*2.4+uniform(-.3,.3)
        d=Vector((math.cos(a),math.sin(a),0))
        up=Vector((0,0,1))
        right=Vector((-d.y,d.x,0))
        h=scale*uniform(.7,1.26)
        reach=uniform(.3,1.3)
        side=right*h*uniform(.085,.21)
        mid=origin+h*(d*reach*.4+up*.71)
        tip=origin+h*(d*reach+up*(1.33-.46*reach))
        start=len(vs)
        vs.extend([origin,mid-side,mid+up*.065*h,mid+side,tip])
        for tri in [(0,2,1),(0,3,2),(1,2,4),(2,3,4)]:
            fs.append([start+j for j in tri])
            idx.append(min(3,tone+int(4 in tri and i%3==0)))
def flowers(q,scale,col):
    for j in range(5):
        a=j*2.4
        core=q+Vector((math.cos(a)*.2,math.sin(a)*.18,uniform(-.08,.09)))*scale
        cushion(core,.084*scale,6)
        for k in range(5):
            b=k*math.tau/5
            cushion(core+Vector((math.cos(b),.55*math.sin(b),.74*math.sin(b)))*scale*.084,.069*scale,col)
for key in ['West_Back','West_Scarp','West_Spur','West_Toe','WestCloven','WestSkirt','Spur_Lip','Saddle','North_Left','Summit','North_Right','East_Crown','East_Shelf','East_Point']:
    rock=bpy.data.objects[key]
    vs=[];fs=[];idx=[]
    pts=geo[key]
    lower=pts.min(0)
    upper=pts.max(0)
    centres=[]
    for _ in range(400):
        x,y=[uniform(lower[i],upper[i]) for i in range(2)]
        hit,p,n,_=rock.ray_cast((x,y,11),(0,0,-1))
        if not hit or n.z<.52 or p.z<upper[2]*.74: continue
        size=uniform(.68,1.16) if key not in ['East_Point','West_Toe','Spur_Lip'] else uniform(.51,.85)
        if any((q-p).length<(size+r)*.57 for q,r in centres): continue
        if key in ('West_Spur','Spur_Lip') and x>-8.15: continue
        if key=='East_Crown' and y<11.65: continue
        if key=='WestCloven' and x<-12: size*=1.35
        if key=='West_Scarp' and y<7.6: continue
        if key=='North_Right' and x<5.73: size*=.74
        if key=='WestSkirt':
            if x>-12.6 or y<-.5: continue
            size*=.78
        if key=='East_Point' and y<-.4: size*=1.24
        centres.append((p,size))
        cushion(p,size*.78,0)
        for j in range(6):
            a=j*2.4
            edge=Vector((math.cos(a),math.sin(a),0))
            cushion(p+edge*size*.58,size*.43,1 if j%2 else 0)
            leaves(p+edge*size*.68-Vector((0,0,.14))*size,size*.46,5,1)
        if len(centres)%4==1:
            leaves(p+Vector((-.18,.05,.52))*size,size*.66,11,2)
        if len(centres)==2 or (len(centres)==7 and key=='WestCloven'):
            flowers(p+Vector((-.19,-.68,.66))*size,size*1.2,rng.choice([4,5,6]))
        for j in range(11):
            a=j*2.4
            rad=.63*math.sqrt(j/11)
            q=p+Vector((math.cos(a)*rad,math.sin(a)*rad,.52-.6*rad**2))*size
            tone=rng.choice([1,1,2])
            cushion(q,size*uniform(.4,.63),tone)
            for k in range(3):
                off=Vector((uniform(-.25,.25),uniform(-.25,.25),uniform(.16,.3)))
                cushion(q+off*size,size*uniform(.19,.31),min(3,tone+rng.choice([0,0,1])))
            if j%2==0:
                leaves(q+Vector((-.11,-.22,.15))*size,size*.44,6,tone)
    if not vs: continue
    if key in ('West_Back','WestCloven','Summit','East_Shelf','East_Crown','Saddle'):
        # Accent flowers at the front lip of a crown, picked by exposure.
        p,size=max(centres,key=lambda e:e[0].z-.78*e[0].y)
        for j in range(3):
            a=j*2.4
            flowers(p+Vector((.26*math.cos(a),-.705,.66+.2*math.sin(a)))*size,size*1.19,[4,6,5][j])
    mesh=bpy.data.meshes.new('Scrub_'+key)
    mesh.from_pydata(vs,[],fs)
    for material in palette: mesh.materials.append(material)
    mesh.polygons.foreach_set('material_index',np.array(idx,'i'))
    mesh.update()
    sc.collection.objects.link(bpy.data.objects.new(mesh.name,mesh))
# Tufts emerge only on the fringe where stone meets the terrace.
vs=[];fs=[];idx=[]
meadow=bpy.data.objects['Terrace']
rocks=[bpy.data.objects[k] for k in geo.files if not k.endswith('_tri') and k!='Terrace']
for rock in rocks:
    box=np.asarray(rock.bound_box)
    lo,hi=box.min(0)-.56,box.max(0)+.56
    for i in range(135):
        x,y=uniform(lo[0],hi[0]),uniform(lo[1],hi[1])
        ok,p,_,_=meadow.ray_cast((x,y,9),(0,0,-1))
        if not ok or p.z<.49: continue
        root=rock.closest_point_on_mesh(p,distance=.52)
        if not root[0] or root[2].z<-.35: continue
        if any(ob.ray_cast((x,y,10),(0,0,-1),distance=10-p.z)[0] for ob in rocks): continue
        leaves(p-Vector((0,0,.054)),uniform(.16,.39),rng.randint(5,10),rng.choice([1,2,2]))
        if rng.random()<.055: flowers(p+Vector((0,0,.235)),.55,5)
# Loose meadow borders and small chalk daisies outside the buildable grid.
cells=np.argwhere(np.load(out/'Fit/buildable.npy'))
ax,ay=cells.T*.2-np.array([[4],[12.4]])
mx=-4.4+.93*(ax-ay)/math.sqrt(2)
my=-4.8+.93*(ax+ay)/math.sqrt(2)
for x0,y0 in [(-9.8,-1),(-7.6,-9.4),(-3.45,-14.8),(2.2,-14.2),(6.8,-8.6),(9,-4.6),(5.8,6.4),(2.1,13.5),(-1.8,11.3)]:
    for j in range(21):
        x,y=rng.gauss(x0,.55),rng.gauss(y0,.41)
        if np.min((mx-x)**2+(my-y)**2)<.7: continue
        ok,p,_,_=meadow.ray_cast((x,y,9),(0,0,-1))
        if not ok or p.z<.6: continue
        if any(ob.ray_cast((x,y,10),(0,0,-1),distance=10-p.z)[0] for ob in rocks): continue
        leaves(p-Vector((0,0,.036)),uniform(.115,.265),6,rng.choice([1,2,2]))
        if j%5==0: flowers(p+Vector((0,0,.14)),.55,5)
mesh=bpy.data.meshes.new('Scrub_Foothills')
mesh.from_pydata(vs,[],fs)
for material in palette: mesh.materials.append(material)
mesh.polygons.foreach_set('material_index',np.array(idx,'i'))
mesh.update()
sc.collection.objects.link(bpy.data.objects.new(mesh.name,mesh))
