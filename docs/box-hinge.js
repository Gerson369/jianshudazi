// Dimensions are in units of the original 640 × 520 portrait. X goes right, Y down,
// and Z towards the viewer. The rear hinge is the X axis at the origin.
const W = 640, H = 520, CX = 320, CY = 238, FOCAL = 1800;
const ELEVATION = 13 * Math.PI / 180, MAX_ANGLE = 21 * Math.PI / 180;
const CE = Math.cos(ELEVATION), SE = Math.sin(ELEVATION);
const bound = n => Math.max(0, Math.min(1, n));
const vec = (x,y,z) => ({x,y,z});

function atDepth(px,py,z) {
  const sy = py-CY;
  const y = (sy*(FOCAL-z*CE)-FOCAL*z*SE)/(FOCAL*CE-sy*SE);
  const x = (px-CX)*(FOCAL-z*CE+y*SE)/FOCAL;
  return vec(x,y,z);
}
function onJointPlane(px,py) {
  const sy=py-CY;
  return atDepth(px,py,sy*FOCAL/(SE*FOCAL+sy*CE));
}
function rotateX(p, angle, pivot) {
  const y=p.y-pivot.y, z=p.z-pivot.z;
  return vec(p.x,pivot.y+y*angle.c-z*angle.s,pivot.z+y*angle.s+z*angle.c);
}
function project(p) {
  const scale=FOCAL/(FOCAL-p.z*CE+p.y*SE);
  return {x:CX+p.x*scale,y:CY+(p.y*CE+p.z*SE)*scale};
}
const origin=vec(0,0,0);
const rotation=a=>({c:Math.cos(a),s:Math.sin(a)});

// Front profile traced from the bottom of the original cover. The front corners
// turn away from the camera; their shorter travel about the hinge is intentional.
const front = [[5,249],[8,255],[15,260],[22,264.5],[32,268.7],[44,271.6],[58,272.8],
 [85,273],[125,274.3],[260,274.3],[410,274.3],[540,274.5],[565,272.8],[588,272.7],
 [600,271.7],[610,269.5],[619,266.2],[625,262.2],[630,256],[634,249]];
