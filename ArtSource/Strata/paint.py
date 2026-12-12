# Linear albedo modulation. Planar mapping uses the dominant face axis to retain texel density.
def paint(mesh,rgb):
    layer=mesh.color_attributes.new(name='Pigment',type='FLOAT_COLOR',domain='POINT')
    layer.data.foreach_set('color',np.column_stack([rgb,np.ones(len(rgb))]).astype('f').ravel())
    mesh.update()
def pigment(mat):
    tree=mat.node_tree
    col=tree.nodes.new('ShaderNodeVertexColor')
    col.layer_name='Pigment'
    col.location=(-580,150)
    mul=tree.nodes.new('ShaderNodeMixRGB')
    mul.location=(-340,150)
    mul.blend_type='MULTIPLY'
    mul.inputs[0].default_value=1
    mul.inputs[1].default_value=mat.diffuse_color
    tree.links.new(col.outputs[0],mul.inputs[2])
    tree.links.new(mul.outputs[0],tree.nodes.get('Principled BSDF').inputs[0])
for material in [grass,sand,cliff,cap]: pigment(material)
def uvbox(mesh,verts,tris):
    xyz=verts[tris]
    normals=np.cross(xyz[:,1]-xyz[:,0],xyz[:,2]-xyz[:,0])
    axis=abs(normals).argmax(1)
    u=np.where((axis==0)[:,None],xyz[:,:,1],xyz[:,:,0])
    v=np.where((axis==2)[:,None],xyz[:,:,1],xyz[:,:,2])
    uv=mesh.uv_layers.new(name='RockScale')
    uv.data.foreach_set('uv',np.stack([u,v],axis=-1).astype('f').ravel()/3)
def mottling(x,y,z):
    s=np.sin
    return (.075*s(1.23*x+1.92*y+s(3*z+1.7*x))+.062*s(4.37*x-5.77*y+3*z+2*s(2.1*x))
        +.056*s(11.2*y+9.8*x+8*z+s(9*x))+.036*s(19*x-22*y+14*z))
for key in geo.files:
    if key.endswith('_tri'): continue
    mesh=bpy.data.meshes[key]
    x,y,z=geo[key].T
    uvbox(mesh,geo[key],geo[key+'_tri'])
    m=mottling(x,y,z)
    if key=='Terrace':
        # Coherent noise in meadow space avoids bands aligned with triangulation.
        gen=np.random.default_rng(382)
        m=np.zeros_like(x)
        for span,amp in [(3.5,.108),(1.13,.078),(.52,.065),(.21,.045)]:
            i=(x+30)/span
            j=(y+36)/span
            u,v=np.int32(i),np.int32(j)
            a=gen.normal(size=(u.max()+2,v.max()+2))
            f,g=i-u,j-v
            m+=amp*((a[u,v]*(1-f)+a[u+1,v]*f)*(1-g)+(a[u,v+1]*(1-f)+a[u+1,v+1]*f)*g)
        lush=np.clip((y+.43*x+10)/17,0,1)
        rgb=np.stack([1.03+1.3*m-.32*lush,.963+.93*m-.19*lush,.94-.45*m+.26*lush],1)
        rgb+=np.random.default_rng(813).normal(0,.07,(len(z),1))
        # Blend dune sand through dry ochre grass to green blades, preserving linear HDR values.
        weight=np.clip((.653-z+.09*m)*6.5,0,1)*np.clip((-y-.95*x-14.4)*1.6,0,1)
        soil=np.array([.92,.6,.245])[None,:]*(1+m[:,None]*.51)
        soil[z<.17]*=[.83,.74,.74]
        rgb=rgb*(1-weight[:,None])+weight[:,None]*soil/np.array(grass.diffuse_color[:3])
        intertidal=np.clip((.085-z)*5,0,1)[:,None]
        stone=(1+m[:,None]*.58)*np.array([.36,.29,.237])
        rgb=rgb*(1-intertidal)+intertidal*stone/np.array(grass.diffuse_color[:3])
        mesh.polygons.foreach_set('material_index',np.zeros(len(mesh.polygons),'i'))
    else:
        band=np.sin(z*4.6+x*1.4-y*.68+3*m)
        fade=np.clip((z-.58)*.34,0,1)
        rgb=np.stack([.72+fade*.32+m,.69+fade*.31+m,.84+fade*.16+m*.74],1)
        rgb+=.055*band[:,None]
        rgb[z<.24]*=[.62,.61,.67]
    paint(mesh,np.maximum(.03,rgb))
# The water plane keeps a single material. Its packed map derives from 3D tide cuts.
d=np.load(out/'littoral.npy')
y,x=np.indices(d.shape)*.08-32
m=mottling(x*.54,y*1.45,0)
r=np.random.default_rng(114)
for span,amp in [(80,.09),(25,.065),(10,.04),(4,.045),(2,.035)]:
    w=800//span
    a=r.normal(size=(w+1,w+1))
    i,j=np.indices((800,800))/span
    i=np.clip(i+.1*np.sin(j*3),0,w-.00001)
    u,v=np.floor(i).astype(int),np.floor(j).astype(int)
    f,g=i-u,j-v
    m+=amp*((a[u,v]*(1-f)+a[u+1,v]*f)*(1-g)+(a[u,v+1]*(1-f)+a[u+1,v+1]*f)*g)
for _ in range(3): m=(m*2+np.roll(m,1,0)+np.roll(m,-1,0)+np.roll(m,1,1)+np.roll(m,-1,1))/6
u=np.exp(-d*.385)
foam=np.clip((.085-abs(d-.18-.46*m))*13,0,1)+np.clip((.098-abs(d-.74-m*1.35)) *11,0,1)*np.clip(.24+m*3.9,0,.85)
rgba=np.stack([.045+.16*u,.195+.34*u,.415+.105*u,np.ones_like(d)],2)
rgba[:,:,:3]+=m[:,:,None]*[.066,.23,.28]
rgba[:,:,:3]+=foam[:,:,None]*[.74,.63,.49]
blend=np.clip((32-np.maximum(abs(x),abs(y)))/6,0,1)
rgba[:,:,:3]=rgba[:,:,:3]*blend[:,:,None]+(1-blend[:,:,None])*[.045,.195,.415]
img=bpy.data.images.new('Tidal shallows',800,800,float_buffer=True)
img.colorspace_settings.name='Non-Color'
img.pixels.foreach_set(rgba.astype('f').ravel())
img.pack()
tree=sea.data.materials[0].node_tree
tex=tree.nodes.new('ShaderNodeTexImage')
tex.location=(-420,100)
tex.image=img
tex.extension='EXTEND'
tree.links.new(tex.outputs[0],tree.nodes.get('Principled BSDF').inputs[0])
for loop in sea.data.uv_layers.active.data:
    loop.uv=(loop.uv-Vector((.5,.5)))*(440/64)+Vector((.5,.5))

