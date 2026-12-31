# Runs the game's own code with the menu put in (Unicorn). Usage: python3 test_addons.py <Epitaph.exe> <folder>
# The folder holds checkouts of the plugins FlashMail (its dev/test_mail.py is the emulator used here) and NotificationSounds; all is run without them and in both orders.
import sys,struct,re,itertools
from os.path import dirname,abspath,join
h=dirname(abspath(__file__)); tools=sys.argv[2] if len(sys.argv)>2 else join(h,'../..')
sys.argv=[sys.argv[0],sys.argv[1],join(tools,'NotificationSounds')]; sys.path.insert(0,join(tools,'FlashMail/dev'))
import test_mail as t
from test_mail import *; h=dirname(abspath(__file__))
src=open(join(h,'../AddOnsMenu/Menu.cs')).read(); gen=open(join(h,'../AddOnsMenu/Code.cs')).read()
def part(name):
    g=gen[gen.index(f'byte[] {name} ='):]; b=bytearray(int(x,16) for x in re.findall(r'0x([0-9A-F]{2})\b',g[:g.index('];')]))
    T=[int(x,0) for x in re.findall(r'0x[0-9A-F]+|\b0\b',src[src.index(f'long[] {name}Table'):].split('];')[0].split('=')[1])]
    P=[(int(a),int(x,16)) for a,x in re.findall(r'\((\d), 0x([0-9A-F]+)\)',src[src.index(f'{name}Places ='):].split('];')[0])]
    e=gen[gen.index(f'{name}Expected ='):]; e=e[:e.index('\n    ];')]
    E=[(0x1406C2EA0+(-1 if m[1] else 1)*int(m[2],16),bytes(int(x,16) for x in re.findall(r'0x([0-9A-F]{2})\b',m[3]))) for m in re.finditer(r'\((-?)0x([0-9A-F]+),\s*\[(.*?)\]\)',e,re.S)]
    return b,T,P,E
A_=part('Menu'); assert (len(A_[1]),len(A_[2]),len(A_[3]))==(20,6,17)
AN=0x70000000                                                                       # our notes
WHERE={'F':(FM,NOTES,CAVE),'N':(NS,NNOTES,NCAVE),'A':(A_,AN,CAVE+0x50000)}
def emulator(mode):
    u=Uc(UC_ARCH_X86,UC_MODE_64); u.mem_map(0x140000000,0x4200000)
    for v,r,n in ((0x1000,0x400,0x1544000),(0x1545000,0x1544400,0x2b3ce00),(0x4082000,0x4081200,0x53400)): u.mem_write(0x140000000+v,d[r:r+n])
    for a in (NOTES,CAVE,HEAP,MENU,STK,OUT,AN): u.mem_map(a,0x100000)
    for m in mode:
        (b,T,P,E),notes,cave=WHERE[m]
        for a,x in E: assert bytes(u.mem_read(a,len(x)))==x,('changed by another addon',m,hex(a))
        b=bytearray(b); k=6 if m=='A' else len(P); off=struct.unpack('<%dI'%(k+1),b[:4*k+4])
        for i,a in enumerate(T): struct.pack_into('<Q',b,off[k]+8*i,a or notes)
        assert len(b)<=4096; u.mem_write(cave,bytes(b))
        for k,a in P:
            op=0xE8 if u.mem_read(a,1)[0]==0xE8 else 0xE9
            assert (a+(op==0xE8))//8==(a+4)//8
            u.mem_write(a,bytes([op])+struct.pack('<i',cave+off[k]-(a+5)))
    for a,v in ((0x141545990,0x140000100),(0x141545998,0x140000200),(0x1415451C8,0x140000400),(0x141545310,0x140000500),(0x141545360,0x140000500)): u.mem_write(a,struct.pack('<Q',v))
    who=[None]; u.hook_add(UC_HOOK_CODE,lambda *a:who[0].hook(*a),begin=0x140000000,end=0x1441fffff); return u,who