function frontHeight(x) {
  for(let i=1;i<front.length;i++){
    const [a,h]=front[i-1],[b,k]=front[i];
    if(x<=b)return h+(k-h)*bound((x-a)/(b-a));
  }
  return front[front.length-1][1];
}
function coverDepth(x,y) {
  const edge=bound((80-Math.min(x,640-x))/80);
  const rear=132+9*edge, bevel=194+38*edge*edge;
  const t=bound((y-rear)/(bevel-rear));
  const z=onJointPlane(x,frontHeight(x)).z;
  return (1-(1-t)**1.4)*z-2.6*Math.max(0,(y-bevel)/(frontHeight(x)-bevel));
}
function planeMesh(xs,ys,locate) {
  const points=ys.flatMap(y=>xs.map(x=>({p:locate(x,y),u:x,v:y})));
  const faces=[];
  for(let j=0;j<ys.length-1;j++)for(let i=0;i<xs.length-1;i++){
    const a=j*xs.length+i,b=a+1,c=a+xs.length,d=c+1;
    faces.push([a,b,c],[c,b,d]);
  }
  return {points,faces};
}
function paintMesh(c,image,mesh,move) {
  const verts=mesh.points.map(v=>({...project(move(v.p,v)),u:v.u,v:v.v}));
  for(const [i,j,k] of mesh.faces){
    const a=verts[i],b=verts[j],d=verts[k];
    // All texture cells are axis-aligned right triangles.
    const bu=b.u-a.u,bv=b.v-a.v,du=d.u-a.u,dv=d.v-a.v,det=bu*dv-bv*du;
    const bx=b.x-a.x,by=b.y-a.y,dx=d.x-a.x,dy=d.y-a.y;
    const xx=(bx*dv-dx*bv)/det,yx=(by*dv-dy*bv)/det;
    const xy=(dx*bu-bx*du)/det,yy=(dy*bu-by*du)/det;
    const mx=(a.x+b.x+d.x)/3,my=(a.y+b.y+d.y)/3;
    c.save(); c.beginPath();
    for(const [n,p] of [a,b,d].entries()){
      const vx=p.x-mx,vy=p.y-my,r=Math.hypot(vx,vy)||1;
      // Overlap the antialiased clips by half a native pixel along internal edges.
      const x=p.x+.68*vx/r,y=p.y+.68*vy/r;
      if(n===0)c.moveTo(x,y);else c.lineTo(x,y);
    }
    c.closePath();c.clip();
    c.transform(xx,yx,xy,yy,a.x-xx*a.u-xy*a.v,a.y-yx*a.u-yy*a.v);
    const l=Math.min(a.u,b.u,d.u)-1,t=Math.min(a.v,b.v,d.v)-1;
    const w=Math.max(a.u,b.u,d.u)-l+1,h=Math.max(a.v,b.v,d.v)-t+1;
    c.drawImage(image,l,t,w,h,l,t,w,h);c.restore();
  }
}
function canvas(w,h) {
  const e=document.createElement('canvas');e.width=w;e.height=h;return e;
}
function separateHandle(lid) {
  const deck=canvas(W,280), grip=canvas(W,166);
  const dc=deck.getContext('2d'),gc=grip.getContext('2d');
  dc.drawImage(lid,0,0);gc.drawImage(lid,0,0);
  const a=dc.getImageData(0,0,W,166),b=gc.getImageData(0,0,W,166);
  const raw=new Uint8ClampedArray(a.data);
  for(let y=0;y<166;y++)for(let x=0;x<W;x++){
    const k=4*(y*W+x);
    const left=x>94&&x<205,right=x>433&&x<546;
    const edge=left?Math.min(x-97.5,201.5-x):right?Math.min(x-436,542-x):-9;
    const floor=162.7-Math.max(0,2-edge)*.62;
    const mask=y<132?1:bound(edge+.5)*bound(floor-y);
    b.data[k+3]=Math.round(raw[k+3]*mask);
    if(y<132){a.data[k+3]=0;continue;}
    if(mask===0)continue;
    const top=132+6*((x-CX)/235)**2;
    const sx=left?230+(x%40):376+(x%37);
    const sk=4*(Math.min(165,Math.max(132,Math.round(y-(top-132))))*W+sx);
    for(let q=0;q<3;q++)a.data[k+q]=raw[k+q]*(1-mask)+raw[sk+q]*mask;
    a.data[k+3]=raw[k+3]*(1-mask)+255*bound(y-top+.5)*mask;
  }
  dc.putImageData(a,0,0);gc.putImageData(b,0,0);return {deck,grip};
}
function perimeter(){
  const outline=[[15,237],[40,234],[82,233],[322,233],[565,233],[603,234],[625,237],
    [632,240],[634,249],...front.slice(0,-1).reverse(),[5,243],[9,240]];
  return outline.map(([x,y])=>onJointPlane(x,y));
}
function ring(path,inset,height) {
  return path.map(p=>vec(p.x*(1-inset/310),height,70+(p.z-70)*(1-inset/90)));
}
function polygon(c,pts,paint) {
  c.fillStyle=paint;c.beginPath();
  pts.forEach((p,i)=>i?c.lineTo(p.x,p.y):c.moveTo(p.x,p.y));c.closePath();c.fill();
}
function projected(path,move) {return path.map(p=>project(move?move(p):p));}
function tint(rgb,f) {return 'rgb('+rgb.map(v=>Math.round(v*f)).join(',')+')';}

