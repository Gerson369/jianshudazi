// Dimensions are in units of the original 640 × 520 portrait. X goes right, Y down,
// and Z towards the viewer. The rear hinge is the X axis at the origin.
const W = 640, H = 520, CX = 320, CY = 238, FOCAL = 1800;
const ELEVATION = 13 * Math.PI / 180, MAX_ANGLE = 21 * Math.PI / 180;
const CE = Math.cos(ELEVATION), SE = Math.sin(ELEVATION);
const bound = n => Math.max(0, Math.min(1, n));
const smooth = n => { const t=bound(n); return t*t*(3-2*t); };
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
function splitGripAndMounts(source) {
  const ring=canvas(W,166),feet=canvas(W,166);
  const rc=ring.getContext('2d'),fc=feet.getContext('2d');
  rc.drawImage(source,0,0);fc.drawImage(source,0,0);
  const orange=rc.getImageData(0,0,W,166),metal=fc.getImageData(0,0,W,166);
  for(let y=0;y<166;y++)for(let x=0;x<W;x++){
    const k=(y*W+x)*4;
    const hue=orange.data[k]-orange.data[k+1];
    const part=y<110?1:y<133?bound((hue-19)/25):0;
    orange.data[k+3]*=part;
    metal.data[k+3]*=1-part;
    // The short ends continue behind the metal barrel. They are revealed around
    // the pivot as the rest of the hoop folds away.
    if(y>=129 && y<145 && ((x>=121 && x<=181)||(x>=462 && x<=520))){
      const sample=(123*W+x)*4;
      for(let i=0;i<3;i++)orange.data[k+i]=orange.data[sample+i];
      orange.data[k+3]=255;
    }
  }
  rc.putImageData(orange,0,0);fc.putImageData(metal,0,0);
  // Trace both edges of the U in source pixels. The sidewall is hidden at zero
  // angle and becomes visible below the crossbar when it folds away from view.
  const left=[],right=[],insideLeft=[],insideRight=[];
  for(let y=0;y<145;y+=2) {
    const runs=[];
    for(let x=96;x<=544;x++) {
      if(orange.data[(y*W+x)*4+3]<128)continue;
      const last=runs[runs.length-1];
      if(last && x-last.r<3)last.r=x; else runs.push({l:x,r:x});
    }
    const spans=runs.filter(r=>r.r-r.l>5);
    if(!spans.length)continue;
    left.push({x:spans[0].l,y});right.push({x:spans[spans.length-1].r+1,y});
    if(y>=72 && spans.length>=2) {
      insideLeft.push({x:spans[0].r+1,y});insideRight.push({x:spans[spans.length-1].l,y});
    }
  }
  const grain=canvas(88,32),gc=grain.getContext('2d');
  gc.drawImage(source,236,29,88,32,0,0,88,32);
  const texels=gc.getImageData(0,0,88,32),noise=texels.data;
  for(let k=0;k<noise.length;k+=4){
    const delta=noise[k+1]-122;
    noise[k]=noise[k+1]=noise[k+2]=delta>0?245:25;
    noise[k+3]=Math.min(27,Math.abs(delta)*.72);
  }
  gc.putImageData(texels,0,0);
  return {ring,feet,grain:gc.createPattern(grain,'repeat'),outline:[...left.reverse(),...right,...insideRight.reverse(),...insideLeft]};
}

function gripFrontDepth(x,y,depth) {
  // Preserve the softened moulded edges of the original, including the rolled
  // top of the crossbar. The raised front face has different parallax from its edge.
  const upper=bound(y/13);
  const inner=bound((74-y)/11);
  const overOpening=bound((x-176)/42)*bound((464-x)/40);
  return depth + 5.4*upper*(1-overOpening*(1-inner));
}

function handleGeometry(source,depth) {
  const material=splitGripAndMounts(source);
  const pivot=atDepth(320,142,depth);
  const face=planeMesh([116,132,154,177,198,218,257,320,384,420,443,464,488,511,526],
    [0,6,14,31,51,62,69,74,80,92,110,129,145],
    (x,y)=>atDepth(x,y,gripFrontDepth(x,y,depth)));
  const mounts=planeMesh([94,151,205,434,488,547],[109,130,145,165],(x,y)=>atDepth(x,y,depth));
  // At rest the two silhouettes coincide through the camera. They separate
  // through real depth projection as the ring rotates around its local X-axis.
  const wall=material.outline.map(({x,y})=>({
    front:atDepth(x,y,gripFrontDepth(x,y,depth)),
    back:atDepth(x,y,depth-20*bound((145-y)/24)),x,y
  }));
  return {material,pivot,face,mounts,wall};
}

