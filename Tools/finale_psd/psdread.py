import struct,sys
from PIL import Image
def rd(f,fmt):
    n=struct.calcsize('>'+fmt); return struct.unpack('>'+fmt,f.read(n))
def unpack_rle(data,w,h):
    # per-row byte counts then data
    return None
def read_channel(f,w,h,depth,comp_len_rows=None):
    pass
def parse(path):
    f=open(path,'rb')
    sig,ver,_,ch,H,W,depth,mode=struct.unpack('>4sH6sHIIHH',f.read(26))
    assert sig==b'8BPS'
    big = ver==2
    n,=rd(f,'I'); f.seek(n,1)
    n,=rd(f,'I'); f.seek(n,1)
    lm_len,=rd(f,'Q' if big else 'I')
    start=f.tell()
    li_len,=rd(f,'Q' if big else 'I')
    cnt,=rd(f,'h'); cnt=abs(cnt)
    layers=[]
    for i in range(cnt):
        t,l,b,r,nch=rd(f,'iiiiH')
        chans=[]
        for c in range(nch):
            cid,clen=rd(f,'hQ' if big else 'hI'); chans.append((cid,clen))
        sig,blend,op,clip,flags,_=struct.unpack('>4s4sBBBB',f.read(12))
        elen,=rd(f,'I'); eend=f.tell()+elen
        n,=rd(f,'I'); f.seek(n,1)       # mask
        n,=rd(f,'I'); f.seek(n,1)       # blending ranges
        nl=f.read(1)[0]; name=f.read(nl).decode('latin1')
        pad=(4-((nl+1)%4))%4; f.seek(pad,1)
        sect=None; uname=None
        while f.tell()<eend-11:
            s,key,ln=struct.unpack('>4s4sI',f.read(12))
            body=f.read(ln); 
            if ln%2 and False: pass
            if key==b'lsct' or key==b'lsdk': sect=struct.unpack('>I',body[:4])[0]
            if key==b'luni':
                L=struct.unpack('>I',body[:4])[0]; uname=body[4:4+L*2].decode('utf-16be')
        f.seek(eend)
        layers.append(dict(clip=clip,top=t,left=l,bottom=b,right=r,chans=chans,name=uname or name,flags=flags,opacity=op,sect=sect,blend=blend))
    for L in layers:
        w=L['right']-L['left']; h=L['bottom']-L['top']
        L['w']=w;L['h']=h
        planes={}
        for cid,clen in L['chans']:
            data=f.read(clen)
            comp=struct.unpack('>H',data[:2])[0]
            body=data[2:]
            if w<=0 or h<=0: planes[cid]=b''; continue
            if comp==0: planes[cid]=body
            elif comp==1:
                cntsz=4 if big else 2
                counts=struct.unpack('>%d%s'%(h,'I' if big else 'H'),body[:h*cntsz])
                pos=h*cntsz; rows=[]
                for c in counts:
                    chunk=body[pos:pos+c]; pos+=c
                    out=bytearray(); i=0
                    while i<len(chunk):
                        n=chunk[i]; i+=1
                        if n<128: out+=chunk[i:i+n+1]; i+=n+1
                        elif n>128: out+=bytes([chunk[i]])*(257-n); i+=1
                    rows.append(bytes(out))
                planes[cid]=b''.join(rows)
            else: raise Exception('comp %d'%comp)
        L['planes']=planes
    return W,H,layers
def layer_image(L):
    w,h=L['w'],L['h']
    if w<=0 or h<=0: return None
    p=L['planes']
    def band(cid): return Image.frombytes('L',(w,h),p[cid]) if cid in p and len(p[cid])==w*h else Image.new('L',(w,h),255 if cid==-1 else 0)
    return Image.merge('RGBA',(band(0),band(1),band(2),band(-1)))
if __name__=='__main__':
    W,H,layers=parse(sys.argv[1])
    print(W,H,len(layers))
    for i,L in enumerate(layers):
        print(i,repr(L['name']),L['sect'],(L['left'],L['top'],L['right'],L['bottom']),L['opacity'],'vis' if not (L['flags']&2) else 'hidden')
