'use strict';
// All coordinates are from the stored input and the HOLE log. No new search is run.
const el = id => document.getElementById(id);
const send = msg => window.chrome.webview.postMessage(msg);
const xyz = p => ({x:p[0],y:p[1],z:p[2]});
const text = (zh,en) => english ? en : zh;
const colors = ['#ffbb54','#56d6bd','#7fbaff','#e9a2ec','#e8db73','#f09382'];
const pressed = (id,v) => el(id).setAttribute('aria-pressed',String(v));
let viewer, protein, pore, sticks, data, generation = 0, english = false;
let index = -1, residues = [], near = [], active = -1, follow = false, pinned = false;
let atomOnly = false, standard = [], detailProtein = false, showProtein = true, showPore = true, showNames = true, lo, hi, geometry, frame = 0;
let projected = [], pointer, chosenKey, home, focused, queue = -1;

function canvas(id) {
    const c = el(id), w = c.clientWidth, h = c.clientHeight, d = devicePixelRatio;
    if (c.width !== Math.round(w*d)) c.width = Math.round(w*d);
    if (c.height !== Math.round(h*d)) c.height = Math.round(h*d);
    const ctx = c.getContext('2d');
    ctx.setTransform(d,0,0,d,0,0);
    ctx.clearRect(0,0,w,h);
    ctx.lineCap = 'round';
    ctx.textAlign = 'left';
    return {ctx,w,h};
}
function point(c,x,y,r,fill,border,lw = 1.6) {
    c.beginPath(); c.arc(x,y,r,0,2*Math.PI);
    if (fill) { c.fillStyle = fill; c.fill(); }
    if (border) { c.lineWidth = lw; c.strokeStyle = border; c.stroke(); }
}
function line(c,x,y,X,Y,stroke,lw = 1) {
    c.beginPath(); c.moveTo(x,y); c.lineTo(X,Y);
    c.strokeStyle = stroke; c.lineWidth = lw; c.stroke();
}
function bindResidues(pdb, atoms) {
    const grouped = new Map();
    const lines = pdb.trimEnd().split('\n');
    if (lines.length !== atoms.length) throw Error(text('结构原子数不一致','Atom count mismatch'));
    // Compare the parsed coordinates before using model indices to highlight residues.
    lines.forEach((s,i) => {
        let a = atoms[i], ch = s[21], name = s.slice(17,20).trim(), no = s.slice(22,27).trim();
        if (a.x !== +s.slice(30,38) || a.y !== +s.slice(38,46) || a.z !== +s.slice(46,54))
            throw Error(text('原子顺序不一致','Atom order mismatch'));
        const key = s.slice(17,27);
        if (!grouped.has(key)) grouped.set(key,{key,atoms:[],standard:[],name:(data.chains[ch] || '–')+' · '+name+' '+no});
        grouped.get(key).atoms.push(a);
        if (s.startsWith('ATOM')) grouped.get(key).standard.push(a);
    });
    return Array.from(grouped.values());
}
function closest(p) {
    const best = [];
    for (const r of atomOnly ? standard : residues) {
        let atom, min = Infinity;
        for (const a of r.atoms) {
            const d = (a.x-p[0])**2 + (a.y-p[1])**2 + (a.z-p[2])**2;
            if (d < min) { min = d; atom = a; }
        }
        if (best.length === 6 && min >= best[5].d) continue;
        let pos = best.length;
        while (pos && min < best[pos-1].d) --pos;
        best.splice(pos,0,{r,atom,d:min});
        if (best.length > 6) best.pop();
    }
    return best;
}
function poreColor(r) {
    const ramp = [[255,152,75],[66,218,188],[81,156,245]];
    const f = 2 * (r-lo) / (hi-lo || 1), k = f > 1 ? 1 : 0;
    return ramp[k].reduce((acc,n,i) => acc*256 + Math.round(n + (ramp[k+1][i]-n)*(f-k)),0);
}
function initScene() {
    if (!viewer) {
        viewer = $3Dmol.createViewer(el('model'),{backgroundColor:'#0b1b39',antialias:true,disableFog:true});
        viewer.setViewChangeCallback(overlaySoon);
        el('model').querySelector('canvas').addEventListener('webglcontextlost',() =>
            send('error:'+generation+':WebGL context lost'));
    }
    viewer.clear();
    viewer.resize();
    protein = viewer.addModel(data.pdb,'pdb',{keepH:true,altLoc:'*'});
    const atoms = protein.selectedAtoms({});
    residues = bindResidues(data.pdb,atoms);
    standard = residues.filter(r=>r.standard.length).map(r=>({...r,atoms:r.standard}));
    el('atoms').disabled = !standard.length || !residues.some(r=>r.atoms.length!==r.standard.length);
    atomOnly = false;
    pressed('atoms',false);
    protein.setStyle({},{cartoon:{color:'#a3bfd0',opacity:0.68}});
    protein.setStyle({hetflag:true},{stick:{radius:0.12,color:'#86a9b5',opacity:0.55}});
    if (!atoms.some(a=>a.atom === 'CA' || a.atom === 'P'))
        protein.setStyle({},{line:{color:'#98bdce'},sphere:{radius:0.15,color:'#98bdce'}});
    pore = viewer.addModel();
    const balls = [], stride = Math.max(1,Math.ceil(data.points.length/1600));
    data.points.forEach((p,i) => {
        if (p[4] <= 0 || (i%stride && i !== data.min)) return;
        displayPoints.push(p);
        balls.push({...xyz(p),serial:i,elem:'C',style:{sphere:{color:poreColor(p[4]),radius:p[4],opacity:0.79}}});
    });
    pore.addAtoms(balls);
    viewer.render();
    // Rotate the end-to-end direction into the screen plane, then fit the entire structure.
    const first = data.points[0], last = data.points[data.points.length-1];
    const x = last[0]-first[0], y = last[1]-first[1], z = last[2]-first[2];
    const tilt = Math.atan2(z,Math.hypot(x,y)), turn = Math.atan2(x,y);
    const q = [-Math.sin(tilt/2)*Math.cos(turn/2),Math.sin(tilt/2)*Math.sin(turn/2),
               Math.sin(turn/2)*Math.cos(tilt/2),Math.cos(turn/2)*Math.cos(tilt/2)];
    viewer.zoomTo();
    viewer.setView([...viewer.getView().slice(0,4),...q]);
    // zoomTo covers centres only. Include the radii of the end spheres.
    const v = viewer.getView();
    const extent = a=>Math.hypot(a.x+v[0],a.y+v[1],a.z+v[2]);
    const r = balls.reduce((m,a)=>Math.max(m,extent(a)),atoms.reduce((m,a)=>Math.max(m,extent(a)),5));
    const bound = balls.reduce((m,a)=>Math.max(m,extent(a)+a.style.sphere.radius),r);
    viewer.zoom(.90*r/bound);
    home = viewer.getView();
    refreshProtein();
    updatePore();
}
function highlight(force) {
    const key = JSON.stringify([active,...near.map(n=>n.r.key)]);
    if (!force && key === chosenKey) return;
    chosenKey = key;
    if (sticks) viewer.removeModel(sticks);
    sticks = viewer.addModel();
    const atoms = [];
    near.forEach((n,i) => {
        const dim = active >= 0 && active !== i;
        const color = dim ? '#7b97a6' : colors[i];
        for (const a of n.r.atoms) {
            const style = {stick:{radius:dim ? .105 : i === active ? .24 : .17,color}};
            if (!a.bonds.length || i === active) style.sphere = {radius:.27,color};
            atoms.push({...a,style});
        }
    });
    sticks.addAtoms(atoms);
    viewer.render();
}
function recenter(reset) {
    if (!follow) { if (reset) viewer.setView(home); return; }
    if (reset) {
        const old = viewer.getView();
        viewer.zoomTo({model:sticks});
        viewer.zoom(0.93);
        focused = viewer.getView();
        focused.splice(4,4,...old.slice(4));
    } else focused = viewer.getView();
    const p = data.points[index];
    viewer.setView([-p[0],-p[1],-p[2],...focused.slice(3)]);
}
function setFocus(value) {
    if (!data) return;
    follow = value;
    refreshProtein();
    updatePore();
    pressed('focus',value);
    recenter(true);
    overlaySoon();
}
function overlaySoon() {
    if (!frame) frame = requestAnimationFrame(drawOverlay);
}
function drawOverlay() {
    frame = 0;
    const {ctx:c,w,h} = canvas('overlay');
    if (!data || !viewer || index < 0 || !near.length) return;
    projected = viewer.modelToScreen(data.points.map(xyz));
    const pos = projected[index];
    c.beginPath();
    for (const p of projected) c.lineTo(p.x,p.y);
    c.strokeStyle = '#d4ffffcd'; c.lineWidth = 1.35; c.stroke();
    const anchors = viewer.modelToScreen(near.map(n=>n.atom));
    // Separate labels into two lanes, with lines ending on the nearest atoms.
    if (active >= 0) {
        const a = anchors[active];
        c.setLineDash([4,3]);
        line(c,a.x,a.y,pos.x,pos.y,'#ffe6b6',2);
        c.setLineDash([]);
    }
    const display = !showNames ? [] : active >= 0 ? [active] : near.map((n,i)=>i);
    const sorted = display.sort((a,b) => anchors[a].x-anchors[b].x);
    const middle = Math.ceil(sorted.length/2);
    for (const left of [true,false]) {
        const ids = (left ? sorted.slice(0,middle) : sorted.slice(middle)).sort((a,b)=>anchors[a].y-anchors[b].y);
        const step = Math.min(49, (h-116)/Math.max(1,ids.length-1));
        const top = Math.max(61,Math.min(h-61-step*(ids.length-1),pos.y-(ids.length-1)*step/2));
        ids.forEach((id,j) => {
            const a = anchors[id], color = colors[id], label = near[id].r.name;
            if (a.x < 0 || a.x > w || a.y < 0 || a.y > h) return;
            const y = top+step*j;
            c.font = '600 13px "Segoe UI","Microsoft YaHei UI"';
            const width = Math.min(w*.25,c.measureText(label).width+20);
            const gap = Math.max(20,Math.min(w*(follow ? .31 : .21),w*.47-width));
            const x = left ? Math.max(12,Math.min(pos.x-gap-width,w-12-width)) :
                             Math.min(w-width-12,Math.max(pos.x+gap,12));
            const edge = left ? x+width : x;
            line(c,a.x,a.y,edge,y,'#0b1b39b0',3);
            line(c,a.x,a.y,edge,y,color,1.1);
            point(c,a.x,a.y,3,color,'#163140',1);
            c.beginPath(); c.roundRect(x,y-12,width,24,4);
            c.fillStyle = '#0b1b39ed'; c.fill();
            c.strokeStyle = color; c.lineWidth = 1; c.stroke();
            c.textAlign = 'center'; c.fillStyle = color;
            c.fillText(label,x+width/2,y+4.5,width-12);
        });
    }
    point(c,pos.x,pos.y,10,null,'#172c33e0',5);
    point(c,pos.x,pos.y,10,null,'#fff4bc',2.5);
    point(c,pos.x,pos.y,4,'#ff9b34','#172c33',1);
}
function ticks(min,max,count) {
    const raw = Math.max(1e-8,(max-min)/count);
    const base = Math.pow(10,Math.floor(Math.log10(raw)));
    const step = [1,2,2.5,5,10].find(k=>k*base >= raw)*base;
    const values = [];
    for (let i=Math.ceil(min/step);i<=Math.floor(max/step);i++) values.push(+(step*i).toPrecision(9));
    return values;
}
function drawPlot() {
    const {ctx:c,w,h} = canvas('plot');
    if (!data || index < 0 || w < 100 || h < 50) return;
    const ps = data.points, left=50, end=w-22, top=22, base=h-39;
    let x0 = Infinity, x1 = -Infinity;
    for (const p of ps) { x0=Math.min(x0,p[3]); x1=Math.max(x1,p[3]); }
    if (x1 <= x0) { x0 -= 0.5; x1 += 0.5; }
    const y0 = Math.min(0,lo), y1 = Math.max(hi,y0+0.001);
    const fx = v=>left+(end-left)*(v-x0)/(x1-x0), fy=v=>base-(v-y0)*(base-top)/(y1-y0);
    geometry = {fx,fy,left,end,top,base};
    c.font = '12px "Segoe UI","Microsoft YaHei UI"';
    c.fillStyle = '#526789';
    c.fillText(text('半径 (Å)','Radius (Å)'),3,13);
    c.textAlign='center'; c.fillText(text('通道坐标 (Å)','Channel position (Å)'),(left+end)/2,h-4);
    for (const v of ticks(x0,x1,(end-left)/68)) {
        line(c,fx(v),top,fx(v),base,'#edf3f4');
        c.fillText(v,fx(v),base+16);
    }
    c.textAlign='right';
    for (const v of ticks(y0,y1,Math.max(2,(base-top)/25))) {
        line(c,left,fy(v),end,fy(v),'#dce7f8');
        c.fillText(v,left-9,fy(v)+4);
    }
    line(c,left,top,left,base,'#a6bcc5'); line(c,left,base,end,base,'#a6bcc5');
    const curve = new Path2D();
    for (const p of ps) curve.lineTo(fx(p[3]),fy(p[4]));
    c.strokeStyle='#185edd'; c.lineWidth=2; c.lineJoin='round'; c.stroke(curve);
    curve.lineTo(fx(ps[ps.length-1][3]),base); curve.lineTo(fx(ps[0][3]),base); curve.closePath();
    const fill = c.createLinearGradient(0,top,0,base);
    fill.addColorStop(0,'#42bfba42'); fill.addColorStop(1,'#42bfba0a');
    c.fillStyle=fill; c.fill(curve);
    const min=ps[data.min], p=ps[index], x=fx(p[3]), y=fy(p[4]);
    c.setLineDash([4,3]); line(c,x,top,x,base,'#c16517',1.4); c.setLineDash([]);
    point(c,fx(min[3]),fy(min[4]),4.5,'#c15914','#fff');
    point(c,x,y,6,'#ffa041','#823d10',1.5);
    const label=p[4].toFixed(5)+' Å';
    c.font='600 12px "Segoe UI"';
    const width=c.measureText(label).width+18;
    const tx=Math.max(left,Math.min(end-width,x-width/2));
    const ty=y>top+28 ? y-33 : y+12;
    c.beginPath(); c.roundRect(tx,ty,width,21,4); c.fillStyle='#142a4f'; c.fill();
    c.textAlign='center'; c.fillStyle='#fff'; c.fillText(label,tx+width/2,ty+14.5);
}
function readout() {
    const p=data.points[index];
    el('radius').textContent = p[4].toFixed(5);
    el('flag').hidden = p[4] !== lo;
    el('position').textContent=p[3].toFixed(5)+' Å';
    el('position').title='XYZ ≈ '+p.slice(0,3).map(v=>v.toFixed(3)).join(', ')+' Å';
    el('counter').textContent='#'+(index+1)+' / '+data.points.length;
    el('kind').textContent=p[5] ? text('中点','Mid-point') : text('采样点','Sampled');
    el('minRadius').textContent=lo.toFixed(5)+' Å';
    el('prev').disabled = index===0;
    el('next').disabled = index===data.points.length-1;
    el('plot').setAttribute('aria-valuenow',index+1);
    el('plot').setAttribute('aria-valuetext',p[3]+' Å, '+p[4]+' Å');
    el('note').textContent = text('选中残基可突出显示。拖动旋转，滚轮缩放，单击中心线选点。','Select a residue to highlight it. Drag to rotate, scroll to zoom and click the centreline to pick a point.')+
        (data.skipped ? text(' 已忽略 '+data.skipped+' 个原子。',' Excluded '+data.skipped+' atoms.') : '');
}
function list() {
    el('list').replaceChildren(...near.map((n,i)=>{
        const b=document.createElement('button');
        b.style.setProperty('--c',colors[i]);
        b.setAttribute('aria-pressed',String(active===i));
        const atom = n.atom.atom.trim() + (n.atom.altLoc || '').trim();
        const d=Math.sqrt(n.d).toFixed(2)+' Å';
        b.title=n.r.name+'  '+atom+'  '+d;
        for (const [tag,value] of [['i',''],['strong',n.r.name],['em',atom],['b',d]]) {
            const s=document.createElement(tag);
            s.textContent=value;
            b.append(s);
        }
        b.onclick=()=>{
            active = i===active ? -1 : i;
            pin(true);
            Array.from(el('list').children).forEach((row,j)=>row.setAttribute('aria-pressed',String(j===active)));
            highlight(true); overlaySoon();
        };
        return b;
    }));
}
function pin(value) {
    pinned=value;
    pressed('pin',value);
    el('pin').textContent=value ? text('已固定','Pinned') : text('预览中','Preview');
    el('pin').title=value ? text('恢复移动预览','Resume hover preview') : text('固定选中点','Pin selected point');
}
function language(value) {
    english=value;
    document.documentElement.lang=value?'en':'zh';
    document.querySelectorAll('[data-t]').forEach(e=>e.textContent=e.dataset.t.split('|')[+value]);
    el('wire').parentElement.setAttribute('aria-label',text('孔道样式','Pore style'));
    el('focus').title=text('放大周围残基并跟随选点','Zoom to the nearby residues and follow selection');
    el('atoms').title=text('仅在近邻列表和高亮中排除 HETATM，孔径不变','Exclude HETATM from nearby residues and highlights only. The radius stays the same.');
    el('before').title=text('上一条成功结果 (Page Up)','Previous successful result (Page Up)');
    el('after').title=text('下一条成功结果 (Page Down)','Next successful result (Page Down)');
    el('fit').title=text('重置视角','Reset orientation and zoom');
    pin(pinned);
    if (data && index>=0) { readout(); drawPlot(); overlaySoon(); }
}
function select(i,force=false) {
    queue=-1;
    if (!data || i<0 || i>=data.points.length || (i===index && !force)) return;
    index=i;
    active=-1;
    near=closest(data.points[i]);
    highlight(force);
    recenter(false);
    readout(); list(); drawPlot(); overlaySoon();
    send('pick:'+generation+':'+index);
}
function fromChart(e) {
    if (!geometry || !data) return -1;
    const box=el('plot').getBoundingClientRect();
    const {fx,fy,left,end,base,top}=geometry, x=e.clientX-box.left, y=e.clientY-box.top;
    if (x<left-6 || x>end+6 || y<top-5 || y>base+6) return -1;
    let best=Infinity,dY=Infinity,num=-1;
    for (let i=0;i<data.points.length;i++) {
        const p=data.points[i], dx=Math.abs(fx(p[3])-x), dy=Math.abs(fy(p[4])-y);
        if (dx<best || (dx===best && dy<dY)) { best=dx; dY=dy; num=i; }
    }
    return num;
}
function soon(i) {
    if (i<0) return;
    if (queue===-1) requestAnimationFrame(()=>{ if (queue!==-1) select(queue); });
    queue=i;
}
el('plot').onpointermove=e=>{ if (!pinned || e.buttons===1) soon(fromChart(e)); };
el('plot').onpointerdown=e=>{
    const i=fromChart(e);
    if (i>=0 && e.button===0) { pin(true); select(i); }
};
el('model').addEventListener('pointerdown',e=>{ pointer=[e.clientX,e.clientY]; },true);
el('model').addEventListener('pointerup',e=>{
    if (!data || !pointer || e.button!==0 || Math.hypot(e.clientX-pointer[0],e.clientY-pointer[1])>4) return;
    pointer=null;
    let hit=-1, best=16;
    projected.forEach((p,i)=>{
        const d=Math.hypot(p.x-e.clientX,p.y-e.clientY);
        if (d<best) { best=d; hit=i; }
    });
    if (hit>=0) { pin(true); select(hit); }
},true);
el('atoms').onclick=()=>{
    atomOnly=!atomOnly;
    pressed('atoms',atomOnly);
    select(index,true);
};
el('pin').onclick=()=>pin(!pinned);
el('prev').onclick=()=>{ pin(true); select(index-1); };
el('next').onclick=()=>{ pin(true); select(index+1); };
el('before').onclick=()=>send('browse:'+generation+':-1');
el('after').onclick=()=>send('browse:'+generation+':1');
document.onkeydown=e=>{
    if (!data) return;
    if (e.key==='PageDown' || e.key==='PageUp') {
        e.preventDefault();
        el(e.key==='PageDown'?'after':'before').click();
        return;
    }
    if (e.key==='ArrowLeft' || e.key==='ArrowRight') {
        e.preventDefault(); pin(true); select(index+(e.key==='ArrowLeft'?-1:1));
    } else if (e.key==='Escape') pin(false);
};
el('minimum').onclick=()=>{ pin(true); select(data.min,true); setFocus(true); };
el('focus').onclick=()=>setFocus(!follow);
el('fit').onclick=()=>setFocus(false);
function refreshProtein() {
    const visible=follow ? detailProtein : showProtein;
    pressed('protein',visible);
    visible ? protein.show() : protein.hide();
}
el('protein').onclick=()=>{
    if (follow) detailProtein=!detailProtein;
    else showProtein=!showProtein;
    refreshProtein(); viewer.render();
};
el('labels').onclick=()=>{ showNames=!showNames; pressed('labels',showNames); overlaySoon(); };
// Build each density once per result. Changing styles does not move the camera.
let meshOn = true, displayPoints = [], meshes = new Map();
function gridAt(step) {
    if (!meshes.has(step)) {
        const vertices = poreMesh(displayPoints,data.points[data.min],step,poreColor);
        let model = null;
        if (vertices) {
            model = viewer.addModel();
            model.addAtoms(vertices);
        }
        meshes.set(step,model);
    }
    return meshes.get(step);
}
function updatePore() {
    const show = showPore && displayPoints.length>0;
    let wire = null, coarse = false;
    if (show && meshOn) {
        wire = gridAt(follow ? .69 : 1.62);
        if (!wire) {
            // Prefer a lighter mesh to reverting to spheres on very dense profiles.
            wire = gridAt(follow ? 1.62 : 3.24);
            coarse = !!wire;
        }
    }
    for (const model of meshes.values()) {
        if (model) model===wire ? model.show() : model.hide();
    }
    show && !wire ? pore.show() : pore.hide();
    pressed('pore',showPore);
    pressed('wire',show ? !!wire : meshOn);
    pressed('solid',show ? !wire : !meshOn);
    el('noSurface').hidden = !showPore || !!displayPoints.length;
    el('meshNote').hidden = !show || !meshOn || !!wire;
    el('coarseNote').hidden = !coarse;
    viewer.render();
}
function chooseStyle(wire) {
    if (!data) return;
    meshOn = wire;
    showPore = true;
    updatePore();
}
el('solid').onclick = ()=>chooseStyle(false);
el('wire').onclick = ()=>chooseStyle(true);
el('pore').onclick = ()=>{
    if (!data) return;
    showPore = !showPore;
    updatePore();
};
new ResizeObserver(()=>{
    if (viewer && data) { viewer.resize(); drawPlot(); overlaySoon(); }
}).observe(el('stage'));