function gripWall(c,wall,move,pitch,grain) {
  const front=[],back=[];
  for(const edge of wall){
    front.push(project(move(edge.front)));
    back.push(project(move(edge.back)));
  }
  polygon(c,back,'#965125');
  for(let i=0;i<wall.length;i++){
    const n=(i+1)%wall.length;
    const a=front[i],b=front[n],d=back[i],e=back[n];
    // A clockwise outline is seen from the camera; only the outward walls
    // with positive projected area can be seen around its front texture.
    const tx=b.x-a.x,ty=b.y-a.y,span=tx*(d.y-a.y)-ty*(d.x-a.x);
    if(span>=-.015)continue;
    const dx=wall[n].x-wall[i].x,dy=wall[n].y-wall[i].y,len=Math.hypot(dx,dy)||1;
    const diffuse=Math.max(0,(-.38*dy+.76*dx*pitch.c-.35*dx*pitch.s)/len);
    const light=.87+.28*diffuse;
    const mx=(a.x+b.x)/2,my=(a.y+b.y)/2,nx=-ty/(Math.hypot(tx,ty)||1),ny=tx/(Math.hypot(tx,ty)||1);
    const thickness=(d.x-a.x)*nx+(d.y-a.y)*ny;
    const g=c.createLinearGradient(mx,my,mx+nx*thickness,my+ny*thickness);
    g.addColorStop(0,tint([153,73,28],light));
    g.addColorStop(.22,tint([181,90,34],light));
    g.addColorStop(.53,tint([188,96,38],light));
    g.addColorStop(.76,tint([164,81,30],light));
    g.addColorStop(1,tint([139,68,28],light));
    polygon(c,[a,b,e,d],g);
    polygon(c,[a,b,e,d],grain);
  }
}

function drawGrip(c,grip,e,move) {
  const angle=.69*bound(e.lid)+.14*bound(e.handle);
  const local=rotation(angle),combined=rotation(angle+MAX_ANGLE*bound(e.lid));
  const tip=p=>move(rotateX(p,local,grip.pivot));
  // The hidden axle is shorter than the cheeks. Its ends must remain behind
  // the pin even when the thick rear of the hoop swings down toward the lid.
  c.save();
  c.beginPath();c.rect(-40,-90,720,640);
  for(const [left,right] of [[93,207],[432,547]]){
    const p=[atDepth(left,149,grip.pivot.z),atDepth(right,149,grip.pivot.z)].map(q=>project(move(q)));
    c.moveTo(p[0].x,p[0].y);c.lineTo(p[1].x,p[1].y);c.lineTo(p[1].x,530);c.lineTo(p[0].x,530);c.closePath();
  }
  c.clip('evenodd');
  gripWall(c,grip.wall,tip,combined,grip.material.grain);
  paintMesh(c,grip.material.ring,grip.face,tip);c.restore();
  // The metal hinge cheeks and the front of each barrel belong to the lid.
  // Drawing them last hides the inserted orange ends at every viewing angle.
  paintMesh(c,grip.material.feet,grip.mounts,move);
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
  band(c,g.skirt,g.gasket,move,[93,102,82],-.16);
  // The flat inset comes into view edge-on; its projected reveal starts at
  // zero rather than switching the whole illustrated face at a fixed angle.
  const visibility=smooth((Math.sin(angle-ELEVATION)+.016)/.055);
  if(!visibility)return;
  c.save();c.globalAlpha*=visibility;
  const p=projected(g.skirt,move);
  polygon(c,p,'#747b62');
  band(c,g.skirt,g.gasket,move,[98,105,86],-.11);
  band(c,g.gasket,g.seat,move,[104,112,91],.07);
  band(c,g.seat,g.rebate,move,[77,85,70],-.09);
  const panel=projected(g.rebate,move),ys=panel.map(v=>v.y);
  const fill=c.createLinearGradient(35,Math.min(...ys),555,Math.max(...ys)+.1);
  fill.addColorStop(0,'#535d4c');fill.addColorStop(.54,'#657059');fill.addColorStop(1,'#59644f');
  polygon(c,panel,fill);addGrain(c,p,grain);
  c.restore();
}

