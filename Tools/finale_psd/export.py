from psdread import *
import numpy as np
import os,sys,tempfile
W,H,layers=parse('/Users/yyz/Downloads/phase_2.psd')
out='/Users/yyz/wkspaces/Oceanus-oceanus/Oceanus/Assets/Resources/Oceanus/finale'
def layer_canvas(L):
    li=layer_image(L); 
    t=np.zeros((H,W,4),np.float32)
    if li is None: return t
    a=np.asarray(li).astype(np.float32)/255
    l,tp=L['left'],L['top']
    x0,y0=max(0,l),max(0,tp); x1,y1=min(W,l+li.width),min(H,tp+li.height)
    if x1>x0 and y1>y0: t[y0:y1,x0:x1]=a[y0-tp:y1-tp,x0-l:x1-l]
    return t
def blend(base,src,mode):
    # base,src: straight-alpha float arrays HxWx4
    ab=base[...,3:4]; as_=src[...,3:4]*1.0
    cb=base[...,:3]; cs=src[...,:3]
    if mode==b'over':
        B=np.where(cb<=0.5,2*cb*cs,1-2*(1-cb)*(1-cs))
    else: B=cs
    ao=as_+ab*(1-as_)
    co=((1-as_)*ab*cb + (1-ab)*as_*cs + ab*as_*B)/np.maximum(ao,1e-6)
    return np.concatenate([co,ao],axis=-1)
def comp(idx):
    """Composite bottom-to-top, honouring clipping masks: a run of clip=1 layers is painted
    only inside the alpha of the clip=0 layer under them."""
    acc=np.zeros((H,W,4),np.float32)
    group=None; mode=None                          # the open clipping group and its base's blend mode
    for i in idx:
        L=layers[i]
        if L['sect'] is not None or L['flags']&2: continue
        src=layer_canvas(L); src[...,3]*=L['opacity']/255
        if L['clip'] and group is not None:
            a=group[...,3:4].copy()
            opaque=np.concatenate([group[...,:3],np.ones_like(a)],axis=-1)
            group=np.concatenate([blend(opaque,src,L['blend'])[...,:3],a],axis=-1)
        else:
            if group is not None: acc=blend(acc,group,mode)
            group,mode=src,L['blend']
    if group is not None: acc=blend(acc,group,mode)
    return Image.fromarray((np.clip(acc,0,1)*255+0.5).astype(np.uint8),'RGBA')
# The layers of each folder, read from the PSD's own section markers (bottom to top: a divider opens a
# folder, the folder record closes it). Never hand-count them: dropping a folder's bottom layer loses the
# shape everything above it is clipped to.
folders=[]; open_=[]
for i,L in enumerate(layers):
    if L['sect']==3: open_.append([])
    elif L['sect'] in (1,2): folders.append(open_.pop())
    else:
        for o in open_: o.append(i)
leaf=[f for f in folders if f and len(f)<12]          # the eight part folders; the two frame folders are bigger
assert len(leaf)==8, [len(f) for f in folders]
for n,idx in enumerate(leaf):
    comp(idx).save('%s/%s_%s.png'%(out,'ab'[n//4],'BCDE'[n%4]))
    print('ab'[n//4],'BCDE'[n%4],idx[0],idx[-1])
# preview of whole frame a over dark
im=Image.new('RGBA',(W,H),(10,20,40,255))
for g in 'BCDE': im.alpha_composite(Image.open('%s/a_%s.png'%(out,g)))
im.save(sys.argv[1] if len(sys.argv)>1 else os.path.join(tempfile.gettempdir(),'prevA.png'))
