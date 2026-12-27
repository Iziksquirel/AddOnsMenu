# Usage: python3 -I build.py <Epitaph.exe>. Assembles addons_menu.asm and writes ../AddOnsMenu/Code.cs.
import struct,subprocess,sys
from os.path import dirname,abspath,join
here=dirname(abspath(__file__)); d=open(sys.argv[1],'rb').read()
run=lambda *a:subprocess.check_call(a,cwd=here)
run('nasm','-f','bin','addons_menu.asm','-o','/tmp/am.bin')
menu=open('/tmp/am.bin','rb').read(); assert len(menu)<=4096
rd=lambda a,n:d[a-0x140001000+0x400:][:n]                     # all addresses are in the code section, client 0.1.825a
BASE=0x1406AF8F0
# What the blocks rely on. None of these overlaps a place that the other addons change.
M=[('list',0x1406AFBCD,43),('label',0x1406A4769,20),('confirm',0x1406AFEA0,63),('confirm end',0x1406AFF22,31),('help',0x1406D27F4,12),('help text',0x1406D2781,18),
   ('buttons',0x1406A5B88,34),('window',0x1406E75F0,46),('sound',0x1406A4450,77),('text',0x140703D60,182),('alloc',0x140C0EBC0,16),('list room',0x1414B4F50,16),
   ('row',0x1407EC800,48),('title',0x1407E9FA0,96),('finish',0x14074EE70,48),('screen',0x1406127F0,48),('draw',0x1407F4C70,48)]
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
