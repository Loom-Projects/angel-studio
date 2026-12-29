"""Approved 48 kHz stereo PCM windows only. No microphone, no disk audio input."""
import math, array, sys, struct, cmath, io, wave, base64
from functools import lru_cache
from collections import deque
SR=48000
def db(power):
    return round(10*math.log10(power),2) if power>1e-15 else None

def weight(channel):
    # BS.1770 prefilter and RLB at 48 kHz.
    x=list(channel)
    for b0,b1,b2,a1,a2 in [(1.53512485958697,-2.69169618940638,1.19839281085285,-1.69065929318241,.73248077421585),
                            (1.,-2.,1.,-1.99004745483398,.99007225036621)]:
        z1=z2=0.
        for i,v in enumerate(x):
            out=b0*v+z1
            z1=b1*v-a1*out+z2
            z2=b2*v-a2*out
            x[i]=out
    return x

def loud(ch):
    powers=[]
    for x in map(weight,ch):
        for i in range(0,len(x)-4799,4800):
            j=i//4800
            if j>=len(powers): powers.append(0.)
            powers[j]+=sum(v*v for v in x[i:i+4800])/4800
    if len(powers)<4:return None
    gated=[sum(powers[i:i+4])/4 for i in range(len(powers)-3)]
    gated=[e for e in gated if e>10**((-70+.691)/10)]
    if not gated:return None
    threshold=sum(gated)/len(gated)/10
    final=[e for e in gated if e>=threshold]
    return round(10*math.log10(sum(final)/len(final))-.691,2)

@lru_cache(None)
def kernel(phase):
    out=[]
    for i in range(-7,9):
        x=i-phase/4
        out.append(math.sin(math.pi*x)/(math.pi*x)*(.5+.5*math.cos(math.pi*x/8)))
    return tuple(x/sum(out) for x in out)
def truepeak(channel):
    # 4x windowed sinc interpolator. Approximation, not a certification meter.
    p=max(map(abs,channel))
    if not p:return 0.
    v=[0.]*7+channel+[0.]*8
    for phase in range(1,4):
        c=kernel(phase)
        for i in range(len(channel)):
            s=abs(sum(map(float.__mul__,v[i:i+16],c)))
            if s>p:p=s
    return p

@lru_cache(None)
def roots(n):
    return [cmath.exp(-2j*math.pi*i/n) for i in range(n//2)]
def fft(x):
    if len(x)<2:return x
    ev,od=fft(x[::2]),fft(x[1::2])
    t=[a*b for a,b in zip(od,roots(len(x)))]
    return [a+b for a,b in zip(ev,t)]+[a-b for a,b in zip(ev,t)]
ranges=(20,60,140,300,800,2000,5000,10000,20000)
def bands(ch):
    size=4096
    n=len(ch[0])
    if n<size:return {}
    power=[0.]*8
    count=min(12,1+(n-size)//2048)
    hann=[.5-.5*math.cos(2*math.pi*i/(size-1)) for i in range(size)]
    for x in ch:
        for j in range(count):
            st=(n-size)*j//max(count-1,1)
            vals=fft([v*h for v,h in zip(x[st:st+size],hann)])
            for k in range(8):
                power[k]+=sum(abs(z)**2 for z in vals[math.ceil(ranges[k]*size/SR):math.ceil(ranges[k+1]*size/SR)])
    total=sum(power)
    return {f'{a}-{b}':round(100*v/total,2) for a,b,v in zip(ranges,ranges[1:],power)} if total else {}
def measure(audio):
    with wave.open(io.BytesIO(base64.b64decode(audio.data))) as w:
        if w.getparams()[:3]!=(2,2,SR) or not 0<w.getnframes()<=SR*4:raise ValueError('unsupported')
        data=array.array('h',w.readframes(w.getnframes()))
    if sys.byteorder!='little':data.byteswap()
    l,r=ch=[[v/32768. for v in data[i::2]] for i in range(2)]
    n=len(l)
    power=[sum(v*v for v in x) for x in ch]
    dot=sum(a*b for a,b in zip(l,r))
    mean=sum(power)/(2*n)
    peak=max(max(map(abs,x)) for x in ch)
    tp=max(truepeak(x) for x in ch)
    result=dict(duration_ms=round(n*1000/SR),rms_dbfs=db(mean),peak_dbfs=db(peak*peak),
                estimated_dbtp=db(tp*tp),window_lufs=loud(ch),crest_db=db(peak*peak/mean) if mean else None,
                correlation=round(dot/math.sqrt(power[0]*power[1]),4) if min(power)>0 else None,
                side_energy_pct=round(50*(1-2*dot/sum(power)),2) if mean else None,
                bands_energy_pct=bands(ch),dc_offset=[round(sum(x)/n,6) for x in ch])
    if mean and n>=4800:
        levels=[sum(v*v for x in ch for v in x[j:j+2400])/4800 for j in range(0,n-2399,2400)]
        result['transient_rises_ms']=[50*j for j in range(1,len(levels)) if levels[j]>max(4*levels[j-1],mean*.7)][:12]
    result['scope']='Approved PCM16 clip only. LUFS requires 400 ms. dBTP estimated, not a mastering compliance report.'
    return result
def compare(a,b):
    shared=[(round(min(v,b['bands_energy_pct'].get(k,0)),2),k) for k,v in a['bands_energy_pct'].items()]
    delta={k:round(b[k]-a[k],2) for k in ('rms_dbfs','window_lufs','estimated_dbtp','crest_db','correlation') if a.get(k)!=None and b.get(k)!=None}
    return dict(first=a,second=b,delta_second_minus_first=delta,overlap_percent=sum(v for v,k in shared),
                check_bands_hz=[k for v,k in sorted(shared,reverse=True) if v>=8][:3],
                interpretation='Overlap suggests bands to audition, not proof of masking. Compare aligned windows and matched gains.')
