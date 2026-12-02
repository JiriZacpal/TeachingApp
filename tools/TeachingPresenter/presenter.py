#!/usr/bin/env python3
"""TeachingPresenter: notebook -> HTML/PDF, local trusted-code presentation server."""
import argparse, html, json, os, re, secrets, shutil, subprocess, sys, tempfile, threading, webbrowser
from pathlib import Path
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from urllib.parse import urlparse
import mistune
from theme import CSS, FOOTER, JS, Renderer, source, output
from svg_diagrams import render_markdown

ESC=html.escape
LABELS={'trace':'Krokování kódu','title':'Seminář','section':'Kapitola','theory':'Teorie','example':'Ukázka','practice':'Procvičování • aktivita','exercise':'Bodované cvičení','summary':'Shrnutí','assignment':'Samostatný úkol','solution':'Řešení'}
LANG={'py':'python','python':'python','cs':'csharp','c#':'csharp','csharp':'csharp'}
FENCE=re.compile(r'^```([^\n]*)\n(.*?)^```[ \t]*$',re.M|re.S)
EXTRA='''
.slide .highlight pre .nf,.slide .highlight pre .fm{color:#FFD166!important;font-weight:600}
.slide .highlight pre .n{color:#f8fafc!important}
.slide .highlight pre{background:#202c39!important;color:#f8fafc!important}
[hidden]{display:none!important}.edit-code{width:100%;min-height:180px;background:#202c39;color:#fff;font:21px/1.3 Consolas,monospace;padding:12px;tab-size:4}.controls button:disabled{opacity:.5}.run-status{font-size:17px;color:#526373}.slide .answer{white-space:pre-wrap}
'''
# Existing navigation only; replace old click handling.
NAV=JS.split("document.addEventListener('click',async e=>")[0].replace("if(e.target.tagName==='BUTTON'", "if(['TEXTAREA','INPUT'].includes(e.target.tagName))return;if(e.target.tagName==='BUTTON'")
LIVE=r'''
const live=!!document.querySelector('meta[name="presenter-token"]');
const token=document.querySelector('meta[name="presenter-token"]')?.content;
for(const s of slides){if(!live){for(const b of s.querySelectorAll('[data-live]'))b.disabled=true;const x=s.querySelector('.run-status');if(x)x.textContent='Offline – živé spuštění: presenter.py serve';}}
document.addEventListener('click',async e=>{const b=e.target.closest('button[data-action]');if(!b)return;const s=b.closest('.slide'),o=s.querySelector('.output'),ed=s.querySelector('.edit-code');const act=b.dataset.action;
if(act==='copy'){const t=ed&&!ed.hidden?ed.value:[...s.querySelectorAll('.highlight pre')].map(p=>p.innerText).join('\n\n');try{await navigator.clipboard.writeText(t)}catch{const tbox=document.createElement('textarea');tbox.value=t;document.body.append(tbox);tbox.select();document.execCommand('copy');tbox.remove()}return}
if(act==='reveal'){o.hidden=!o.hidden;if(!o.hidden)o.textContent=o.dataset.expected;return}
if(act==='edit'){ed.hidden=!ed.hidden;if(!ed.hidden)ed.focus();return}
if(act==='reset'){ed.value=ed.defaultValue;return}
if(!live)return;b.disabled=true;o.hidden=false;o.textContent='Probíhá…';try{const payload={action:act,id:b.dataset.id};if(act==='run'&&ed&&!ed.hidden)payload.code=ed.value;const r=await fetch('/api/action',{method:'POST',headers:{'Content-Type':'application/json','X-Presenter-Token':token},body:JSON.stringify(payload)});const d=await r.json();o.textContent=d.output||'(bez výstupu)'}catch(err){o.textContent='Chyba spojení: '+err}finally{b.disabled=false}});
'''

def read_nb(path):return json.loads(path.read_text(encoding='utf-8-sig'))
def info(c):return c.get('metadata',{}).get('teacherapp',{})
def kind(c):return c.get('metadata',{}).get('slideshow',{}).get('slide_type','slide')
def md_text(c):
    s=source(c)
    # Legacy IS chapter wrapper: the slide metadata already supplies the layout.
    # Keep raw HTML escaping enabled for all other Markdown content.
    if info(c).get('type') == 'section':
        wrapper = re.fullmatch(r'\s*<div\s+class=["\']kapitola["\']\s*>(.*?)</div>\s*', s, re.S)
        if wrapper:
            s = wrapper.group(1).strip()
    for name,formats in c.get('attachments',{}).items():
        for mime,data in formats.items():
            if mime.startswith('image/') and mime!='image/svg+xml':s=s.replace('attachment:'+name,'data:'+mime+';base64,'+''.join(data));break
    return s