const patchBox={x:235,y:234,w:190,h:183};

function recoverPlateEdge(box,native,clean){
  // The atlas cutout clips a few warm highlight pixels on the upper corners.
  // Assign that photographic coverage to the moving plate, not to the green lid.
  const upper=canvas(114,90),c=upper.getContext('2d');c.drawImage(box.mount,0,0);
  const data=c.getImageData(0,0,114,90),prior=new Uint8ClampedArray(data.data);
  for(let y=1;y<36;y++)for(let x=1;x<113;x++){
    const i=4*(114*y+x),j=4*((244+y-patchBox.y)*patchBox.w+274+x-patchBox.x);
    if(prior[i+3]===255 || native[j]<=clean[j]+1 || native[j]-native[j+1]<12)continue;
    const near=Math.max(prior[i+7],prior[i-1],prior[i-4*114+3],prior[i+4*114+3],prior[i+3]);
    if(near<7)continue;
    const alpha=Math.max(prior[i+3]/255,Math.min(1,(native[j]-clean[j])/(255-clean[j])+.17));
    for(let ch=0;ch<3;ch++)data.data[i+ch]=(native[j+ch]-(1-alpha)*clean[j+ch])/alpha;
    data.data[i+3]=255*alpha;
  }
  c.putImageData(data,0,0);return upper;
}

function upperPlateOcclusion(px,py){
  // The lateral contact surfaces under the two fixed shoulders already block
  // the lamp. The swinging tongue casts into the remaining illuminated panel.
  const side=smooth((Math.abs(px-330)-29)/11)*(1-smooth((Math.abs(px-330)-58)/20));
  return side*(1-smooth((py-332)/15));
}

function makeSeatedMaterials(box,body) {
  // Restore the original outline and deck. Only the panel behind the clasp
  // uses the clean reconstruction, so an unlocked but seated lid has the
  // same silhouette and edge shadow as the original.
  const {x,y,w,h}=patchBox;
  const shell=canvas(W,H),sc=shell.getContext('2d');
  sc.drawImage(body,0,0);
  sc.clearRect(x,y,w,h);
  sc.drawImage(box.fixed,x,y,w,h,x,y,w,h);
  sc.globalCompositeOperation='lighter';
  sc.drawImage(box.lid,x,y,w,h,x,y,w,h);
  sc.globalCompositeOperation='source-over';

  const contact=canvas(w,h),cx=contact.getContext('2d');
  cx.drawImage(body,x,y,w,h,0,0,w,h);
  const original=cx.getImageData(0,0,w,h);
  const clean=sc.getImageData(x,y,w,h);
  const native=new Uint8ClampedArray(original.data);
  const upper= recoverPlateEdge(box,native,clean.data);
  const hardware=canvas(w,h),hc=hardware.getContext('2d');
  hc.drawImage(upper,274-x,244-y);hc.drawImage(box.tongue,291-x,300-y);
  const coverage=hc.getImageData(0,0,w,h).data;
  // The darkest cast pixels are often ochre. Hardware opacity, rather than
  // hue, tells us whether the photo shows a shadowed receiver or orange metal.
  for(let row=0;row<h;row++){
    const gains=new Float32Array(w*3);
    for(let col=0;col<w;col++){
      const i=4*(row*w+col),alpha=coverage[i+3]/255;
      if(alpha>.78)continue;
      for(let ch=0;ch<3;ch++){
        const ground=(native[i+ch]-alpha*coverage[i+ch])/(1-alpha);
        gains[col*3+ch]=Math.max(.09,Math.min(1.28,ground/Math.max(1,clean.data[i+ch])));
      }
    }
    let last=-1;
    for(let col=0;col<w;col++){
      if(gains[col*3]===0)continue;
      for(let middle=last+1;middle<col;middle++){
        const t=last<0?1:(middle-last)/(col-last);
        for(let ch=0;ch<3;ch++)gains[middle*3+ch]=
          (last<0?0:gains[last*3+ch]*(1-t))+gains[col*3+ch]*t;
      }
      last=col;
    }
    for(let col=0;col<w;col++)for(let ch=0;ch<3;ch++){
      const i=4*(row*w+col)+ch;
      original.data[i]=clean.data[i]*gains[3*Math.min(col,last)+ch];
    }
  }
  // Store attenuation, not a patch of the lit panel. Multiplication keeps the
  // paint and grain of the receiving surface fixed while the shadow passes.
  const plate=canvas(w,h),flap=canvas(w,h),blocked=canvas(w,h);
  const bc=blocked.getContext('2d'),occlusion=bc.createImageData(w,h);
  const pc=plate.getContext('2d'),fc=flap.getContext('2d');
  const plateShadow=pc.createImageData(w,h),flapShadow=fc.createImageData(w,h);
  for(let row=0;row<h;row++)for(let col=0;col<w;col++){
    const i=4*(row*w+col),py=y+row,px=x+col;
    const reach=8+31*smooth((py-335)/32);
    const flapShare=smooth((py-326)/25)*(1-smooth((Math.abs(px-329)-34)/reach));
    const occupied=upperPlateOcclusion(px,py);
    occlusion.data[i+3]=255*occupied;
    for(let ch=0;ch<3;ch++)clean.data[i+ch]=Math.max(clean.data[i+ch],original.data[i+ch]);
    const transmission=[0,1,2].map(ch=>Math.min(1,original.data[i+ch]/Math.max(1,clean.data[i+ch])));
    const narrow=transmission.map(t=>Math.pow(t,flapShare));
    const wide=transmission.map((t,ch)=>t/(1-(1-narrow[ch])*(1-occupied)));
    storeAttenuation(plateShadow.data,i,wide);
    storeAttenuation(flapShadow.data,i,narrow);
  }
  pc.putImageData(plateShadow,0,0);fc.putImageData(flapShadow,0,0);
  bc.putImageData(occlusion,0,0);sc.putImageData(clean,x,y);
  return {shell,plate,flap,blocked,hardware:makeClaspSurfaces(upper,box.tongue,native,original.data)};
}

