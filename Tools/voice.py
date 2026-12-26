# Makes the copies of Marnix's voice recordings that the game plays: without silence at both ends, without rumble, and all
# equally loud. The recordings themselves are only read. From the project folder:
#   python Tools/voice.py "Assets/Audio/VoiceActing/Marnix/..../Name.wav" "Assets/Audio/Voice/Name.wav" -20 [from] [to]
# -20 is the loudness (dB), and from/to are seconds in the recording. Without a second file it only measures.
import sys,os,wave,array,math,struct
def load(p):
    b=open(p,'rb').read(); i=12; fmt=None;data=None
    while i+8<=len(b):
        t=b[i:i+4]; n=struct.unpack('<I',b[i+4:i+8])[0]
        if t==b'fmt ': fmt=struct.unpack('<HHIIHH',b[i+8:i+24])
        if t==b'data': data=b[i+8:i+8+n]; 
        i+=8+n+(n&1)
    k,ch,sr,_,_,bits=fmt
    if bits==16: a=[v/32768 for v in array.array('h',data[:len(data)//2*2])]
    elif bits==24: a=[int.from_bytes(data[j:j+3],'little',signed=True)/8388608 for j in range(0,len(data)-2,3)]
    else: a=list(array.array('f',data[:len(data)//4*4])) if k in(3,65534) else [v/2**31 for v in array.array('i',data[:len(data)//4*4])]
    return [sum(a[j:j+ch])/ch for j in range(0,len(a)-ch+1,ch)] if ch>1 else a,sr,ch,bits
db=lambda v:20*math.log10(max(v,1e-6))

def make(src,dst,loud,a0=None,a1=None):
    a,sr,_,_=load(src)
    if a0 is not None: a=a[int(a0*sr):int(a1*sr)]
    # rumble below 75 Hz
    k=math.exp(-2*math.pi*75/sr); y=[];p=q=0
    for v in a: q=k*(q+v-p); p=v; y.append(q)
    a=y; w=sr//100; e=[math.sqrt(sum(v*v for v in a[i:i+w])/w) for i in range(0,len(a)-w,w)]
    th=max(e)*.012; on=[i for i,v in enumerate(e) if v>th]
    a=a[max(0,on[0]*w-w*2):min(len(a),(on[-1]+1)*w+w*4)]
    e=[math.sqrt(sum(v*v for v in a[i:i+w])/w) for i in range(0,len(a)-w,w)]; hi=[v for v in e if v>max(e)*.1]
    g=10**(loud/20)/math.sqrt(sum(v*v for v in hi)/len(hi))
    out=[]
    n=len(a); fi=int(.008*sr); fo=int(.045*sr)
    for i,v in enumerate(a):
        v*=g
        if abs(v)>.7: v=math.copysign(.7+.25*math.tanh((abs(v)-.7)/.25),v)
        out.append(v*min(1,i/fi,(n-1-i)/fo))
    o=wave.open(dst,'wb'); o.setnchannels(1); o.setsampwidth(2); o.setframerate(sr); o.writeframes(array.array('h',[int(32767*v) for v in out]).tobytes()); o.close()
    print(f"{os.path.basename(dst)}: {len(out)/sr:.2f}s peak {db(max(map(abs,out))):.1f}")

if __name__=='__main__':
    r=sys.argv[1:]
    if len(r)>1: make(r[0],r[1],float(r[2]),*(map(float,r[3:5])))
    else:
        a,sr,ch,bits=load(r[0]); print(f"{len(a)/sr:.2f}s {sr} Hz {ch} channel {bits} bit, peak {db(max(map(abs,a))):.1f} dB")