def groups(nb):
    result=[]
    for c in nb['cells']:
        if kind(c)=='skip' or info(c).get('type') in ('study','pdf_only','teacher_notes'):continue
        if kind(c)=='notes':
            if result:result[-1].append(c)
            continue
        if kind(c) in ('slide','subslide') or not result:result.append([c])
        else:result[-1].append(c)
    return result

def safe_path(root,rel):
    p=(root/rel).resolve()
    if not p.is_relative_to(root.resolve()):raise ValueError('Cesta mimo adresář lekce')
    return p

def find_target(root,name,project=False):
    if not isinstance(name,str):return None
    direct=safe_path(root,name)
    if direct.is_file():return direct
    folder=safe_path(root,'priklady/'+name)
    if folder.is_dir():
        candidates=sorted(folder.glob('*.csproj' if project else '*.cs'))
        if candidates:return candidates[0]
    for ext in ('.cs','.py'):
        p=safe_path(root,'priklady/kratke/'+name+ext)
        if p.is_file():return p
    return None

def blocks(group,default):
    result=[]
    for c in group:
        if c['cell_type']=='code':result.append((LANG.get(info(c).get('language',default),default),source(c)))
        elif c['cell_type']=='markdown':
            result.extend((LANG[m.group(1).strip().lower()],m.group(2).rstrip()) for m in FENCE.finditer(source(c)) if m.group(1).strip().lower() in LANG)
    return result


def trace_panel(code, config):
    from pygments import highlight
    from pygments.lexers import PythonLexer
    from pygments.formatters import HtmlFormatter
    rows=code.splitlines()
    steps=config.get('steps',[])
    if not steps or any(not isinstance(x.get('line'),int) or not 1<=x['line']<=len(rows) for x in steps):
        raise ValueError('Trace: neplatné kroky nebo čísla řádků')
    rendered=[]
    for i,line in enumerate(rows,1):
        token=highlight(line,PythonLexer(),HtmlFormatter(nowrap=True)).rstrip('\n')
        rendered.append(f'<div class="trace-line" data-line="{i}"><span class="trace-num">{i}</span><code>{token or " "}</code></div>')
    return '<div class="trace-widget" data-steps="'+ESC(json.dumps(steps,ensure_ascii=False),quote=True)+'"><div class="trace-grid"><div class="trace-code highlight">'+''.join(rendered)+'</div><div class="trace-memory"></div></div><div class="trace-caption" aria-live="polite"></div><pre class="trace-output" hidden></pre><div class="trace-controls"><button data-trace="prev">Předchozí krok</button><button data-trace="next">Další krok</button><button data-trace="reset">Od začátku</button><span class="trace-counter"></span></div><small>'+ESC(config.get('note',''))+'</small></div>'

