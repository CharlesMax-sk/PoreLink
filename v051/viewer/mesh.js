'use strict';

// Intersect the union of display spheres with three families of planes.
// Only exposed circle arcs become lines. No vertex participates in picking,
// fitting the camera, reading the radius or measuring atom distances.
function poreMesh(points, origin, step, color) {
    const tau = 2*Math.PI, vertices = [];
    let slicesLeft = 150000, comparisonsLeft = 32000000;
    for (let axis = 0; axis < 3; ++axis) {
        const u = (axis+1)%3, v = (axis+2)%3, planes = new Map();
        for (const p of points) {
            if (p[4] <= 0) continue;
            const first = Math.ceil((p[axis]-p[4]-origin[axis])/step);
            const last = Math.floor((p[axis]+p[4]-origin[axis])/step);
            // Bound the work even for unusually large ENDRAD or a dense profile.
            slicesLeft -= last-first+1;
            if (slicesLeft < 0 || !Number.isSafeInteger(first) || !Number.isSafeInteger(last)) return null;
            for (let i=first; i<=last; i++) {
                const z = origin[axis]+i*step;
                const r2 = p[4]**2-(p[axis]-z)**2;
                if (r2 <= 0) continue;
                if (!planes.has(i)) planes.set(i,[]);
                planes.get(i).push({x:p[u], y:p[v], z, r:Math.sqrt(r2), p});
            }
        }
        for (const circles of planes.values()) {
            // Largest first ensures that coincident circles have just one owner.
            circles.sort((a,b)=>b.r-a.r);
            const rim = [];
            for (const a of circles) {
                let inside = false;
                for (const b of rim) {
                    if (--comparisonsLeft < 0) return null;
                    if ((a.x-b.x)**2+(a.y-b.y)**2 <= (b.r-a.r)**2) { inside=true; break; }
                }
                if (!inside) rim.push(a);
            }
            // Clip both circles in one pass. Even a completely obscured rim
            // can still cover part of a neighbour, so keep its disk as a mask.
            for (const a of rim) a.arcs = [[0,tau]];
            for (let i=0; i<rim.length; ++i) {
                const a=rim[i];
                for (let j=i+1; j<rim.length; ++j) {
                    if (--comparisonsLeft < 0) return null;
                    const b=rim[j];
                    if (!a.arcs.length && !b.arcs.length) continue;
                    const dx=b.x-a.x, dy=b.y-a.y, d2=dx*dx+dy*dy;
                    if (d2>=(a.r+b.r)**2) continue;
                    const d=Math.sqrt(d2), angle=Math.atan2(dy,dx);
                    if (a.arcs.length) clip(a,b,d,angle);
                    if (b.arcs.length) clip(b,a,d,angle+Math.PI);
                }
                for (const [start,end] of a.arcs) {
                    if ((end-start)*a.r<1e-6) continue;
                    // Limit chord sagitta to 0.012 Å. Keep small circles closed.
                    const angle=Math.min(Math.PI/4,2*Math.acos(Math.max(-1,1-.012/a.r)));
                    const n=Math.max(1,Math.ceil((end-start)/angle));
                    const base=vertices.length;
                    if (base+n+1>110000) return null;
                    const style={line:{color:color(a.p[4]),singleBonds:true}};
                    for (let i=0; i<=n; ++i) {
                        const t=start+(end-start)*i/n, q=[], bonds=[];
                        q[axis]=a.z;
                        q[u]=a.x+a.r*Math.cos(t);
                        q[v]=a.y+a.r*Math.sin(t);
                        if (i>0) bonds.push(base+i-1);
                        if (i<n) bonds.push(base+i+1);
                        vertices.push({x:q[0],y:q[1],z:q[2],index:base+i,elem:'C',
                                       bonds,bondOrder:bonds.map(()=>1),style});
                    }
                }
            }
        }
    }
    return vertices.length ? vertices : null;

    function clip(a,b,d,angle) {
        const cos=(d*d+a.r*a.r-b.r*b.r)/(2*d*a.r);
        const half=Math.acos(Math.max(-1,Math.min(1,cos)));
        const start=(angle-half+tau)%tau, end=start+2*half;
        a.arcs=cut(a.arcs,start,end);
        if (end>tau) a.arcs=cut(a.arcs,0,end-tau);
    }

    function cut(arcs,start,end) {
        const kept=[];
        for (const arc of arcs) {
            if (start>=arc[1] || end<=arc[0]) kept.push(arc);
            else {
                if (arc[0]<start) kept.push([arc[0],start]);
                if (arc[1]>end) kept.push([end,arc[1]]);
            }
        }
        return kept;
    }
}
