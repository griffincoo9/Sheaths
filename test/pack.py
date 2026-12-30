# turns the sheaths of the Unity 6 project into one small file the mod builds them from
import re,struct,glob,gzip,json,os
S6='C:/Users/Griffin/Documents/att 6/Assets/Sheaths/'; RES=S6+'Resources/'; new=json.load(open('new.json')); base='C:/Users/Griffin/Documents/att 6/Assets/'
rd=lambda p:open(p,encoding='utf-8').read()
def docs(t):
    r={}
    for x in re.split(r'(?m)^--- ',t)[1:]:
        m=re.match(r'!u!(\d+) &(-?\d+)',x); r[m[2]]=(int(m[1]),x)
    return r
def one(d,k,default=None):
    m=re.search(r'(?m)^\s*(?:- )?'+re.escape(k)+r': (.*)$',d); return m[1].strip() if m else default
nums=lambda s:[float(x) for x in re.findall(r': (-?[\d.]+(?:e-?\d+)?)',s)]
fid=lambda s:re.search(r'fileID: (-?\d+)',s)[1]
gid=lambda s:re.search(r'guid: (\w+)',s)[1]
def lst(d,k):
    m=re.search(r'(?m)^  '+re.escape(k)+r':\n((?:  - .*\n)*)',d); return re.findall(r'fileID: (-?\d+)',m[1]) if m else []