function makeClaspSurfaces(upper,lower,native,ground){
  const wide=canvas(114,90),seated=canvas(114,90),tongue=canvas(80,83);
  const wc=wide.getContext('2d'),sc=seated.getContext('2d'),tc=tongue.getContext('2d');
  wc.drawImage(upper,0,0);tc.drawImage(lower,0,0);
  const open=wc.getImageData(0,0,114,90),closed=wc.getImageData(0,0,114,90);
  const flap=tc.getImageData(0,0,80,83);
  const sample=(x,y)=>4*((y-patchBox.y)*patchBox.w+x-patchBox.x);
  function tongueAlpha(x,y){
    const u=x-291,v=y-300;
    return u<0||v<0||u>=80||v>=83?0:flap.data[4*(v*80+u)+3]/255;
  }
  // Calibrate the solid moving tongue to its photographic highlights. Keep
  // its antialiased perimeter independent of the surface behind it.
  for(let y=0;y<83;y++)for(let x=0;x<80;x++){
    const i=4*(80*y+x),j=sample(291+x,300+y),a=flap.data[i+3]/255;
    const strength=smooth((a-.87)/.12);
    for(let ch=0;ch<3;ch++)flap.data[i+ch]+=(native[j+ch]-flap.data[i+ch])*strength;
  }
  tc.putImageData(flap,0,0);
  for(let y=0;y<90;y++)for(let x=0;x<114;x++){
    const i=4*(114*y+x),a=open.data[i+3]/255;
    if(a<.08)continue;
    const px=274+x,py=244+y,j=sample(px,py),t=tongueAlpha(px,py);
    if(t>.92)continue;
    const fi=4*((py-300)*80+px-291);
    let near=0;
    for(let dy=-5;dy<=5;dy++)for(let dx=-5;dx<=5;dx++){
      const strength=bound((6.4-Math.hypot(dx,dy))/2.5);
      if(strength>near)near=Math.max(near,strength*tongueAlpha(px+dx,py+dy));
    }
    // Split the photographed contact into fixed paint and a narrow recess
    // touching the tongue. Both shoulder tips belong to the rigid upper plate.
    for(let ch=0;ch<3;ch++){
      const front=t?flap.data[fi+ch]*t:0;
      const underTongue=(native[j+ch]-front)/(1-t);
      const pigment=(underTongue-(1-a)*ground[j+ch])/a;
      const delta=pigment-open.data[i+ch];
      const groove=delta<0?near:0;
      const visible=1-smooth((t-.61)/.31);
      closed.data[i+ch]+=delta*visible;
      open.data[i+ch]+=delta*(1-groove)*visible;
    }
  }
  wc.putImageData(open,0,0);sc.putImageData(closed,0,0);
  return {wide,seated,tongue};
}

