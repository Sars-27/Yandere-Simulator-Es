import UnityPy,json,bisect,struct,re,sys,glob,os
# Uso: python mapear_escenas.py <carpeta_del_juego>  (necesita mt.json en la carpeta actual)
D=str(__import__('pathlib').Path(sys.argv[1])/'YandereSimulator_Data')+'/'
mt=json.load(open('mt.json'))
g=UnityPy.load(D+'globalgamemanagers.assets'); gf=list(g.files.values())[0]
names={}
for o in gf.objects.values():
    if o.type.name=='MonoScript':
        try: names[o.path_id]=o.read().m_ClassName
        except: pass
out=[]
archivos=sorted([f for f in os.listdir(D) if (f.startswith('level') or f.startswith('sharedassets') or f.startswith('resources')) and not f.endswith(('.resS','.resource'))])
for fn in archivos:
    b=open(D+fn,'rb').read()
    pos=[]
    for m in re.finditer(rb'[\x20-\x7e\xc2-\xf4]{8,}',b):
        s=m.start()
        if s<4: continue
        n=struct.unpack('<i',b[s-4:s])[0]
        if 0<n<8000 and s+n<=len(b):
            try: t=b[s:s+n].decode()
            except: continue
            if t in mt: pos.append((s,t))
    if not pos: continue
    try:
        env=UnityPy.load(D+fn); sf=list(env.files.values())[0]
    except Exception as e: print(fn,'err',e); continue
    objs=sorted([(o.byte_start,o.byte_size,o) for o in sf.objects.values() if o.type.name=='MonoBehaviour'],key=lambda x:x[0])
    st=[x[0] for x in objs]; cache={}
    ext=[e.path for e in sf.externals]
    for s,t in pos:
        i=bisect.bisect_right(st,s)-1; n=None
        if i>=0 and objs[i][0]<=s<objs[i][0]+objs[i][1]:
            o=objs[i][2]
            if o.path_id not in cache:
                try:
                    r=o.reader; r.Position=o.byte_start; r.read_int(); r.read_long(); r.read_boolean(); r.align_stream()
                    fid=r.read_int(); pid=r.read_long()
                    if fid==0: nn=sf.files[pid].read().m_ClassName
                    elif ext[fid-1].endswith('globalgamemanagers.assets'): nn=names.get(pid,'?')
                    else: nn='?'
                except Exception: nn='?'
                cache[o.path_id]=nn
            n=cache[o.path_id]
        out.append((fn,s,t,n))
    print(fn,len(pos),file=sys.stderr)
json.dump(out,open('mapa_todo.json','w'))
