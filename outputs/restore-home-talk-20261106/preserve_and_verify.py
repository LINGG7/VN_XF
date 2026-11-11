from pathlib import Path
import zipfile, xml.etree.ElementTree as E, json, re, hashlib, stat
from xml.sax.saxutils import escape

out=Path(__file__).parent
target=Path(r'E:\Unity Projects\VN_XF\Assets\Resources\VNovelizerRes\ExcelVNScripts\家中谈话（下） (1).xlsx')
source=target.with_name('家中谈话（下）.xlsx')
backup=out/(target.name+'.backup')
changes=json.loads((out/'canonical-changes.json').read_text(encoding='utf8'))
ns={'m':'http://schemas.openxmlformats.org/spreadsheetml/2006/main'}
sheetpart='xl/worksheets/sheet1.xml'

def cells(z,part):
    ss=[''.join(si.itertext()) for si in E.fromstring(z.read('xl/sharedStrings.xml'))] if 'xl/sharedStrings.xml' in z.namelist() else []
    result={}
    for c in E.fromstring(z.read(part)).findall('.//m:sheetData/m:row/m:c',ns):
        v=c.find('m:v',ns); value=v.text if v is not None else ''
        if c.get('t')=='s': value=ss[int(value)]
        elif c.get('t')=='inlineStr': value=''.join(c.find('m:is',ns).itertext())
        f=c.find('m:f',ns)
        if value or f is not None: result[c.get('r')]=(value,E.tostring(f) if f is not None else None)
    return result

with zipfile.ZipFile(backup) as old, zipfile.ZipFile(out/'authored.xlsx') as authored:
    oldcells=cells(old,sheetpart); newcells=cells(authored,sheetpart)
    for c in changes:
        assert oldcells.get(c['cell'],('',None))==(c['before'],None),c
        assert newcells[c['cell']]==(c['after'],None),c
    # Retain every original package part and all original formatting; use only
    # the 16 values authored and validated through the spreadsheet runtime.
    xml=old.read(sheetpart).decode('utf8')
    for change in changes:
        addr=change['cell']
        pattern=rf'<c\b(?=[^>]*\br="{addr}")[^>]*(?:/>|>.*?</c>)'
        matches=list(re.finditer(pattern,xml,re.S))
        assert len(matches)==1,(addr,len(matches))
        oldcell=matches[0].group()
        attrs=oldcell[2:oldcell.index('>')].rstrip('/')
        attrs=re.sub(r'\s+t="[^"]*"','',attrs)
        value=newcells[addr][0]
        replacement=f'<c{attrs} t="inlineStr"><is><t>{escape(value)}</t></is></c>'
        xml=xml[:matches[0].start()]+replacement+xml[matches[0].end():]
    final=out/target.name
    with zipfile.ZipFile(final,'w') as z:
        z.comment=old.comment
        for info in old.infolist():
            z.writestr(info,xml.encode('utf8') if info.filename==sheetpart else old.read(info.filename))

with zipfile.ZipFile(backup) as old,zipfile.ZipFile(final) as new:
    assert old.namelist()==new.namelist()
    assert [n for n in old.namelist() if old.read(n)!=new.read(n)]==[sheetpart]
    a,b=cells(old,sheetpart),cells(new,sheetpart)
    diff={k for k in set(a)|set(b) if a.get(k,('',None))!=b.get(k,('',None))}
    assert diff=={c['cell'] for c in changes},diff
    for c in changes: assert b[c['cell']]==(c['after'],None)
    assert sum(1 for k in b if re.fullmatch(r'A\d+',k))==94
    # All jump/loadScript commands and all newly added rows must be unchanged.
    for key in set(a)|set(b):
        if key.startswith('K'):
            nonvisual=lambda v:[s for s in v[0].split('&') if s and not re.match(r'^(bgfade|charfadein|charfadeout)\(',s)]
            assert nonvisual(a.get(key,('',None)))==nonvisual(b.get(key,('',None))),key

assert target.read_bytes()==backup.read_bytes(),'Target changed since backup'
assert source.read_bytes()==(out/(source.name+'.backup')).read_bytes(),'Original source changed'
for p in [target,*target.parents]:
    assert not p.is_symlink() and not (p.stat().st_file_attributes & stat.FILE_ATTRIBUTE_REPARSE_POINT),str(p)
data=final.read_bytes()
with target.open('r+b') as f:
    f.write(data)
    f.truncate()
assert target.read_bytes()==data
report={'changed_cells':len(changes),'portrait_fields':sum(c['cell'].startswith('D') for c in changes),'command_fields':sum(c['cell'].startswith('K') for c in changes),'nodes':93,'unchanged_other_zip_parts':True,'all_branch_commands_preserved':True,'source_unchanged':True,'target':str(target),'sha256':hashlib.sha256(data).hexdigest()}
(out/'verification.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf8')
print(json.dumps(report,ensure_ascii=False))