name=lambda g:os.path.splitext(os.path.basename(new[g].replace('\\','/')))[0]
def assetname(g): return one(rd(base+new[g]),'m_Name')
out=bytearray()
def W(f,*a): out.extend(struct.pack('<'+f,*a))
def T(s): b=s.encode(); W('H',len(b)); out.extend(b)
def B(b): W('i',len(b)); out.extend(b)
SZ={0:4,1:2,2:1,10:4,11:4}
def mesh(t,label):
    n=int(re.search(r'm_VertexCount: (\d+)',t)[1]); ch=[tuple(map(int,c)) for c in re.findall(r'- stream: (\d+)\s+offset: (\d+)\s+format: (\d+)\s+dimension: (\d+)',t)]
    raw=bytes.fromhex(re.search(r'_typelessdata: (\w*)',t)[1]); ix=bytes.fromhex(re.search(r'm_IndexBuffer: ([0-9a-f]*)',t)[1]); assert re.search(r'm_IndexFormat: 0',t); assert len(re.findall(r'firstByte',t))==1 or label=='Far'; assert set(re.findall(r'baseVertex: (\d+)',t))=={'0'} and set(re.findall(r'topology: (\d+)',t))=={'0'}
    assert all(c[2]==0 for c in ch if c[3]),ch; stride={}
    for s,o,f,d in ch:
        if d: stride[s]=max(stride.get(s,0),o+4*d)
    bas={}; at=0
    for s in sorted(stride): at=(at+15)//16*16; bas[s]=at; at+=stride[s]*n
    assert (at+15)//16*16==(len(raw)+15)//16*16
    get=lambda i:[struct.unpack_from('<%df'%ch[i][3],raw,bas[ch[i][0]]+stride[ch[i][0]]*v+ch[i][1]) for v in range(n)]
    has=[i for i,c in enumerate(ch) if c[3]]; assert set(has)<= {0,1,2,3,4},has
    T(label); W('i',n); W('??',2 in has,3 in has)
    for v in get(0): W('3f',*v)
    for v in get(1): W('3f',*v)
    if 2 in has:
        for v in get(2): W('4f',*v)
    if 3 in has:
        for v in get(3): W('4f',*v)
    for v in get(4) if 4 in has else [(0,0)]*n: W('2f',*v[:2])
    W('i',len(ix)//2); out.extend(ix); assert max(struct.unpack('<%dH'%(len(ix)//2),ix))<n; return n,has
order=['Short Sword Sheath','Longsword Sheath','Dagger Sheath','Katana Sheath','Large Sword Sheath','Custom Katana Sheath','Rapier Sheath']
# the materials only sheaths have
own=sorted(glob.glob(RES+'PhysicalMaterial/Sheaths/*.asset')); W('i',len(own))
for f in own:
    t=rd(f); n=one(t,'m_Name'); src={'Own Katana Black':'Walnut','Own Katana Bronze':'Gold'}.get(n,'Dais Leather'); m=rd(S6+'Parts/'+n+'.mat') if os.path.exists(S6+'Parts/'+n+'.mat') else rd(base+'Material/'+n+'.mat')
    T(n); W('i',int(one(t,'hash'))); T(src); cols=re.findall(r'(_Color\d?): (\{r.*\})',m); W('i',len(cols))
    for k,v in cols: T(k); W('4f',*nums(v))
    png=S6+'Parts/'+n+'.png'; B(open(png,'rb').read() if os.path.exists(png) else b'')
    W('ff',float(one(m,'_Metallic')),float(one(m,'_Glossiness'))); print('stuff',n,one(t,'hash'),'like',src,[k for k,_ in cols])
W('i',len(order))
for s in order:
    P=rd(RES+'Network Prefabs/Sheaths/'+s+'.prefab'); D=docs(P); M=docs(rd(S6+'Parts/'+s+' Mesh.asset')); I=rd(RES+'Items/Items/Sheaths/'+s+'.asset'); R=rd(RES+'GenericCraftingRecipe/'+s+' Recipe.asset'); G=rd(RES+'Pages/Glyphs/Glyph_'+s.replace(' ','_')+'.asset')
    go={k:d for k,(t,d) in D.items() if t==1}; tr={k:d for k,(t,d) in D.items() if t==4}; tf={fid(one(d,'m_GameObject')):k for k,d in tr.items()}; nm=lambda g:one(go[g],'m_Name'); on=lambda d:fid(one(d,'m_GameObject'))
    mono=lambda *keys:[(k,d) for k,(t,d) in D.items() if t==114 and all(re.search(r'(?m)^  '+x+':',d) for x in keys)]
    root=[k for k,d in tr.items() if fid(one(d,'m_Father'))=='0'][0]; rootgo=on(tr[root])
    net=mono('embeddedEntities')[0][1]; sh=mono('fits','wornFree')[0][1]
    T(s); W('I',int(one(net,'hash'))); 
    T(one(I,'description')); W('iI',int(one(I,'hash')),int(one(I,'prefabHash'))); assert one(I,'prefabHash')==one(net,'hash'); W('f',float(one(I,'weight')))
    pos=lambda b:(nums(re.search(r'storePosition: (.*)',b)[1]),nums(re.search(r'storeEuler: (.*)',b)[1]))
    for x in pos(re.search(r'(?s)normalPositioning:(.*?)customPositions',I)[1]): W('3f',*x)
    cp=re.split(r'(?m)^  - ',re.search(r'(?s)customPositions:\n(.*?)customPositionsWhenCrafted',I)[1])[1:]; W('i',len(cp))
    for c in cp:
        T(assetname(gid(re.search(r'dockType: (.*)',c)[1]))); 
        for x in pos(c): W('3f',*x)
    T(one(G,'m_Name')); W('i',int(one(G,'hash'))); B(open(S6+'Parts/'+one(G,'m_Name')+'.png','rb').read()); imp=rd(S6+'Parts/'+one(G,'m_Name')+'.png.meta'); W('f',float(one(imp,'spritePixelsToUnits')))
    # models
    ids=list(M); W('i',len(ids)); mi={k:i for i,k in enumerate(ids)}; info=[mesh(M[k][1],one(M[k][1],'m_Name')) for k in ids]
    W('i',mi[[k for k in ids if one(M[k][1],'m_Name')=='Far'][0]])
    # pieces, in the order the prefab lists them
    res=mono('hashes','parts','blockDecrafting')[0][1]; hs=struct.unpack('<%di'%(len(one(res,'hashes').rstrip('i'))//8),bytes.fromhex(re.match(r'[0-9a-f]*',one(res,'hashes'))[0])); pr=lst(res,'parts'); assert len(pr)==len(hs); emb=lst(net,'embeddedEntities'); W('i',len(pr)); piece={}
    look=[]
    for p,h in zip(pr,hs):
        d=D[p][1]; g=on(d); ent=[x for k,x in mono('embeddedId') if on(x)==g][0]; eid=int(one(ent,'embeddedId')); assert int(one(ent,'hash'))==h; T(nm(g)); W('ii',h,eid); look.append(eid)
        stuff=assetname(gid(one(d,'physicalMaterial'))); T(stuff); rs=lst(d,'renderers'); W('i',len(rs))
        for r in rs:
            q=D[r][1]; o=on(q); mf=[x for t,x in D.values() if t==33 and on(x)==o][0]; mat=assetname(re.search(r'm_Materials:\n\s*- .*guid: (\w+)',q)[1]); k=fid(one(mf,'m_Mesh')); T(nm(o)); T(mat); W('i',mi[k]); piece.setdefault(h,[]).append(mi[k])
    # solid things
    pick=mono('childrenColliders','grabPoints')[0][1]; cc=lst(pick,'childrenColliders'); W('i',len(cc)); dock=mono('snapPoint','hasContentsRange')[0][1]; dg=on(dock); tq=lambda k:nums(one(tr[k],'m_LocalPosition'))+nums(one(tr[k],'m_LocalRotation'))
    for c in cc:
        t,d=D[c]; g=on(d); T(nm(g)); W('b',1 if g==dg else 0); W('i',int(one(go[g],'m_Layer'))); W('7f',*tq(tf[g])); W('?',one(d,'m_Enabled')=='1')
        if t==65: W('b',0); W('?',one(d,'m_IsTrigger')=='1'); W('3f',*nums(one(d,'m_Center'))); W('3f',*nums(one(d,'m_Size')))
        else: assert t==64; W('b',1); W('?',one(d,'m_Convex')=='1'); W('i',mi[fid(one(d,'m_Mesh'))])
    W('7f',*tq(tf[dg])); W('7f',*tq(fid(one(dock,'snapPoint')))); 
    gp=re.split(r'(?m)^  - ',re.search(r'(?s)  grabPoints:\n(.*?)\n  item:',pick)[1])[1:]; W('i',len(gp))
    for x in gp: W('3f',*nums(one(x,'position'))); W('3f',*nums(one(x,'rotationEuler'))); W('3f',*nums(one(x,'linear'))); W('i',int(one(x,'rotationMode')))
    lod=[d for t,d in D.values() if t==205][0]; hts=[float(x) for x in re.findall(r'screenRelativeHeight: (\S+)',lod)]; assert len(hts)==2; W('2f',*hts)
    # how it slides
    W('3f',float(one(sh,'bend')),float(one(sh,'wornFree')),float(one(sh,'open'))); feel=re.search(r'(?s)  feel:\n(.*?)\n  \w',sh)[1]; fl=['entryAngle','entryRoll','entryMiss','entryDepth','lockPull','lockDepth','drag','follow','handSpeed','grip','rub','fallSpeed']
    for k in fl: W('f',float(one(feel,k)))
    W('??',one(feel,'eitherWay')=='1',one(feel,'holdWhenLetGo')=='1'); assert len(re.findall(r':',feel))==14
    fits=re.split(r'(?m)^  - ',re.search(r'(?s)  fits:\n(.*?)  feel:',sh)[1])[1:]; W('i',len(fits)); fh=[]
    for x in fits: fh.append(int(one(x,'prefab'))); W('I',fh[-1]); W('3f',*nums(one(x,'position'))); W('4f',*nums(one(x,'rotation'))); W('f',float(one(x,'depth')))
    # the page
    T(one(R,'m_Name')); W('i',int(one(R,'hash'))); assert int(re.search(r'(?m)^  resultHash: (\d+)',R)[1])==int(one(net,'hash'))
    body=R.split('  pieces:\n')[1]; m=re.search(r'(?m)^  resultHash',body); so=body[m.start():]; W('3f',*nums(one(so,'position'))); W('4f',*nums(one(so,'rotation')))
    ps=re.split(r'(?m)^  - (?=position)',body[:m.start()])[1:]; W('i',len(ps)); src=[]
    for x in ps:
        h=int(re.search(r'(?m)^    hash: (-?\d+)',x)[1]); assert h==int(one(x,'resultHash')) and h in piece; mm=mi[fid(one(x,'mesh'))]; assert mm in piece[h]; W('3f',*nums(re.search(r'      position: (.*)',x)[1])); W('4f',*nums(re.search(r'      rotation: (.*)',x)[1])); W('iii',mm,int(one(x,'level')),h); sn=assetname(gid(one(x,'source'))); T(sn); src.append((int(one(x,'level')),sn)); W('ff',float(one(x,'failureHealth')),float(one(x,'minChiselHitDamageToFall')))
        nb=re.search(r'(?s)nails:(.*?)devianceToDamage',x)[1]; np=[nums(v) for v in re.findall(r'position: (.*)',nb)]; nr=[nums(v) for v in re.findall(r'rotation: (.*)',nb)]; assert len(np)==len(nr); W('i',len(np))
        for a,b in zip(np,nr): W('7f',*a,*b)
    print(s,one(net,'hash'),'item',one(I,'hash'),'glyph',one(G,'hash'),'recipe',one(R,'hash'),'meshes',info,'embedded',len(emb),sorted(look),'fits',fh,'solid',len(cc),src)
wav=sorted(glob.glob(RES+'Sheath Sounds/*.wav')); W('i',len(wav))
for f in wav:
    b=open(f,'rb').read(); a=12; data=None
    while a<len(b)-8:
        i,z=b[a:a+4],struct.unpack_from('<I',b,a+4)[0]
        if i==b'fmt ': fmt=struct.unpack_from('<HHIIHH',b,a+8)
        if i==b'data': data=b[a+8:a+8+z]
        a+=8+z+(z&1)
    assert fmt[0]==1 and fmt[5]==16; T(os.path.basename(f)[:-4]); W('ii',fmt[1],fmt[2]); B(data)
print('sounds',len(wav),fmt); z=gzip.compress(bytes(out),9,mtime=0); open('src/sheaths.bin','wb').write(z); print(len(out),len(z))