TRACE_CSS = """
.slide.trace{--bg:#edf4f9;--accent:#006090;padding-top:25px}.slide.trace h2{margin-bottom:10px;padding-bottom:8px;font-size:38px}.slide.trace .tag{margin-bottom:8px}.slide.trace li{font-size:21px;margin:3px 0}.slide.trace ul{margin:8px 0}.trace-grid{display:grid;grid-template-columns:1.55fr 1fr;gap:14px;align-items:start}.trace-code{background:#202c39;color:#f8fafc;border-radius:6px;padding:8px;font:18px/1.5 Consolas,monospace;overflow:auto}.trace-line{white-space:pre;display:flex;min-height:27px;border-left:4px solid transparent}.trace-line.active{background:#43556a;border-left-color:#ffd166}.trace-num{color:#aabed0;display:inline-block;width:28px;text-align:right;margin-right:10px;flex-shrink:0}.trace-code .k{color:#7dd3fc!important}.trace-code .nf,.trace-code .fm{color:#ffd166!important}.trace-code .nb{color:#a7f3d0!important}.trace-code .n,.trace-code .p{color:#f8fafc!important}.trace-code .o{color:#f9a8d4!important}.trace-code .mi{color:#d8b4fe!important}.trace-code .s,.trace-code .s2{color:#fde68a!important}.trace-memory svg{width:100%;height:265px;background:white;border-radius:6px}.trace-caption{font-size:23px;margin:10px 0;min-height:32px}.slide .trace-output{font:18px/1.2 Consolas,monospace;padding:6px 12px;margin:5px 0;background:#202c39;color:#a7f3d0}.trace-controls{display:flex;gap:10px;align-items:center;margin:8px 0}.trace-controls button{font:20px Calibri,Arial;padding:7px 12px;border:1px solid #006090;border-radius:5px;background:white;color:#006090;cursor:pointer}.trace-controls button:disabled{opacity:.45}.trace-widget small{font-size:15px;color:#526373}
"""
TRACE_JS = r"""
for(const w of document.querySelectorAll('.trace-widget')){
 const steps=JSON.parse(w.dataset.steps);let pos=0;
 function render(){const s=steps[pos];w.querySelectorAll('.trace-line').forEach(l=>l.classList.toggle('active',Number(l.dataset.line)===s.line));w.querySelector('.trace-caption').textContent=s.caption;w.querySelector('.trace-counter').textContent=`Krok ${pos+1} / ${steps.length}`;const out=w.querySelector('.trace-output');out.textContent=s.output||'';out.hidden=!s.output;w.querySelector('[data-trace=prev]').disabled=pos===0;w.querySelector('[data-trace=next]').disabled=pos===steps.length-1;
 const ns='http://www.w3.org/2000/svg',svg=document.createElementNS(ns,'svg');svg.setAttribute('viewBox','0 0 440 270');function el(tag,attrs={},txt){const e=document.createElementNS(ns,tag);for(const [k,v] of Object.entries(attrs))e.setAttribute(k,v);if(txt!==undefined)e.textContent=txt;svg.append(e);return e}function label(x,y,t,size=17,fill='#20303b'){el('text',{x,y,'font-size':size,fill,'font-family':'Arial'},t)}
 const g=Object.entries(s.globals||{}),l=Object.entries(s.locals||{});const vals=[...new Set([...g,...l].map(p=>p[1]))];if(s.returned&&!vals.includes(s.returned))vals.push(s.returned);const yy=new Map(vals.map((v,j)=>[v,45+j*43]));
 label(12,21,'Globální rámec',16);label(285,21,'Objekty / hodnoty',15);el('rect',{x:8,y:28,width:165,height:76,rx:5,fill:'#e5eff5',stroke:'#9fb9ca'});if(s.locals!==null&&s.locals!==undefined){label(12,126,'Lokální rámec funkce',16);el('rect',{x:8,y:133,width:165,height:105,rx:5,fill:'#f1e8f8',stroke:'#b99bcd'})}else label(12,132,'Lokální rámec není aktivní',14,'#637788');
 function ref(pair,y){label(20,y+5,pair[0]);const target=yy.get(pair[1]);el('path',{d:`M 70 ${y} C 180 ${y}, 220 ${target}, 303 ${target}`,fill:'none',stroke:'#527eaf','stroke-width':1.8});el('path',{d:`M 296 ${target-4} L 304 ${target} L 296 ${target+4}`,fill:'none',stroke:'#527eaf','stroke-width':1.8})}g.forEach((p,j)=>ref(p,49+j*28));l.forEach((p,j)=>ref(p,153+j*29));vals.forEach(v=>{const y=yy.get(v);el('rect',{x:305,y:y-15,width:104,height:30,rx:5,fill:'#416598'});label(325,y+6,v,18,'white')});if(s.returned)label(12,257,'Návratová hodnota: '+s.returned,15);w.querySelector('.trace-memory').replaceChildren(svg);
 }w.addEventListener('click',e=>{const b=e.target.closest('[data-trace]');if(!b)return;const a=b.dataset.trace;pos=a==='reset'?0:Math.max(0,Math.min(steps.length-1,pos+(a==='next'?1:-1)));render()});render();
}
"""

DIAGRAM_CSS = """
.slide svg .fragment {visibility:hidden;opacity:0}
.slide svg .fragment.shown {visibility:visible;opacity:1;animation:diagram-reveal .3s ease-out}
@keyframes diagram-reveal {from{opacity:0}to{opacity:1}}
.slide svg {max-width:100%}
.slide:has(svg[aria-label]) li {font-size:23px;margin:5px 0}
@media print {.slide svg .fragment {visibility:visible!important;opacity:1!important;animation:none!important}}
"""

