"""Restricted, offline SVG diagrams for TeachingApp. No notebook code is executed."""
import base64
import re
import hashlib
import uuid
import xml.etree.ElementTree as ET

NS = 'http://www.w3.org/2000/svg'
ET.register_namespace('', NS)
SVG_BLOCK = re.compile(r'^<svg\b[^>]*>.*?</svg>[ \t]*$', re.M | re.S)
FENCED = re.compile(r'^ {0,3}(`{3,}|~{3,})[^\n]*\n.*?^ {0,3}\1[ \t]*$', re.M | re.S)
TAGS = {'svg','g','defs','marker','path','ellipse','circle','line','rect','polyline','polygon','text','tspan','title','desc'}
NUM = {'x','y','x1','y1','x2','y2','cx','cy','r','rx','ry','width','height','stroke-width','font-size','markerWidth','markerHeight','refX','refY','opacity','fill-opacity','stroke-opacity','viewBox','stroke-dasharray','points'}
ENUM = {'text-anchor':{'start','middle','end'},'dominant-baseline':{'central','middle','auto','hanging','alphabetic'},'orient':{'auto','auto-start-reverse'},'role':{'img'},'font-weight':{'normal','bold'},'stroke-linecap':{'butt','round','square'},'stroke-linejoin':{'miter','round','bevel'}}
ID = r'[A-Za-z_][A-Za-z0-9_.-]*'

def clean_svg(raw, animated=False):
    if len(raw)>1_000_000 or '<!' in raw or '<?' in raw:
        raise ValueError('Nepovolená konstrukce SVG.')
    root=ET.fromstring(raw)
    if root.tag != '{'+NS+'}svg': raise ValueError('SVG musí mít standardní jmenný prostor.')
    prefix='diagram-'+hashlib.sha256(raw.encode()).hexdigest()[:20]+'-'
    ids={}
    for node in root.iter():
        tag=node.tag.removeprefix('{'+NS+'}')
        if node.tag!='{'+NS+'}'+tag or tag not in TAGS: raise ValueError('Nepovolený SVG prvek: '+str(node.tag))
        ident=node.get('id')
        if ident is not None:
            if not re.fullmatch(ID,ident) or ident in ids: raise ValueError('Neplatné nebo duplicitní SVG ID.')
            ids[ident]=prefix+ident
    for node in root.iter():
        for k,v in list(node.attrib.items()):
            if k=='id': node.set(k,ids[v])
            elif k=='class' and v=='fragment':
                if not animated: del node.attrib[k]
            elif k=='style':
                # Only the legacy notebook's fixed diagram sizing, not arbitrary CSS.
                match=re.fullmatch(r'display:block;width:100%;height:(300|475)px;margin:0 auto;font-family:Calibri,Arial,sans-serif',v)
                if node is not root or not match: raise ValueError('Nepovolený SVG styl.')
            elif k in NUM and re.fullmatch(r'[0-9eE+.,\s-]+',v): pass
            elif k=='d' and re.fullmatch(r'[MmZzLlHhVvCcSsQqTtAa0-9eE+.,\s-]+',v): pass
            elif k in {'fill','stroke'} and re.fullmatch(r'#[0-9a-fA-F]{3,8}|none|white|black|currentColor',v): pass
            elif k in {'marker-start','marker-mid','marker-end'}:
                match=re.fullmatch(r'url\(#('+ID+r')\)',v)
                if not match or match[1] not in ids: raise ValueError('Nepovolený odkaz SVG.')
                node.set(k,'url(#'+ids[match[1]]+')')
            elif k in ENUM and v in ENUM[k]: pass
            elif k=='aria-label': pass
            else: raise ValueError('Nepovolený SVG atribut: '+k)
    # Static images need intrinsic dimensions in addition to the viewBox.
    if not animated:
        root.attrib.pop('style',None)
        vb=root.get('viewBox','').split()
        if len(vb)==4:
            root.set('width',vb[2]);root.set('height',vb[3])
    return ET.tostring(root,encoding='unicode')

def replace_diagrams(text, callback):
    # Do not interpret SVG examples inside fenced code blocks.
    out=[]; pos=0
    for match in FENCED.finditer(text):
        out.append(SVG_BLOCK.sub(lambda m:callback(m.group()),text[pos:match.start()]));out.append(match.group());pos=match.end()
    out.append(SVG_BLOCK.sub(lambda m:callback(m.group()),text[pos:]))
    return ''.join(out)

def render_markdown(md,text,animated=False):
    diagrams={}
    def placeholder(raw):
        key='TEACHINGDIAGRAM'+uuid.uuid4().hex
        diagrams[key]=clean_svg(raw,animated)
        return '\n\n'+key+'\n\n'
    result=md(replace_diagrams(text,placeholder))
    for key,svg in diagrams.items():
        if not animated:
            data=base64.b64encode(svg.encode()).decode()
            svg='<img alt="Schéma systému" src="data:image/svg+xml;base64,'+data+'">'
        result=result.replace('<p>'+key+'</p>',svg)
    return result

def static_notebook_cell(cell):
    """Use a standard notebook attachment, suitable for nbconvert and VS Code."""
    if cell.get('cell_type')!='markdown': return
    def attachment(raw):
        svg=clean_svg(raw,False)
        name='schema-'+hashlib.sha256(svg.encode()).hexdigest()[:20]+'.svg'
        cell.setdefault('attachments',{})[name]={'image/svg+xml':base64.b64encode(svg.encode()).decode()}
        return '\n\n![Schéma systému](attachment:'+name+')\n\n'
    cell['source']=replace_diagrams(cell['source'],attachment)