function band(c,outer,inner,move,rgb,edgeLight=0) {
  const a=projected(outer,move),b=projected(inner,move);
  const ids=outer.map((_,i)=>i).sort((i,j)=>(outer[i].z+outer[(i+1)%outer.length].z)-(outer[j].z+outer[(j+1)%outer.length].z));
  for(const i of ids){
    const n=(i+1)%a.length,dx=outer[n].x-outer[i].x,dz=outer[n].z-outer[i].z;
    const normal=Math.hypot(dx,dz)||1;
    const light=.98+.09*dz/normal-.04*dx/normal;
    const from={x:(a[i].x+a[n].x)/2,y:(a[i].y+a[n].y)/2};
    const to={x:(b[i].x+b[n].x)/2,y:(b[i].y+b[n].y)/2};
    const tx=a[n].x-a[i].x,ty=a[n].y-a[i].y,len=Math.hypot(tx,ty)||1;
    const nx=-ty/len,ny=tx/len;
    const span=(to.x-from.x)*nx+(to.y-from.y)*ny;
    const g=c.createLinearGradient(from.x,from.y,from.x+nx*span,from.y+ny*span);
    g.addColorStop(0,tint(rgb,light*(1-edgeLight*.48)));
    g.addColorStop(.64,tint(rgb,light*(1+edgeLight*.43)));
    g.addColorStop(1,tint(rgb,light*(1+edgeLight)));
    polygon(c,[a[i],a[n],b[n],b[i]],g);
  }
}
function clipPolygon(c,points) {
  c.beginPath();points.forEach((p,i)=>i?c.lineTo(p.x,p.y):c.moveTo(p.x,p.y));c.closePath();c.clip();
}
function cavityGeometry() {
  const path=perimeter();
  return {lower:ring(path,1.5,26),foot:ring(path,.8,2.2),shoulder:ring(path,3,-2.5),neck:ring(path,6,-6.4),
    lip:ring(path,13,-6.4),inside:ring(path,15,-4),well:ring(path,20,18),
    skirt:ring(path,0,1.3),gasket:ring(path,3.1,-1.6),seat:ring(path,10.5,-3.2),rebate:ring(path,15,-7)};
}
function nativeGrain(lid){
  const grain=canvas(90,47),c=grain.getContext('2d');
  c.drawImage(lid,151,198,90,47,0,0,90,47);
  const img=c.getImageData(0,0,90,47),data=img.data;
  for(let k=0;k<data.length;k+=4){
    const v=(data[k+1]-152)*1.15;
    data[k]=data[k+1]=data[k+2]=v>0?239:12;
    data[k+3]=Math.min(26,Math.abs(v));
  }
  c.putImageData(img,0,0);return c.createPattern(grain,'repeat');
}
function addGrain(c,points,material){
  c.save();clipPolygon(c,points);c.fillStyle=material;c.fillRect(-12,150,664,176);c.restore();
}
function drawCaseMouth(c,g,pitch,move,grain) {
  // The front wall continues down into the fixed shell. It occludes the lower
  // portions of the inner walls even when seen obliquely near the round corners.
  polygon(c,projected(g.lower),'#859076');
  band(c,g.lower,g.foot,null,[134,144,116],.12);
  polygon(c,projected(g.foot),'#939e81');
  band(c,g.foot,g.neck,null,[121,133,108],.23);
  band(c,g.neck,g.lip,null,[139,147,119],.09);
  const opening=projected(g.lip);
  c.save();clipPolygon(c,opening);
  // Depth and reflected light vary across the floor. The rear corners stay in
  // ambient occlusion while the right-hand portion receives light through the gap.
  const bottom=c.createLinearGradient(70,228,522,271);
  bottom.addColorStop(0,'#333a31');bottom.addColorStop(.4,'#424a3e');
  bottom.addColorStop(.83,'#62694e');bottom.addColorStop(1,'#515947');
  polygon(c,opening,bottom);
  const floor=projected(g.well);
  // Only back and side walls face the viewer from inside a hollow box.
  const inner=projected(g.inside);
  for(let i=0;i<g.well.length;i++){
    const n=(i+1)%floor.length;
    const dx=g.inside[n].x-g.inside[i].x,dz=g.inside[n].z-g.inside[i].z;
    if(dx<0 && Math.abs(dx)>Math.abs(dz)*.72) continue;
    const a=inner[i],b=floor[i];
    const wall=c.createLinearGradient(a.x,a.y,b.x,b.y+.01);
    wall.addColorStop(0,'rgba(38,45,36,.86)');wall.addColorStop(.51,'rgba(48,57,45,.5)');wall.addColorStop(1,'rgba(56,64,49,0)');
    polygon(c,[a,inner[n],floor[n],b],wall);
  }
  // The ray intersection is evaluated on the recessed floor. As separation
  // increases, the finite light casts a broader, softer penumbra.
  const shadow=g.skirt.map(p=>{
    const q=move(p),fall=Math.max(0,18-q.y);
    return project(vec(q.x+fall*.43,18,q.z-fall*.81));
  });
  c.filter='blur('+(1.4+7*bound(pitch/MAX_ANGLE))+'px)';
  polygon(c,shadow,'rgba(18,23,17,.37)');c.filter='none';
  c.restore();
  addGrain(c,projected(g.foot),grain);
}

function drawRearHinges(c) {
  // Each pin sits on the fixed pivot line. Only its visible cylindrical shell
  // shows between the tray and the back of the opened lid.
  const pins=[[-205,-165],[158,198]],radius=3.8;
  for(const [left,right] of pins){
    for(let i=0;i<8;i++){
      const a=-1.4+i*.35,b=a+.35;
      const face=[vec(left,radius*Math.sin(a),radius*Math.cos(a)),vec(right,radius*Math.sin(a),radius*Math.cos(a)),
        vec(right,radius*Math.sin(b),radius*Math.cos(b)),vec(left,radius*Math.sin(b),radius*Math.cos(b))];
      const light=.55+.41*Math.max(0,Math.cos(a+.8));
      polygon(c,projected(face),tint([125,127,105],light));
    }
  }
}
function drawLidUnderside(c,g,move,angle,grain) {
  // Underface visibility changes continuously as the front lip tips towards the viewer.
  if(angle>ELEVATION-.03){
    const p=projected(g.skirt,move);
    polygon(c,p,'#747b62');
    band(c,g.skirt,g.gasket,move,[98,105,86],-.11);
    band(c,g.gasket,g.seat,move,[104,112,91],.07);
    band(c,g.seat,g.rebate,move,[77,85,70],-.09);
    const panel=projected(g.rebate,move);
    const y=panel.map(v=>v.y);
    const fill=c.createLinearGradient(35,Math.min(...y),555,Math.max(...y)+.1);
    fill.addColorStop(0,'#535d4c');fill.addColorStop(.54,'#657059');fill.addColorStop(1,'#59644f');
    polygon(c,panel,fill);addGrain(c,p,grain);
  } else {
    band(c,g.skirt,g.gasket,move,[93,102,82],-.16);
  }
}

