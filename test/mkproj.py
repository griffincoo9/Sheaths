import json,shutil,os
O='C:/Users/Griffin/Desktop/AssetRipper_export_20261216_042401/ExportedProject/'; P='project/'
o=json.load(open('old.json')); c=json.load(open('closure.json')); n=0
def cp(rel):
    global n
    d=P+rel; os.makedirs(os.path.dirname(d),exist_ok=True)
    for e in ('','.meta'):
        if os.path.isfile(O+rel+e) and not os.path.exists(d+e): shutil.copyfile(O+rel+e,d+e); n+=1
for g in c: cp('Assets/'+o[g].replace('\\','/'))
for r,ds,fs in os.walk(O+'Assets/Plugins'):
    for f in fs:
        if not f.endswith('.meta'): cp(os.path.relpath(os.path.join(r,f),O).replace('\\','/'))
extra=[v.replace('\\','/') for v in o.values()]
for v in extra:
    w=v.lower()
    if w.startswith('resources/') and ('globalsettings' in w or w.startswith('resources/settings') or w.startswith('resources/tags/')): cp('Assets/'+v)
for f in os.listdir(O+'ProjectSettings'):
    if f.endswith('.asset') and f not in('PackageManagerSettings.asset','EditorBuildSettings.asset') or f=='ProjectVersion.txt': cp('ProjectSettings/'+f)
os.makedirs(P+'Packages',exist_ok=True); shutil.copyfile(O+'Packages/manifest.json',P+'Packages/manifest.json'); os.makedirs(P+'Assets/Editor',exist_ok=True); print(n,'files')