function shadeClaspRecess(context,surfaces,angle){
  // The rotating tongue closes the gap over the orange shoulder receiver.
  // Use the physical separation of the tongue from its attachment for the
  // entire stroke. The fixed plate and the cream-panel shadows are untouched.
  const separation=Math.sin(angle)/Math.sin(1.02);
  const contact=.20+.80*(1-smooth(separation));
  const c=context;c.clearRect(0,0,114,90);c.globalAlpha=1-contact;
  c.drawImage(surfaces.wide,0,0);c.globalCompositeOperation='lighter';c.globalAlpha=contact;
  c.drawImage(surfaces.seated,0,0);c.globalCompositeOperation='source-over';c.globalAlpha=1;
}

function storeAttenuation(data,i,transmission){
  const alpha=1-Math.min(...transmission);
  if(alpha<1/510)return;
  for(let ch=0;ch<3;ch++)data[i+ch]=255*(1-(1-transmission[ch])/alpha);
  data[i+3]=255*alpha;
}

const shadowRay={x:-.24,y:.38};

// For each photographed shadow point, trace its ray back to the hardware in
// the closed pose. Move that point with its own hinge and intersect the same
// ray with the fixed front panel. At zero angle this mapping is the identity.
function castToPanel(x,y,casterZ,receiverZ,pose,ray=shadowRay){
  const ground=atDepth(x,y,receiverZ),gap=casterZ-receiverZ;
  const caster=pose(vec(ground.x-ray.x*gap,ground.y-ray.y*gap,casterZ));
  const depth=caster.z-receiverZ;
  return project(vec(caster.x+ray.x*depth,caster.y+ray.y*depth,receiverZ));
}

function tonguePanelLight(frontZ,seam,move){
  const lip=atDepth(330,seam,frontZ);
  const clearance=seam-project(move(lip)).y;
  // Raised hardware sees the broad side light. As the front lip seats, it
  // screens that light; the remaining fill projects almost underneath the tongue.
  const screened=1-smooth(clearance/50);
  const ray={x:shadowRay.x+.22*screened,y:shadowRay.y+.25*screened};
  return {ray,screened};
}

function drawShadowImage(c,image,map,blur=0,composite='multiply'){
  const {x,y,w,h}=patchBox;
  const a=map(x,y),b=map(x+w,y),d=map(x,y+h);
  c.save();c.globalCompositeOperation=composite;
  if(blur>.02)c.filter='blur('+blur+'px)';
  c.transform((b.x-a.x)/w,(b.y-a.y)/w,(d.x-a.x)/h,(d.y-a.y)/h,a.x,a.y);
  c.drawImage(image,0,0);c.restore();
}

// Pre-filter the original shadow once. Each row of the live shadow chooses
// its own penumbra from the distance of the corresponding metal to the panel.
function makeTonguePenumbra(mask){
  const {w,h}=patchBox;
  const result=canvas(w,h),output=result.getContext('2d'),image=output.createImageData(w,h);
  const blurStep=3,levels=[];
  for(let radius=0;radius<=30;radius+=blurStep){
    const c=canvas(w,h).getContext('2d',{willReadFrequently:true});
    if(radius)c.filter='blur('+radius+'px)';
    c.drawImage(mask,0,0);
    levels.push(c.getImageData(0,0,w,h).data);
  }
  return {result,output,image,levels,blurStep};
}

function softenTongueShadow(shadow,light,flapZ,receiverZ,move,fold){
  const {w,h,y}=patchBox;
  const root=atDepth(330,305.5,flapZ),tip=atDepth(330,378,flapZ);
  const maximum=(shadow.levels.length-1)*shadow.blurStep;
  const data=shadow.image.data;
  for(let row=0;row<h;row++){
    // Trace back from the photograph's receiver to its caster. The two caps
    // extend past the silhouette; give those pixels the nearest endpoint.
    const receiver=atDepth(330,y+row,receiverZ);
    const casterY=receiver.y-light.ray.y*(flapZ-receiverZ);
    const point=vec(tip.x,Math.max(root.y,Math.min(tip.y,casterY)),flapZ);
    const posed=fold(point);
    const depth=Math.max(0,posed.z-point.z);
    const local=Math.max(0,posed.z-move(point).z);
    const radius=Math.min(maximum,.015*local+.375*light.screened*depth);
    const level=radius/shadow.blurStep,i=Math.floor(level),t=level-i;
    const lo=shadow.levels[i],hi=shadow.levels[Math.min(i+1,shadow.levels.length-1)];
    const opacity=1-(.012+.53*light.screened)*bound(local/60);
    for(let j=4*row*w,end=j+4*w;j<end;j+=4){
      const a=lo[j+3]*(1-t),b=hi[j+3]*t,alpha=a+b;
      data[j+3]=alpha*opacity;
      if(alpha===0)continue;
      const mix=b/alpha;
      for(let k=0;k<3;k++)data[j+k]=lo[j+k]+(hi[j+k]-lo[j+k])*mix;
    }
  }
  shadow.output.putImageData(shadow.image,0,0);
  return shadow.result;
}

