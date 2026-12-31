# Usage: python3 -I build.py <Epitaph.exe>. Assembles addons_menu.asm and writes ../AddOnsMenu/Code.cs.
import struct,subprocess,sys
from os.path import dirname,abspath,join
here=dirname(abspath(__file__)); d=open(sys.argv[1],'rb').read()
run=lambda *a:subprocess.check_call(a,cwd=here)
run('nasm','-f','bin','addons_menu.asm','-o','/tmp/am.bin')
menu=open('/tmp/am.bin','rb').read(); assert len(menu)<=4096
rd=lambda a,n:d[a-0x140001000+0x400:][:n]                     # all addresses are in the code section, client 0.1.825a
BASE=0x1406C2EA0
# What the blocks rely on. None of these overlaps a place that the other addons change.
M=[('list',0x1406C317D,43),('label',0x1406B7CF9,20),('confirm',0x1406C3450,63),('confirm end',0x1406C34D2,31),('help',0x1406E6D14,12),('help text',0x1406E6CA1,18),
   ('buttons',0x1406B9118,34),('window',0x1406F9A40,46),('sound',0x1406B79E0,77),('text',0x140716570,182),('alloc',0x140C30D30,16),('list room',0x1414D7B90,16),
   ('row',0x1407DE920,48),('title',0x1407DC0C0,96),('finish',0x140761680,48),('screen',0x14062C350,48),('draw',0x1407FAAE0,48)]
P={'Menu':[('list',0,0x1406C3188),('label',1,0x1406B7CF9),('help',2,0x1406E6D18),('confirm',3,0x1406C346B),('buttons',4,0x1406B9121),('window',5,0x1406F9A40)]}
hx=lambda x:', '.join(f'0x{c:02X}' for c in x)
rows=lambda x,p,n=24:(',\n'+p).join(hx(x[i:i+n]) for i in range(0,len(x),n))
def part(name,what,b,sites): return '''    /// <summary>%s. Starts with the offsets of its parts and of the table of game addresses.</summary>
    public static readonly byte[] %s =
    [
        %s
    ];

    /// <summary>What the game's code must look like for it, by distance from the function that lists a menu's entries.</summary>
    public static readonly (long At, byte[] Code)[] %sExpected =
    [
%s
    ];
'''%(what,name,rows(b,' '*8),name,'\n'.join(f'        // {k}\n        ({"-" if a<BASE else ""}0x{abs(a-BASE):X},\n        [\n            {rows(rd(a,n)," "*12)}\n        ]),' for k,a,n in sites))
open(join(here,'../AddOnsMenu/Code.cs'),'w').write('namespace AddOnsMenu;\n\n// Written by dev/build.py from dev/addons_menu.asm. Do not edit.\ninternal static class Code\n{\n'
    +part('Menu','The AddOns entry and its page',menu,M)+'}\n')
print(len(menu),struct.unpack('<7I',menu[:28]))
