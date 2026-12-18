import wave, struct, math, os, sys, json
root = sys.argv[1]
out = {}
for fn in sorted(os.listdir(root)):
    if not fn.lower().endswith('.wav'): continue
    p = os.path.join(root, fn)
    with wave.open(p, 'rb') as w:
        ch=w.getnchannels(); sw=w.getsampwidth(); fr=w.getframerate(); n=w.getnframes()
        raw=w.readframes(n)
    fmt={1:'B',2:'h',4:'i'}[sw]
    vals=struct.unpack('<'+fmt*n*ch, raw)
    peak=0; sumsq=0.0; zc=0; prev=0; nonzero=0
    for i,v in enumerate(vals):
        x=v/(2**(8*sw-1))
        if abs(x)>peak: peak=abs(x)
        sumsq+=x*x
        if i%ch==0:
            if (x>=0)!=(prev>=0): zc+=1
            prev=x
    rms=math.sqrt(sumsq/len(vals))
    # rough envelope per 0.25s
    step=fr*ch//4
    env=[]
    for s in range(0,len(vals),step):
        seg=vals[s:s+step]
        e=math.sqrt(sum((v/(2**(8*sw-1)))**2 for v in seg)/max(1,len(seg)))
        env.append(round(e,3))
    out[fn]={'ch':ch,'rate':fr,'bits':sw*8,'dur':round(n/fr,3),'peak':round(peak,3),'rms':round(rms,4),'zcr_hz':round(zc/(n/fr),1),'env4hz':env}
print(json.dumps(out, ensure_ascii=False, indent=1))