function castHardwareShadows(c,materials,frontZ,move,fold,flapLight,tongueSource){
  const receiverZ=frontZ-12;
  const plateZ=frontZ+6,flapZ=frontZ+10;
  const seam=274.3;
  // Only the illuminated cream panel receives this cast. The moving green
  // front of the lid, above its lip, is a separate receiver.
  c.save();c.beginPath();c.rect(183,seam,289,150);c.clip();
  const plateMap=(x,y)=>castToPanel(x,y,plateZ,receiverZ,move);
  const light=tonguePanelLight(frontZ,seam,move);
  const penumbra=(pose,z,tip)=>.23*Math.max(0,pose(atDepth(330,tip,z)).z-z);
  drawShadowImage(c,materials.plate,plateMap,penumbra(move,plateZ,324));
  flapLight.setTransform(1,0,0,1,-183,-273);flapLight.clearRect(183,273,290,152);
  const source=softenTongueShadow(tongueSource,light,flapZ,receiverZ,move,fold);
  const flapMap=(x,y)=>castToPanel(x,y,flapZ,receiverZ,fold,light.ray);
  const sharedSoftLight=(1-light.screened)*penumbra(fold,flapZ,378);
  drawShadowImage(flapLight,source,flapMap,sharedSoftLight,'source-over');
  drawShadowImage(flapLight,materials.blocked,plateMap,0,'destination-out');
  c.globalCompositeOperation='multiply';
  c.drawImage(flapLight.canvas,183,273);
  c.restore();
  const deckPoint=(x,y)=>project(move(atDepth(x,y,frontZ)));
  c.save();clipPolygon(c,[[215,222],[441,222],[441,seam],[215,seam]].map(([x,y])=>deckPoint(x,y)));
  drawShadowImage(c,materials.plate,deckPoint);c.restore();
}

function makeSeamLiner(shell) {
  // Continue the actual photographed seam into the tiny slot below the lid.
  // This fixed lining is uncovered by the moving edge, never painted over it.
  const top=224,height=56,liner=canvas(W,height),c=liner.getContext('2d');
  const source=shell.getContext('2d').getImageData(0,top,W,height).data;
  const image=c.createImageData(W,height);
  for(let x=7;x<632;x++){
    const seam=frontHeight(x)-top;
    let shade=-1;
    for(let y=Math.max(0,Math.floor(seam)-2);y<=Math.min(height-1,Math.ceil(seam)+2);y++){
      const sample=4*(y*W+x);
      if(source[sample+3]>225 && (shade<0 || source[sample+1]<source[shade+1]))shade=sample;
    }
    if(shade<0)continue;
    const outsideColumn=x+(x<CX?-3:3);
    for(let y=Math.max(0,Math.floor(seam)-9);y<=Math.min(height-1,Math.ceil(seam)+2);y++){
      const i=4*(y*W+x),depth=bound((seam-y)/9);
      for(let ch=0;ch<3;ch++){
        const inner=[64,70,56][ch];
        image.data[i+ch]=source[shade+ch]*(1-depth*.68)+inner*depth*.68;
      }
      // The lining sits behind the rounded shell; it cannot extend to its silhouette.
      const outsideAlpha=source[4*(y*W+outsideColumn)+3];
      image.data[i+3]=source[i+3]*outsideAlpha/255;
    }
  }
  c.putImageData(image,0,0);return {liner,top};
}