function clear() {
    data=protein=pore=sticks=chosenKey=pointer=geometry=null;
    displayPoints=[];
    meshes.clear();
    el('noSurface').hidden=el('meshNote').hidden=el('coarseNote').hidden=true;
    residues=[]; standard=[]; near=[]; projected=[];
    index=queue=active=-1;
    follow=false; pressed('focus',false);
    el('list').replaceChildren();
    if (viewer) viewer.clear();
    canvas('plot'); canvas('overlay');
}
function report(ex) {
    send('error:'+generation+':'+String(ex.message||ex).replace(/:/g,' ').slice(0,250));
}
window.addEventListener('error',e=>report(e.error||e.message));
window.chrome.webview.addEventListener('message',({data:m})=>{
    try {
        if (Number.isInteger(m.slot)) {
            el('files').hidden=m.total<2 || m.slot<1;
            el('where').textContent=m.slot+' / '+m.total;
            el('before').disabled=m.slot<=1;
            el('after').disabled=m.slot>=m.total;
        }
        if (m.clear || m.scene) { clear(); generation=m.generation; }
        if (typeof m.english==='boolean') language(m.english);
        if (m.scene) {
            data=m.scene;
            el('name').textContent=data.name;
            el('name').title=data.name+(data.seed?'  ·  RASEED '+data.seed:'');
            el('format').textContent=data.format;
            el('plot').setAttribute('aria-valuemin',1);
            el('plot').setAttribute('aria-valuemax',data.points.length);
            lo=data.points[data.min][4]; hi=data.points.reduce((v,p)=>Math.max(v,p[4]),lo);
            el('key').title=lo.toFixed(3)+' → '+hi.toFixed(3)+' Å';
            pin(false);
            initScene();
            select(m.index,true);
        } else if (m.generation===generation && Number.isInteger(m.index)) soon(m.index);
    } catch(ex) { report(ex); }
});
send('ready');
