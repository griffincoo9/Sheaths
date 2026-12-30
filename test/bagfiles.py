import json,re,os,shutil,sys
O="C:/Users/Griffin/Desktop/AssetRipper_export_20261216_042401/ExportedProject/Assets/"; P="project/Assets/"
o={g:p.replace('\\','/') for g,p in json.load(open('old.json')).items()}; inv={p:g for g,p in o.items()}
b='Resources/network prefabs/props/inventory/'
todo=[inv[b+'Bag.prefab'],inv[b+'Hebios Bag Medallion.prefab']]; new=set()
while todo:
    g=todo.pop()
    if g in new or g not in o or os.path.exists(P+o[g]): continue
    p=o[g]
    if p.endswith(('.cs','.dll')): continue
    new.add(g)
    # follow items and settings, but not other prefabs: only these two are needed
    if p.endswith(('.asset','.prefab','.mat')) and '/Mesh/' not in p and os.path.getsize(O+p)<5e6: todo+=[r for r in re.findall(r'guid: ([0-9a-f]{32})',open(O+p,encoding='utf-8',errors='ignore').read()) if r in o and not o[r].endswith('.prefab')]
s=sum(os.path.getsize(O+o[g]) for g in new if os.path.isfile(O+o[g])); print(len(new),'files',round(s/1e6,1),'MB')
if 'go' in sys.argv:
    assert s<2e8
    for g in new:
        d=P+o[g]; os.makedirs(os.path.dirname(d),exist_ok=True)
        for e in('','.meta'):
            if os.path.isfile(O+o[g]+e): shutil.copyfile(O+o[g]+e,d+e)
