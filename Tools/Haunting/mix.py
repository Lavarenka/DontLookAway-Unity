"""Create the Haunting sound bank from five CC0 source clips and synthesized layers."""
import numpy as np, wave, sys
from pathlib import Path
from numpy import sin,cos,exp,pi
rng=np.random.default_rng(718)
src=Path(sys.argv[1])
out=Path('Assets/Haunting/Audio')
out.mkdir(exist_ok=True,parents=True)
sr=32000
def clock(sec): return np.arange(round(sr*sec))/sr
def unit(x):return x/(np.mean(x*x)**.5+1e-9)
def band(x,low,high):
    f=np.fft.rfftfreq(len(x),1/sr)
    w=1/np.sqrt((1+(low/(f+.001))**6)*(1+(f/high)**6))
    return unit(np.fft.irfft(np.fft.rfft(x)*w,n=len(x)))
def wind(t,low,high):return band(rng.normal(size=len(t)),low,high)
def sample(k,t,rate=1,start=0):
    with wave.open(str(src/(k+'.wav')),'rb') as w:
        assert w.getsampwidth()==2 and w.getnchannels()==1
        x=np.frombuffer(w.readframes(w.getnframes()),'<i2').astype(float)
        return unit(np.interp((t*rate+start)*w.getframerate(),np.arange(len(x)),x,left=0,right=0))
def env(t,a,b):return np.clip(t/a,0,1)*np.clip((t[-1]-t)/b,0,1)
def wet(x,amount=.33):
    t=clock(.8)
    h=wind(t,130,4800)*exp(-t*9.9)*(t>.021)
    h=h/np.linalg.norm(h)*amount
    h[0]=1
    for d,v in [(12,.22),(23,-.13),(34,.15),(51,-.071),(66,.09)]:
        h[round(sr*d/1000)]+=v
    n=len(x)+len(h)
    return np.fft.irfft(np.fft.rfft(x,n)*np.fft.rfft(h,n),n)
def save(k,x,loop=False):
    if not loop:
        x=wet(x) if x.ndim==1 else x
        t=np.arange(len(x))/sr
        x=x*env(t,.003,.19).reshape((len(t),)+(1,)*(x.ndim-1))
    else:
        n=sr*2
        a=np.linspace(0,pi/2,n,endpoint=False).reshape((n,)+(1,)*(x.ndim-1))
        x[:n]=x[:n]*sin(a)+x[-n:]*cos(a)
        x=x[:-n]
    x=np.tanh(unit(x)*.265)*.88
    with wave.open(str(out/(k+'.wav')),'wb') as w:
        w.setparams((1 if x.ndim==1 else 2,2,sr,0,'NONE','NONE'))
        w.writeframes((x*32767).astype('<i2').tobytes())
def place(x,z,d):
    j=int(d*sr);x[j:j+len(z)]+=z[:len(x)-j]
# Slow detuning, distant pipe resonance, wind behind the walls.
t=clock(34)
low=wind(t,34,91)*.42+sin(2*pi*48.4*t+.49*sin(1.8*t))*.45+sin(2*pi*48.56*t)*.33
def side(s):
    return low+wind(t,85,267)*.17+wind(t,300,1900)*.044+(.41+.24*cos(.51*t+s))*(
      .19*sin(2*pi*145.4*t+sin(1.4*t+s))+.14*sin(2*pi*152*t+sin(2.23*t)*1.72+s)+.07*wind(t,510,585))
save('Walls',np.column_stack((side(0),side(1.1))),True)
t=clock(21)
y=wind(t,310,3200)*(.62+.14*sin(t*1.26)+.08*cos(t*3.27))+.84*wind(t,83,384)
for _ in range(1330):
    z=clock(.076); f=rng.uniform(520,3830)
    place(y,(sin(2*pi*f*z*(1+z*1.75))+.31*rng.normal(size=len(z)))*exp(-z*rng.uniform(49,211))*rng.exponential(1.66),rng.uniform(0,20.9))
save('Window',y,True)
t=clock(9.5)
save('Snow',.54*wind(t,630,4900)*(.8+.27*sin(2*pi*50*t))+sin(2*pi*99.7*t)+.34*sin(2*pi*149.55*t)+.32*wind(t,60,180),True)
t=clock(3.35)
save('Strain',band(sample('creak',t,.81),109,1890)*env(t,.17,.67)+wind(t,52,131)*.26*env(t,.51,1.8))
t=clock(2.18)
save('Under',band(sample('breath_dark_2',t,.73,1.38),88,2420)*env(t,.24,.49))
t=clock(2.57)
x=band(sample('breath_dark',t,1,6.4),142,5800)*env(t,.17,.51)
def ear(right):
    a=wet(x)
    b=np.roll(wet(x,.14),18)/3
    return np.column_stack((b,a) if right else (a,b))
save('Nape',ear(True))
t=clock(1.7)
y=wind(t,240,1480)*env(t,.4,1.28)*.18
for i in range(4):
    z=clock(1.12); a=z*(1+.09*sin(z*18))
    nail=wind(z,830,4800)*.35+wind(z,286,438)*.79+.29*sin(2*pi*(342+i*23)*a)
    place(y,nail*env(z,.012,.62)*(.33+abs(sin(a*23+i))**7),.06*i)
save('Claws',y*env(t,.015,.34))
for i in range(3):
    t=clock(.72)
    body=sin(2*pi*((69+8*i)*t-0.52*exp(-51*t)))*exp(-12*t)+wind(t,66,240)*exp(-21*t)
    fine=wind(t,390,3400)*exp(-93*t)
    wood=sample('creak',t,1+i*.12,.08+i*.47)*env(t,.03,.56)
    save('Palm'+str(i),body+.75*fine+.15*wood+.17*wind(t,200,560)*exp(-8*t))
    save('Step'+str(i),.8*body+np.roll(.22*fine,2510)+.19*wood+.46*wind(t,155,870)*exp(-11*t))
t=clock(1.95)
save('Drop',(.82*sin(2*pi*(42*t-.86*exp(-46*t)))+wind(t,38,102))*exp(-3*t)+.48*wind(t,232,3220)*exp(-20*t))
t=clock(2.7)
y=sample('scream',t,.89,.048)+.52*sample('scream',t,.606,.16)+.43*sample('far_scream',t,1.25,.03)
y=band(y,100,3800)*env(t,.019,1.47)+.39*wind(t,70,278)*exp(-3*t)
save('Mouth',np.column_stack([wet(y,.41),wet(y*.94+.12*np.roll(y,32),.46)]))
t=clock(5)
save('After',band(sample('far_scream',t,.68),168,700)*env(t,.68,2.83)+.61*wind(t,38,91)*env(t,.7,3.9))
print('bank',len(list(out.glob('*.wav'))))