def build(path,student=False,evaluate=False,editable=False):
    nb=read_nb(path);meta=nb.get('metadata',{}).get('presentation',{}); default=LANG.get(nb.get('metadata',{}).get('language_info',{}).get('name','python'),'python');root=path.parent.resolve();md=mistune.create_markdown(renderer=Renderer(escape=True),plugins=['table']);sections=[]; registry={}
    for i,g in enumerate(groups(nb),1):
        m=info(g[0]);typ=m.get('type','theory');typ=typ if typ in LABELS else 'theory'
        if student and typ=='solution':continue
        notes='' if student else '\n'.join(filter(None,[text for c in g for text in (info(c).get('speaker_notes',''),source(c) if kind(c)=='notes' else '')]))
        visible=[c for c in g if kind(c)!='notes']
        def render_cell(c):
            body=render_markdown(md,md_text(c),animated=not student) if c['cell_type']=='markdown' else Renderer().block_code(source(c),LANG.get(info(c).get('language',default),default))
            return '<div class="fragment">'+body+'</div>' if kind(c)=='fragment' else body
        content=''.join(render_cell(c) for c in visible)
        bs=blocks(visible,default); actions=[]; expected=None;editor=''; key=f's{i}'; run=m.get('run'); entry=None
        if typ=='trace':
            if not bs:raise ValueError('Trace: chybí kód')
            content=md(FENCE.sub('',md_text(g[0])))+trace_panel(bs[0][1],m.get('trace',{}))
            sections.append(f'<section class="slide trace" data-duration="0" data-notes="{ESC(notes,quote=True)}"><div class="tag">{LABELS[typ]}</div>{content}</section>')
            continue
        if bs and typ not in ('assignment','exercise'):
            langs={b[0] for b in bs}
            if len(langs)==1:
                lang=bs[0][0];code='\n\n'.join(b[1] for b in bs)
                target=find_target(root,run,True) if isinstance(run,str) else None
                if target and target.suffix=='.csproj':entry={'type':'project','path':str(target)}
                else:
                    if target and target.suffix in ('.cs','.py'):code=target.read_text(encoding='utf-8-sig');lang='csharp' if target.suffix=='.cs' else 'python'
                    # C# fragments are not necessarily standalone: explicit run metadata required.
                    if lang=='python' or run:entry={'type':lang,'code':code}
                if entry and not student:
                    registry[key]=entry;actions.append(f'<button data-live data-action="run" data-id="{key}">Spustit {"projekt" if entry["type"]=="project" else lang}</button>')
                    if editable and entry['type']!='project':
                        editor=f'<textarea class="edit-code" hidden spellcheck="false">{ESC(code)}</textarea>';actions.extend(['<button data-live data-action="edit">Upravit kód</button>','<button data-live data-action="reset">Obnovit kód</button>'])
                if typ=='practice' and not student:
                    cs=[c for c in visible if c['cell_type']=='code'];expected='\n'.join(output(c,evaluate) for c in cs) if cs else None
                    if expected is not None:actions.append('<button data-action="reveal">Odhalit výstup</button>')
        if bs:actions.append('<button data-action="copy">Kopírovat kód</button>')
        if not student:
            for j,link in enumerate(m.get('links',[])):
                try:
                    name,line=link if isinstance(link,list) else (link['path'],link.get('line',1));p=find_target(root,name)
                    if p:
                        k=f'{key}-link{j}';registry[k]={'type':'vscode','path':str(p),'line':max(1,int(line))};actions.append(f'<button data-live data-action="open" data-id="{k}">VS Code · {ESC(p.name)}:{int(line)}</button>')
                except (ValueError,TypeError,KeyError):continue
        if actions:content+=editor+'<div class="controls">'+''.join(actions)+'</div><span class="run-status"></span><pre class="output" hidden data-expected="'+ESC(expected or '',quote=True)+'"></pre>'
        sections.append(f'<section class="slide {typ}" data-duration="{ESC(str(m.get("duration",0)),quote=True)}" data-notes="{ESC(notes,quote=True)}"><div class="tag">{LABELS[typ]}</div>{content}</section>')
    footer=FOOTER.replace('Jiří Zacpal · Přírodovědecká fakulta UP',ESC(meta.get('footer',''))).replace('KMI/ZPP2 – Základy programování pro IT 2',ESC(meta.get('header','')))
    if not sections:raise ValueError('Notebook nemá snímky')
    page='<!doctype html><html lang="cs"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>'+ESC(meta.get('title',path.stem))+'</title><style>'+CSS+EXTRA+TRACE_CSS+DIAGRAM_CSS+'</style></head><body><main id="stage">'+''.join(sections)+footer+'</main><script>'+NAV+LIVE+TRACE_JS+'</script></body></html>'
    return page,registry,len(sections)