t.emulator=emulator
class H(G):
    def __init__(s,mode=None):
        G.__init__(s,t.MODE if mode is None else mode); s.w(MENU+0x51D6,0); s.u.mem_write(AN,bytes(0x20000)); s.titles=[]; s.items()
    def items(s,codes=(1,2,3,4,5,6,7,8,0x1a)):                                  # what the server lets the main menu have
        s.put(OUT+0x9100,b''.join(bytes([0,0,0,0,0,0,c,0]) for c in codes)); s.q(MENU+0x8f8,OUT+0x9100); s.q(MENU+0x900,len(codes))
    def hook(s,u,a,n,_):
        if a==0x1407DC0C0: s.titles.append(bytes(u.mem_read(s.reg('RDX'),s.reg('R8'))))
        G.hook(s,u,a,n,_)
    def go(s,start,stop,flags=None,**r):
        regs={x:0x2200+i for i,x in enumerate(('RAX','RBX','RCX','RDX','RSI','RDI','R8','R9','R10','R11','R12','R13','R14','R15'))}; regs.update(RSP=STK+0x30000,RBP=STK+0x40000); regs.update(r)
        for x,v in regs.items(): s.reg(x,v)
        s.stop=set(stop); s.at=None; s.u.emu_start(start,0,count=9000000); assert s.at in s.stop,hex(s.reg('RIP'))
        return {x:s.reg(x) for x in regs}
    def put(s,a,b): s.u.mem_write(a,b); return a
n=0
def eq(a,b):
    global n
    n+=1; assert a==b,(a,b)
