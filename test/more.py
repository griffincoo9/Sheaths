import json,re,os,shutil
O="C:/Users/Griffin/Desktop/AssetRipper_export_20261216_042401/ExportedProject/Assets/"; P="project/Assets/"
o={g:p.replace('\\','/') for g,p in json.load(open('old.json')).items()}; have=set(json.load(open('closure.json'))); inv={p:g for g,p in o.items()}
names=['Soft Fabric Medium Roll','Soft Fabric Medium Strips','Hard Metal Small Bits','Hard Plate Metal Medium Square','Woodcut Wedge']
todo=[g for p,g in inv.items() if any(p.endswith('/'+n+e) for n in names for e in('.asset','.prefab')) and p.startswith('Resources/')]
new=set()
while todo:
    g=todo.pop()
    if g in new or g in have or g not in o: continue
    p=o[g]
    if p.endswith(('.cs','.dll')): continue
    new.add(g)
    if p.endswith(('.asset','.prefab','.mat')) and os.path.getsize(O+p)<5e6: todo+=re.findall(r'guid: ([0-9a-f]{32})',open(O+p,encoding='utf-8',errors='ignore').read())
new.add(inv['Resources/pages/collections/Generic Crafting Collection.asset'])  # the book alone; the pages it lists stay out
s=sum(os.path.getsize(O+o[g]) for g in new if os.path.isfile(O+o[g])); print(len(new),'files',round(s/1e6,1),'MB')
assert s<4e8
for g in new:
    d=P+o[g]; os.makedirs(os.path.dirname(d),exist_ok=True)
    for e in('','.meta'):
        if os.path.isfile(O+o[g]+e): shutil.copyfile(O+o[g]+e,d+e)
json.dump(sorted(new),open('more.json','w'))