def pdf(path,dest,teacher=False):
    from weasyprint import HTML
    from pygments.formatters import HtmlFormatter
    nb=read_nb(path);meta=nb.get('metadata',{}).get('presentation',{});md=mistune.create_markdown(renderer=Renderer(escape=True),plugins=['table']);parts=[];default=nb.get('metadata',{}).get('language_info',{}).get('name','python')
    for c in nb['cells']:
        t=info(c).get('type','theory')
        if t in ('teacher_notes',) or kind(c)=='notes' or (not teacher and t=='solution'):continue
        if kind(c)=='skip' and t not in ('study','pdf_only'):continue
        body=render_markdown(md,md_text(c),animated=False) if c['cell_type']=='markdown' else Renderer().block_code(source(c),LANG.get(info(c).get('language',default),'python'))
        if t=='trace':
            body+='<h3>Průběh vykonávání</h3><ol>'+''.join('<li>'+ESC(x['caption'])+'</li>' for x in info(c).get('trace',{}).get('steps',[]))+'</ol>'
        parts.append('<section class="'+ESC(t,quote=True)+'">'+body+'</section>')
        if teacher and info(c).get('speaker_notes'):parts.append('<aside>'+ESC(info(c)['speaker_notes'])+'</aside>')
    style='''@page{size:A4;margin:19mm 18mm 20mm;@bottom-right{content:counter(page) " / " counter(pages);font-size:9pt;color:#536879}}body{font-family:DejaVu Sans,sans-serif;font-size:10pt;line-height:1.45;color:#20303b}h1,h2,h3{color:#006090;break-after:avoid}h1{font-size:23pt}h2{font-size:15pt;border-bottom:1px solid #b9d1df;padding-bottom:4pt;margin-top:16pt}h3{font-size:12pt}img{max-width:100%;max-height:70mm}pre{font:9pt/1.4 DejaVu Sans Mono,monospace;background:#f0f3f5;padding:8pt;white-space:pre-wrap;overflow-wrap:anywhere;break-inside:avoid}code{font-family:DejaVu Sans Mono,monospace}table{width:100%;border-collapse:collapse;font-size:9pt}td,th{border:1px solid #bacbd5;padding:5pt}th{background:#e5eff5}tr{break-inside:avoid}.practice,.exercise,.assignment{border-left:3pt solid #79439a;padding-left:9pt}.exercise{border-color:#93540d}.assignment{border-color:#006090}aside{background:#fff5e3;padding:6pt}'''+HtmlFormatter(style='default').get_style_defs('.highlight')
    dest.parent.mkdir(parents=True,exist_ok=True);HTML(string='<!doctype html><html lang="cs"><meta charset="utf-8"><style>'+style+'</style><body>'+''.join(parts)+'</body></html>',base_url=str(path.parent)).write_pdf(str(dest))

def execute(entry,code=None):
    t=entry['type']
    if t=='vscode':
        exe=shutil.which('code') or shutil.which('code.cmd')
        if not exe:return 'Příkaz code není na PATH.'
        args=[exe,'--reuse-window','--goto',f'{entry["path"]}:{entry["line"]}']
        # Windows .cmd wrapper; path/line are locally registered, never supplied by browser.
        if os.name=='nt' and exe.lower().endswith('.cmd'):args=[os.environ.get('COMSPEC','cmd.exe'),'/d','/c',subprocess.list2cmdline(args)]
        subprocess.Popen(args);return 'Požadavek na otevření VS Code odeslán.'
    with tempfile.TemporaryDirectory(prefix='teaching-') as tmp:
        if t=='project':args=['dotnet','run','--project',entry['path']];cwd=str(Path(entry['path']).parent);timeout=90
        elif t=='python':
            p=Path(tmp)/'demo.py';p.write_text(code if code is not None else entry['code'],encoding='utf-8');args=[sys.executable,'-I','-u',str(p)];cwd=tmp;timeout=8
        elif t=='csharp':
            p=Path(tmp)/'demo.cs';p.write_text(code if code is not None else entry['code'],encoding='utf-8');args=['dotnet','run','--file',str(p)];cwd=tmp;timeout=60
        else:raise ValueError('Nepodporovaný typ')
        # Store output on disk, avoiding unbounded in-memory capture.
        with tempfile.TemporaryFile() as f:
            p=subprocess.Popen(args,cwd=cwd,stdout=f,stderr=subprocess.STDOUT,stdin=subprocess.DEVNULL)
            try:p.wait(timeout=timeout)
            except subprocess.TimeoutExpired:p.kill();p.wait();return 'Časový limit překročen.'
            f.seek(0);out=f.read(64000).decode('utf-8',errors='replace')
            if f.read(1):out+='\n… výstup zkrácen'
            return out or f'(bez výstupu; návratový kód {p.returncode})'

