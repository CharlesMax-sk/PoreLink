'use strict';
// Display only. Each model is added separately with its stored Cartesian coordinates.
// The same camera rotation is applied to every layer. No coordinates are registered.
const el = id => document.getElementById(id);
const send = value => window.chrome.webview.postMessage(value);
const t = (zh,en) => english ? en : zh;
const xyz = p => ({x:p[0],y:p[1],z:p[2]});
let viewer, english=false, generation=0, layers=[], home, current, frame=0, prior;
const state = {protein:true, pore:true, path:true};

function notify(error) {
    send('error:'+generation+':'+String(error.message || error).replace(/:/g,' ').slice(0,250));
}
function init() {
    if (viewer) return;
    viewer=$3Dmol.createViewer(el('model'),{backgroundColor:'#0b1b39',antialias:true,disableFog:true});
    viewer.setViewChangeCallback(schedule);
    el('model').querySelector('canvas').addEventListener('webglcontextlost',()=>notify('WebGL context lost'));
}
function model(layer) {
    const {scene:s,colour:color}=layer;
    const protein=viewer.addModel(s.pdb,'pdb',{keepH:true,altLoc:'*'});
    const atoms=protein.selectedAtoms({});
    const lines=s.pdb.trimEnd().split('\n');
    if (lines.length!==atoms.length || atoms.some((a,i)=>{
        const line=lines[i];
        return a.x!==+line.slice(30,38) || a.y!==+line.slice(38,46) || a.z!==+line.slice(46,54);
    })) throw Error('#'+layer.number+t(' 结构坐标不一致。',' Structure coordinate mismatch.'));
    // Lift the material against the navy backdrop to compensate for 3D shading.
    // Mesh lines, centrelines and swatches use the exact colour of the plotted line.
    const tint='#'+color.slice(1).match(/../g).map(c=>Math.round(parseInt(c,16)*.71+255*.29)
        .toString(16).padStart(2,'0')).join('');
    if (atoms.some(a=>a.atom==='CA' || a.atom==='P')) {
        protein.setStyle({},{cartoon:{color:tint,opacity:.8}});
        protein.setStyle({hetflag:true},{stick:{radius:.12,color:tint,opacity:.75}});
    } else protein.setStyle({},{line:{color:tint},sphere:{radius:.15,color:tint}});
    const stride=Math.max(1,Math.ceil(s.points.length/1600));
    const balls=s.points.filter((p,i)=>p[4]>0 && (!(i%stride) || i===s.min));
    const mesh=balls.length && poreMesh(balls,s.points[s.min],1.62,()=>parseInt(color.slice(1),16));
    let pore=null;
    if (mesh) { pore=viewer.addModel(); pore.addAtoms(mesh); }
    return {...layer,protein,pore,visible:true};
}
function key(layer) { return layer.number+'-'+layer.scene.id; }
function reset() {
    if (layers.length) {
        prior={keys:layers.map(key),visible:layers.map(l=>l.visible),view:viewer.getView(),current};
    }
    layers=[];
    current=null;
    if (viewer) viewer.clear();
    el('legend').replaceChildren();
    schedule();
}
function load(input) {
    init();
    viewer.resize();
    const same=prior && input.length===prior.keys.length && input.every((l,i)=>key(l)===prior.keys[i]);
    layers=input.map(model);
    if (same) layers.forEach((l,i)=>l.visible=prior.visible[i]);
    const points=layers[0].scene.points, a=points[0], b=points[points.length-1];
    const x=b[0]-a[0], y=b[1]-a[1], z=b[2]-a[2];
    const tilt=Math.atan2(z,Math.hypot(x,y))/2, turn=Math.atan2(x,y)/2;
    viewer.render();
    viewer.zoomTo();
    viewer.zoom(.84);
    home=[...viewer.getView().slice(0,4),-Math.sin(tilt)*Math.cos(turn),Math.sin(tilt)*Math.sin(turn),
          Math.sin(turn)*Math.cos(tilt),Math.cos(turn)*Math.cos(tilt)];
    viewer.setView(same?prior.view:home);
    current=same?prior.current:{line:0,row:layers[0].scene.min};
    prior=null;
    legend();
    render();
    send('shown:'+generation+':'+layers.length);
}
function legend() {
    el('legend').replaceChildren(...layers.map((l,i)=>{
        const box=document.createElement('div'), check=document.createElement('input');
        box.className='layer';
        box.style.setProperty('--c',l.colour);
        check.type='checkbox';
        check.setAttribute('aria-label',l.scene.name);
        check.checked=l.visible;
        check.onchange=()=>{
            l.visible=check.checked;
            if (!layers.some(item=>item.visible)) l.visible=true;
            if (!layers[current.line].visible) minimum(layers.findIndex(item=>item.visible));
            else render();
        };
        const name=document.createElement('button'), label=document.createElement('b'), min=document.createElement('span');
        label.textContent='#'+l.number+'  '+l.scene.name;
        name.title=label.textContent;
        name.className='name';
        min.textContent=t('最小半径  ','Min  ')+l.scene.points[l.scene.min][4].toFixed(5)+' Å';
        name.append(label,min);
        name.onclick=()=>{ l.visible=true; minimum(i); };
        const solo=document.createElement('button');
        solo.textContent=t('单看','Solo');
        solo.onclick=()=>{ layers.forEach(item=>item.visible=item===l); minimum(i); };
        box.append(check,name,solo);
        return box;
    }));
}
function minimum(i) {
    current={line:i,row:layers[i].scene.min};
    render();
}
function render() {
    if (!layers.length) return;
    const visibleCount=layers.filter(item=>item.visible).length;
    layers.forEach((l,i)=>{
        l.visible && state.protein ? l.protein.show() : l.protein.hide();
        if (l.pore) l.visible && state.pore ? l.pore.show() : l.pore.hide();
        const check=el('legend').children[i].querySelector('input');
        check.checked=l.visible;
        check.disabled=l.visible && visibleCount===1;
    });
    el('limit').hidden=!state.pore || layers.every(l=>!l.visible || l.pore);
    viewer.render();
    readout();
}
function readout() {
    if (!current) return;
    const {line,row}=current,l=layers[line],p=l.scene.points[row];
    el('flag').hidden=p[4]!==l.scene.points[l.scene.min][4];
    el('radius').textContent=p[4].toFixed(5);
    el('position').textContent=p[3].toFixed(5)+' Å';
    el('source').style.setProperty('--c',l.colour);
    el('source').textContent='#'+l.number+'  '+l.scene.name;
    el('source').title=el('source').textContent;
    Array.from(el('legend').children).forEach((box,i)=>
        box.querySelector('.name').setAttribute('aria-current',String(i===line)));
    schedule();
}
function schedule() { if (!frame) frame=requestAnimationFrame(draw); }
function draw() {
    frame=0;
    const c=el('overlay'), d=devicePixelRatio, ctx=c.getContext('2d');
    if (c.width!==Math.round(c.clientWidth*d)) c.width=Math.round(c.clientWidth*d);
    if (c.height!==Math.round(c.clientHeight*d)) c.height=Math.round(c.clientHeight*d);
    ctx.setTransform(d,0,0,d,0,0);
    ctx.clearRect(0,0,c.clientWidth,c.clientHeight);
    if (!current) return;
    if (state.path) for (const l of layers) {
        if (!l.visible) continue;
        const path=viewer.modelToScreen(l.scene.points.map(xyz));
        ctx.beginPath();
        for (const p of path) ctx.lineTo(p.x,p.y);
        ctx.strokeStyle='#ffffffa0'; ctx.lineWidth=4; ctx.stroke();
        ctx.strokeStyle=l.colour; ctx.lineWidth=2; ctx.stroke();
    }
    const l=layers[current.line];
    const p=viewer.modelToScreen([xyz(l.scene.points[current.row])])[0];
    ctx.beginPath(); ctx.arc(p.x,p.y,8,0,Math.PI*2);
    ctx.lineWidth=4; ctx.strokeStyle='#112853';ctx.stroke();
    ctx.fillStyle=l.colour; ctx.fill();
    ctx.lineWidth=2; ctx.strokeStyle='#fff';ctx.stroke();
}
function language(en) {
    english=en; document.documentElement.lang=en?'en':'zh';
    document.querySelectorAll('[data-t]').forEach(item=>item.textContent=item.dataset.t.split('|')[+en]);
    if (layers.length) { legend(); render(); }
}
for (const id of Object.keys(state)) el(id).onclick=()=>{
    state[id]=!state[id];
    el(id).setAttribute('aria-pressed',String(state[id]));
    render();
};
el('all').onclick=()=>{ layers.forEach(l=>l.visible=true); render(); };
el('fit').onclick=()=>{ if (layers.length) { viewer.setView(home); schedule(); } };
new ResizeObserver(()=>{if (viewer) { viewer.resize(); schedule(); }}).observe(el('stage'));
window.addEventListener('error',e=>notify(e.error||e.message));
window.chrome.webview.addEventListener('message',({data:m})=>{
    try {
        if (m.clear || m.layers) { generation=m.generation; reset(); }
        if (typeof m.english==='boolean') language(m.english);
        if (m.layers) load(m.layers);
        if (generation===m.generation && Number.isInteger(m.line) && layers[m.line]?.visible &&
            Number.isInteger(m.row) && layers[m.line].scene.points[m.row]) {
            current={line:m.line,row:m.row};
            readout();
        }
    } catch (e) { notify(e); }
});
send('ready');