def menu():
    clean=(); has='F' in t.MODE
    for st,party,req,busy,town,has_items in itertools.product((*range(0x13),0x62),(0,1,2),(0,1),(0,1),(0,1),(0,1,2)):
        r=[]
        for p in (tuple(x for x in t.MODE if x !='A'),t.MODE):
            g=H(p); has_items<2 and g.items(((),(1,2,6))[has_items]); g.b(MENU+0x5380,party); g.q(MENU+0xce8,req); g.b(MENU+0x51a4,busy); g.b(MENU+0x5207,town); g.w(MENU+0x51d6,st); r.append(g.list(st)); assert not g.live
        if st==0: i=r[0].find(b'\x1a'); i=len(r[0]) if i<0 else i; eq(r[1],r[0][:i]+b'\x45'+r[0][i:])
        else: eq(r[1],r[0])
    g=H(); l=g.list(0); print('  main menu:',g.names(l)); eq(g.names(l).count('AddOns'),1); at=l.index(0x45)
    for c in (*range(1,0x1b),*((0x40,0x41,0x44) if has else ())): eq(H().names(bytes([c])),H(clean if c<0x40 else tuple(x for x in t.MODE if x !='A')).names(bytes([c])))
    for code,st in (*((c,s) for c in range(1,0x1b) for s in (0,0x62)),(0x45,0)):
        r=[]
        for p in (clean,t.MODE):
            if code>=0x40 and p==clean: continue
            k=H(p); m=k.alloc(4); k.u.mem_write(m,bytes([1,code])); k.q(MENU+0x45D0+8*st,1)
            for i,v in enumerate((4,m,2)): k.q(STK+0x40000-0x28+8*i,v)
            k.mid(0x1406E6C6A,(0x1406E6D26,0x1406E6D50),R14=st,RSI=0x77,R12=0x66); x=k.reg('RDX')
            eq((k.q(STK+0x40000-0x50),k.q(STK+0x40000-0x48)),(0x77,0x66)); r.append((k.at,x and bytes(k.u.mem_read(x,k.q(STK+0x40000+8)))))
        if code<0x40: eq(r[0],r[1])
        else: eq(r[0],(0x1406E6D26,b'The options of your addons.'))
    g=H(); g.q(AN+0x50,5); g.q(MENU+0x45D0,at); g.call(0x1406C3430); eq((g.sounds,g.i(AN),g.q(AN+0x50),g.live),([0x12],1,0,{}))
    done=0
    for row,busy,st in itertools.product(range(12),(0,1),(0,9,0x62)):
        r=[]
        for p in (clean,t.MODE):
            g=H(p); g.w(MENU+0x51d6,st); g.b(MENU+0x5380,1); g.b(MENU+0x51a4,busy); own=g.list(st)
            clean_l=H(clean); clean_l.b(MENU+0x5380,1); clean_l.b(MENU+0x51a4,busy); cl=clean_l.list(st)
            if row>=len(cl): continue
            g=H(p); g.w(MENU+0x51d6,st); g.b(MENU+0x5380,1); g.b(MENU+0x51a4,busy); q=own.index(cl[row]); g.q(MENU+0x45d0+st*8,q)
            try: g.call(0x1406C3430,stop=(0x1406C52A0,))
            except (UcError,AssertionError,KeyError): r.append('beyond the test'); continue
            g.q(MENU+0x45d0+st*8,0); r.append((g.at,g.sounds,bytes(g.u.mem_read(MENU,0x6000)),g.i(AN)))
        if r: eq(r[0],r[1]); done+=r[0]!='beyond the test'
    print('  other entries confirmed as before:',done)
    def press(g,p,r=None):
        g.sounds=[]; g.mid(0x1406B910A,(0x1406B9128,),R12=p,R15=p if r is None else r,RSI=0x77,RBX=OUT+0x9000); eq((g.reg('RSI'),g.reg('RBX'),g.reg('RCX'),g.reg('R8')&0xffffffff),(0x77,OUT+0x9000,STK+0x40150,0x5151)); return g.reg('R12'),g.reg('R15')
    def H2(): g=H(); g.i(OUT+0x9010,0x5151); return g
    g=H2(); eq(press(g,0x4020),(0x4020,0x4020)); eq(g.i(AN+8),0)
    g.i(AN,1); g.i(AN+4,0x13); eq(press(g,0x20,0x4020),(0,0)); eq((g.sounds,g.i(AN+4),g.i(AN+8),g.i(AN+0x10)),([0x13],0,1,0x40200020)); eq(press(g,0),(0,0)); eq(g.i(AN+8),1)
    for i in range(20): press(g,i+1)
    eq(g.i(AN+0x10+16),0x00140014); eq(g.i(AN),1)
    for o,v,f in ((0x51ba,3,'w'),(0x51ba,1,'w'),(0x51d6,9,'w'),(0x51d6,0x62,'w'),(0x5384,3,'b'),(0x3408,V5,'q')): g=H2(); g.i(AN,1); g.q(AN+0x50,5); getattr(g,f)(MENU+o,v); eq(press(g,0x20),(0x20,0x20)); eq((g.i(AN),g.q(AN+0x50)),(0,0))
    L=[(67.0,80.0,0x20A0A0,'Streamer Mode'),(270.0,80.0,0x808080,'On'),(67.0,100.0,0x808050,'caf\u00e9 \u3042')]
    def page(g,y,rows):
        p,x=AN+0x18000,AN+0x19000; g.put(p,struct.pack('<IfI4xQI',len(L),y,rows,x,6)); g.put(x,b'AddOns'); x+=8
        for i,(a,b,c,z) in enumerate(L): z=z.encode(); g.put(p+48+24*i,struct.pack('<ffIIQ',a,b,c,len(z),x)); g.put(x,z); x+=len(z)
        g.q(AN+0x50,p)
    for y,rows in ((56.0,18),(176.0,3),(192.0,1)):
        g=H(); g.i(AN,1); page(g,y,rows); eq(g.call(0x1406F9A40,MENU,OUT,OUT+0x3000)&0xff,1); eq(g.live,{})
        eq(g.log[:-1],[('text',OUT,OUT+0x3000,0x80,a,b,z,c) for a,b,c,z in L]); w=g.log[-1]; eq(w[0],'window'); eq(g.titles,[b'AddOns'])
        for e in w[6]: eq(e[0][0x38:0x44],bytes(12))
    for like in (0,1):                                                                      # Custom HUD's look: the game draws nothing, and the plugin gets what it needs
        g=H(); g.i(AN,1); g.i(AN+0x58,like); g.i(MENU+0x5198,0x3fa00000); g.b(MENU+0x5379,1); page(g,56.0,18)
        for i in (1,2): eq(g.call(0x1406F9A40,MENU,OUT,OUT+0x3000)&0xff,1); eq((g.live,g.i(AN+0x5c),g.i(AN+0x60),g.i(AN+0x64)),({},i,0x3fa00000,1))
        eq(g.log==[],like==1)
    g=H(); g.i(AN,1); page(g,56.0,18); g.fail=True; eq(g.call(0x1406F9A40,MENU,OUT,OUT+0x3000)&0xff,1); eq([x[0] for x in g.log],['text']*3)
    for o,pg,op in ((0,1,2),(1,0,2),(1,1,3)):
        g=H(); page(g,56.0,18); g.i(AN,o); g.w(MENU+0x51ba,op)
        if not pg: g.q(AN+0x50,0)
        g.reg('RBP',5); r=g.go(0x1406F9A40,(0x1406F9A45,),RCX=MENU,RDX=OUT,R8=OUT+0x3000); eq((r['RCX'],r['RDX'],r['R8'],r['RSP'],g.q(r['RSP']+8),g.log),(MENU,OUT,OUT+0x3000,STK+0x30000-24,0x2200+13,[]))
for m in (('A',),('F','N','A'),('A','N','F')):
    t.MODE=m; n=0; menu(); print('+'.join(m),n,'checks passed',flush=True)
