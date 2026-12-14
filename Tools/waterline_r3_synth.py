from pathlib import Path
import numpy as np
from scipy.signal import butter,sosfilt,fftconvolve
from scipy.io.wavfile import write
import csv
rng=np.random.default_rng(1114)
S=48000
Path("Audio").mkdir(exist_ok=True)
clips={}
def noise(n,lo,hi):
    y=sosfilt(butter(2,[lo,hi],fs=S,btype='bandpass',output='sos'),rng.normal(size=n+2000))[2000:]
    return y/y.std()
def make(name,d,db,notes,swells=[]):
    t=np.arange(round(d*S))/S
    y=t*0
    for start,f,g,tau,bend in notes:
        u=np.maximum(t-start,0)
        ph=2*np.pi*f*(u+bend*.016*np.expm1(-u/.016))
        y+=g*(1-np.exp(-u/.0015))*np.exp(-u/tau)*(np.sin(ph)+.11*np.sin(ph*1.93)*np.exp(-u/.008)+.055*noise(len(y),900,4700)*np.exp(-u/.008))
    for p,w,g,lo,hi in swells:
        y+=noise(len(t),lo,hi)*g*np.exp(-((t-p)/w)**2)
    ir=noise(12000,300,3600)*np.exp(-np.arange(12000)/2350)
    y+=.093*fftconvolve(y,ir/np.linalg.norm(ir))[:len(y)]
    y*=np.minimum(1,t/.002)*np.minimum(1,(d-t)/min(.045,d*.22))**2
    y*=10**(db/20)/abs(y).max()
    clips[name]=y
    write('Audio/wl_'+name+'.wav',S,np.rint(y*32767).astype('int16'))
for i,f in enumerate([685,615,745]):
    make('hover_'+str(i+1),.26,-15,[(0,f,1,.028,.36),(.049+i*.006,f*1.38,.38,.019,.27)],[(.037,.029,.018,550,2900)])
for i,f in enumerate([445,498]):
    make('pop_'+str(i+1),.36,-9,[(0,f,1,.037,.53),(.016,f*2,.41,.016,.34),(.053,1230,.22,.012,.23),(.09,712,.12,.021,.46)],[(.007,.006,.14,1100,6000),(.03,.023,.042,180,1500)])
make('release',.32,-21,[(0,932,.76,.017,.22),(.044,755,.5,.016,.26),(.095,1240,.23,.014,.27)])
make('slider',.13,-18,[(0,840,1,.014,.24)])
make('open',.63,-12,[(.014,532,.55,.044,.32),(.078,345,.53,.052,.41),(.143,256,.31,.071,.47)],[(.16,.132,.115,135,795),(.07,.074,.025,850,2800)])
make('close',.51,-13,[(.025,373,.67,.036,.28),(.084,553,.47,.034,.39),(.13,854,.21,.024,.27)],[(.109,.095,.09,250,1250)])
notes=[(.02,365,.9,.053,.46),(.112,202,.57,.084,.54)]
for p in sorted(rng.uniform(.1,1.42,31)):
    notes.append((p,rng.uniform(230,1120),rng.uniform(.045,.28)*(1-p/1.65),rng.uniform(.014,.052),rng.uniform(.18,.6)))
make('dive',1.85,-7,notes,[(.18,.14,.105,340,2500),(.35,.24,.19,130,870),(.63,.395,.21,65,337),(1.05,.35,.074,74,205)])
mix=np.zeros(S*11)
with open("Cues.csv","w",encoding="utf-8-sig") as h:
    w=csv.writer(h);w.writerow(['Preview_sec','Clip','Duration_ms','Peak_dBFS','RMS_dBFS'])
    for name,p in zip(clips,[.25,1,1.75,2.55,3.3,4.05,4.8,5.6,6.8,8.2]):
        y=clips[name];i=round(S*p);mix[i:i+len(y)]+=y
        w.writerow([p,'wl_'+name,round(len(y)*1000/S),round(20*np.log10(max(abs(y))),1),round(10*np.log10(np.mean(y*y)),1)])
write('Preview.wav',S,np.rint(mix*32767).astype('int16'))