def serve(path,port,editable,evaluate,no_browser):
    page,registry,count=build(path,evaluate=evaluate,editable=editable);token=secrets.token_urlsafe(32);page=page.replace('</head>',f'<meta name="presenter-token" content="{token}"></head>');gate=threading.Lock()
    class Handler(BaseHTTPRequestHandler):
        def reply(self,status,data,mime):
            self.send_response(status);self.send_header('Content-Type',mime);self.send_header('Content-Length',str(len(data)));self.send_header('Cache-Control','no-store');self.send_header('X-Content-Type-Options','nosniff');self.send_header('Referrer-Policy','no-referrer');self.send_header('X-Frame-Options','DENY');self.end_headers();self.wfile.write(data)
        def validhost(self):return self.headers.get('Host')==f'127.0.0.1:{self.server.server_port}'
        def do_GET(self):
            if self.validhost() and self.path.split('?')[0]=='/':self.reply(200,page.encode(),'text/html; charset=utf-8')
            else:self.reply(404,b'Not found','text/plain')
        def do_POST(self):
            origin=f'http://127.0.0.1:{self.server.server_port}'
            if not self.validhost() or self.path!='/api/action' or self.headers.get('Origin')!=origin or not secrets.compare_digest(self.headers.get('X-Presenter-Token',''),token):self.reply(403,b'Forbidden','text/plain');return
            try:
                length=int(self.headers.get('Content-Length','0'))
                if not 0<length<=100000:raise ValueError('Neplatná délka požadavku')
                d=json.loads(self.rfile.read(length));entry=registry[d['id']];act=d['action'];code=d.get('code')
                if act!=('open' if entry['type']=='vscode' else 'run'):raise ValueError('Neplatná akce')
                if code is not None and (not editable or entry['type'] not in ('python','csharp') or not isinstance(code,str)):raise ValueError('Editace není povolena')
                if not gate.acquire(blocking=False):raise ValueError('Jiná ukázka právě běží')
                try:result=execute(entry,code)
                finally:gate.release()
                status=200
            except Exception as e:result=str(e);status=400
            self.reply(status,json.dumps({'output':result},ensure_ascii=False).encode(),'application/json; charset=utf-8')
    with ThreadingHTTPServer(('127.0.0.1',port),Handler) as server:
        url=f'http://127.0.0.1:{server.server_port}/';print(json.dumps({'event':'ready','url':url,'slides':count},ensure_ascii=False),flush=True)
        if not no_browser:webbrowser.open(url)
        try:server.serve_forever()
        except KeyboardInterrupt:pass

def main():
    ap=argparse.ArgumentParser(description=__doc__);sub=ap.add_subparsers(dest='command',required=True)
    for name in ('html','pdf','export','serve'):
        p=sub.add_parser(name);p.add_argument('notebook',type=Path)
        if name=='serve':p.add_argument('--port',type=int,default=0);p.add_argument('--no-browser',action='store_true');p.add_argument('--allow-edit',action='store_true')
        else:p.add_argument('--output',type=Path);p.add_argument('--teacher',action='store_true')
        if name!='pdf':p.add_argument('--evaluate',action='store_true')
    a=ap.parse_args();path=a.notebook.resolve()
    if a.command=='serve':serve(path,a.port,a.allow_edit,a.evaluate,a.no_browser);return
    out=a.output or path.parent/'export'
    # --output is a directory consistently across commands.
    out.mkdir(parents=True,exist_ok=True);files=[]
    if a.command in ('html','export'):
        page,_,count=build(path,student=not a.teacher,evaluate=a.evaluate);dest=out/(path.stem+'.html');dest.write_text(page,encoding='utf-8');files.append(str(dest))
    if a.command in ('pdf','export'):
        dest=out/(path.stem+'_studijni_text.pdf');pdf(path,dest,a.teacher);files.append(str(dest))
    print(json.dumps({'event':'exported','files':files},ensure_ascii=False),flush=True)
if __name__=='__main__':main()