function shadow(c,p,rx,ry,alpha){
  c.save();c.translate(p.x,p.y);c.scale(rx,ry);
  const fill=c.createRadialGradient(0,0,0,0,0,1);
  fill.addColorStop(0,'rgba(64,39,22,'+alpha+')');fill.addColorStop(1,'rgba(64,39,22,0)');
  c.fillStyle=fill;c.fillRect(-1,-1,2,2);c.restore();
}

export function createHingedLid(box,body,drawRest) {
  const textures=separateHandle(box.lid);
  const deck=planeMesh([0,5,12,22,36,58,95,170,320,470,545,580,604,618,630,640],
    [132,147,162,181,194,212,238,256,276,280],(x,y)=>atDepth(x,y,coverDepth(x,y)));
  const gripDepth=coverDepth(147,161);
  const grip=planeMesh([94,118,153,199,255,320,385,435,482,525,547],[0,64,110,130,143,165],
    (x,y)=>atDepth(x,y,gripDepth));
  const gripPivot=atDepth(320,129,gripDepth);
  const frontZ=onJointPlane(320,274.3).z;
  const mount=planeMesh([0,57,114],[0,45,90],(u,v)=>atDepth(u+274,v+244,frontZ+6));
  const flap=planeMesh([0,40,80],[0,42,83],(u,v)=>atDepth(u+291,v+300,frontZ+10));
  const hinge=atDepth(330,305.5,frontZ+10);
  const geometry=cavityGeometry(), grain=nativeGrain(box.lid);
  function drawModel(c,e) {
    const angle=MAX_ANGLE*bound(e.lid),pitch=rotation(angle);
    const move=p=>rotateX(p,pitch,origin);
    drawCaseMouth(c,geometry,angle,move,grain);
    drawRearHinges(c);
    c.drawImage(box.fixed,0,0);
    drawLidUnderside(c,geometry,move,angle,grain);
    paintMesh(c,textures.deck,deck,move);
    const rock=rotation(.19*bound(e.handle));
    paintMesh(c,textures.grip,grip,(p,v)=>move(v.v<=130?rotateX(p,rock,gripPivot):p));
    const flapAngle=rotation(1.02*bound(e.latch));
    const fold=p=>move(rotateX(p,flapAngle,hinge));
    const bottom=fold(atDepth(330,378,frontZ+10));
    const frontDistance=Math.max(0,bottom.z-frontZ),facePoint=project(vec(bottom.x-frontDistance*.16,bottom.y+frontDistance*.42,frontZ));
    shadow(c,facePoint,40+frontDistance*.2,17+frontDistance*.1,.32);
    const m=project(move(atDepth(330,319,frontZ+5)));
    shadow(c,{x:m.x-3,y:m.y+3},60,19,.44);
    paintMesh(c,box.mount,mount,move);
    const h=project(move(hinge));shadow(c,h,35,4,.48);
    const thickness=4.2*flapAngle.s;
    if(thickness>.001)paintMesh(c,box.underside,flap,p=>{const q=rotateX(p,flapAngle,hinge);q.y+=thickness;return move(q);});
    paintMesh(c,box.tongue,flap,fold);
  }

  const frame=canvas(680,610),fc=frame.getContext('2d');
  let lastLid=NaN,lastLatch=NaN,lastHandle=NaN;
  return function render(c,e) {
    // Cache the fully open hold. Fade in premultiplied RGBA so pixels outside
    // the closed silhouette also fade to transparent as the latch settles.
    if(e.lid!==lastLid || e.latch!==lastLatch || e.handle!==lastHandle){
      lastLid=e.lid; lastLatch=e.latch; lastHandle=e.handle;
      fc.setTransform(1,0,0,1,20,68);fc.clearRect(-20,-68,680,610);
      const t=bound(Math.max(e.latch/.15,e.lid/.04));
      const weight=t*t*(3-2*t);
      if(weight>0)drawModel(fc,e);
      if(weight<1){
        fc.save();fc.globalCompositeOperation='destination-in';fc.globalAlpha=weight;
        fc.fillStyle='black';fc.fillRect(-20,-68,680,610);
        fc.globalCompositeOperation='lighter';fc.globalAlpha=1-weight;
        drawRest(fc,body,e.handle);fc.restore();
      }
    }
    c.drawImage(frame,-20,-68);
  };
}