export function createHingedLid(box,body,drawRest) {
  const textures=separateHandle(box.lid);
  const deck=planeMesh([0,5,12,22,36,58,95,170,320,470,545,580,604,618,630,640],
    [132,147,162,181,194,212,238,256,276,280],(x,y)=>atDepth(x,y,coverDepth(x,y)));
  const grip=handleGeometry(textures.grip,coverDepth(147,161));
  const frontZ=onJointPlane(320,274.3).z;
  const mount=planeMesh([0,57,114],[0,45,90],(u,v)=>atDepth(u+274,v+244,frontZ+6));
  const flap=planeMesh([0,40,80],[0,42,83],(u,v)=>atDepth(u+291,v+300,frontZ+10));
  const hinge=atDepth(330,305.5,frontZ+10);
  const geometry=cavityGeometry(),grain=nativeGrain(box.lid);
  const seated=makeSeatedMaterials(box,body);
  const frame=canvas(680,610),fc=frame.getContext('2d');
  const resting=canvas(W,H),rc=resting.getContext('2d');
  const plateSurface=canvas(114,90),plateContext=plateSurface.getContext('2d');
  const flapLight=canvas(290,152).getContext('2d');
  const tongueSource=makeTonguePenumbra(seated.flap);

  const nativeSeam=makeSeamLiner(seated.shell);
  const mouthFrame=canvas(W,130),mc=mouthFrame.getContext('2d');
  function drawTravelingShell(c,e,angle,move,clearance) {
    const innerWeight=smooth(clearance/6.5);
    if(innerWeight<1){
      c.drawImage(nativeSeam.liner,0,nativeSeam.top);
      // Fade only the fixed collar as the skirt nests over it. Neither the
      // moving cover nor its front edge participates in this material blend.
      mc.setTransform(1,0,0,1,0,-198);mc.clearRect(0,198,W,130);
      drawCaseMouth(mc,geometry,angle,move,grain);drawRearHinges(mc);
      c.save();c.globalAlpha=innerWeight;c.drawImage(mouthFrame,0,198);c.restore();
    }else{
      drawCaseMouth(c,geometry,angle,move,grain);drawRearHinges(c);
    }
    c.drawImage(box.fixed,0,0);
    drawLidUnderside(c,geometry,move,angle,grain);
    paintMesh(c,textures.deck,deck,move);
    drawGrip(c,grip,e,move);
  }

  function drawShell(c,e,angle,move) {
    // The skirt disappears into the case as its front edge covers the final
    // millimetres of the raised collar. The latch is unrelated to this contact.
    const frontEdge=atDepth(320,274.3,frontZ);
    const clearance=Math.max(0,274.3-project(move(frontEdge)).y);
    const openWeight=smooth(clearance/.58);
    if(openWeight===0){drawRest(c,seated.shell,e.handle);return;}
    drawTravelingShell(c,e,angle,move,clearance);
    if(openWeight===1)return;
    c.save();c.globalCompositeOperation='destination-in';
    c.globalAlpha=openWeight;c.fillStyle='#000';c.fillRect(-20,-68,680,610);
    c.globalCompositeOperation='lighter';c.globalAlpha=1-openWeight;
    rc.clearRect(0,0,W,H);drawRest(rc,seated.shell,e.handle);
    c.drawImage(resting,0,0);c.restore();
  }

  function drawClasp(c,e,move){
    const flapAngle=rotation(1.02*bound(e.latch));
    const fold=p=>move(rotateX(p,flapAngle,hinge));
    castHardwareShadows(c,seated,frontZ,move,fold,flapLight,tongueSource);
    shadeClaspRecess(plateContext,seated.hardware,1.02*bound(e.latch));
    paintMesh(c,plateSurface,mount,move);
    const thickness=4.2*flapAngle.s;
    if(thickness>.001)paintMesh(c,box.underside,flap,p=>{const q=rotateX(p,flapAngle,hinge);q.y+=thickness;return move(q);});
    paintMesh(c,seated.hardware.tongue,flap,fold);
  }

  let lastLid=NaN,lastLatch=NaN,lastHandle=NaN;
  return function render(c,e) {
    if(e.lid!==lastLid || e.latch!==lastLatch || e.handle!==lastHandle){
      lastLid=e.lid;lastLatch=e.latch;lastHandle=e.handle;
      fc.setTransform(1,0,0,1,20,68);fc.clearRect(-20,-68,680,610);
      const angle=MAX_ANGLE*bound(e.lid),pitch=rotation(angle);
      const move=p=>rotateX(p,pitch,origin);
      drawShell(fc,e,angle,move);
      drawClasp(fc,e,move);
    }
    c.drawImage(frame,-20,-68);
  };
}
