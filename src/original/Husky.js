// Siberian Husky. Orthographic depth rasterizer in CatRig world coordinates.
// Each primitive is an oriented ellipsoid with an analytic front intersection.
(() => {
  "use strict";
  const {sqrt,hypot,sin,cos,PI,abs,max,min,floor,ceil,round}=Math;
  const V=(x,y,z)=>({x,y,z}), X=V(1,0,0),Y=V(0,1,0),Z=V(0,0,1);
  const mul=(a,t)=>V(a.x*t,a.y*t,a.z*t);
  const plus=(a,b,t=1)=>V(a.x+t*b.x,a.y+t*b.y,a.z+t*b.z);
  const sub=(a,b)=>plus(a,b,-1);
  const dot=(a,b)=>a.x*b.x+a.y*b.y+a.z*b.z;
  const cross=(a,b)=>V(a.y*b.z-a.z*b.y,a.z*b.x-a.x*b.z,a.x*b.y-a.y*b.x);
  const length=p=>hypot(p.x,p.y,p.z);
  const unit=p=>mul(p,1/(length(p)||1));
  const lerp=(a,b,t)=>plus(a,sub(b,a),t);
  const clamp=t=>t<=0?0:t>=1?1:t;
  const smooth=(a,b,t)=>{const u=clamp((t-a)/(b-a));return u*u*(3-2*u)};
  const project=p=>{const q=CatRig.project(p);return V(q.x,q.y,q.depth)};
  const blend=(a,b,t)=>{
    if(t<=0)return a;if(t>=1)return b;
    const r=a>>16,g=a>>8&255,v=a&255;
    return ((r+((b>>16)-r)*t)<<16)|((g+((b>>8&255)-g)*t)<<8)|((v+((b&255)-v)*t)|0);
  };
  const cvs=document.createElement("canvas"), gc=cvs.getContext("2d");
  let w,h,k,x0,y0,buf,depth,objects,owner,headP,coatP;
  function begin(res) {
    k=res; w=ceil(224*k); h=ceil(178*k); x0=w*.5; y0=ceil(132*k);
    if(cvs.width!==w||cvs.height!==h){
      cvs.width=w;cvs.height=h;
      buf=gc.createImageData(w,h);owner=new Uint16Array(w*h);
      depth=new Float32Array(w*h);
    }
    objects=[null];depth.fill(-10000);owner.fill(0);buf.data.fill(0);
  }
  const basis=[X,Y,Z];
  function ball(pos,rx,ry,rz,col,axes=basis,group=0,kind="",param=0) {
    if(rx<=.005||ry<=.005||rz<=.005)return;
    const o=project(pos), a=project(axes[0]),b=project(axes[1]),c=project(axes[2]);
    const cx=x0+o.x*k-.5, cy=y0+o.y*k-.5;
    const sx=hypot(a.x*rx,b.x*ry,c.x*rz)*k,sy=hypot(a.y*rx,b.y*ry,c.y*rz)*k;
    const left=max(0,ceil(cx-sx)),right=min(w-1,floor(cx+sx)),top=max(0,ceil(cy-sy)),bottom=min(h-1,floor(cy+sy));
    const A=mul(a,1/rx),B=mul(b,1/ry),C=mul(c,1/rz);
    const xx=A.x*A.x+B.x*B.x+C.x*C.x, yy=A.y*A.y+B.y*B.y+C.y*C.y,
      zz=A.z*A.z+B.z*B.z+C.z*C.z,xy=A.x*A.y+B.x*B.y+C.x*C.y,
      xz=A.x*A.z+B.x*B.z+C.x*C.z,yz=A.y*A.z+B.y*B.z+C.y*C.z;
    const id=objects.push({cx,cy,z:o.z,col,group,kind,param,A,B,C,rx,ry,rz})-1;
    const ix=1/k,iz=1/zz, qx=xx-xz*xz*iz, qy=yy-yz*yz*iz, qxy=2*(xy-xz*yz*iz);
    for(let y=top;y<=bottom;y++){
      const v=(y-cy)*ix, Q=1-v*v*qy,q=v*qxy,base=o.z-v*yz*iz;
      let i=y*w+left;
      for(let x=left;x<=right;x++,i++){
        const u=(x-cx)*ix, d=Q-u*(u*qx+q);
        if(d<=0)continue;
        let z=base-u*xz*iz+sqrt(d*iz),delta=z-depth[i];
        const softness=group===2?4.9:group===1?4.18:group>18?2.62:1.8;
        if(group && abs(delta)<softness && objects[owner[i]].group===group){
          const bias=softness-abs(delta);
          z=max(z,depth[i])+bias*bias/(4*softness);
        }
        if(z>depth[i]){depth[i]=z;if(delta>=0)owner[i]=id;}
      }
    }
  }
  function orient(dir,ref=Y) {
    const z=unit(dir);
    if(abs(dot(z,ref))>.97)ref=abs(z.x)<.95?X:Z;
    const x=unit(cross(ref,z));
    return [x,cross(z,x),z];
  }
  function tube(p,q,r,col,group,wide=1,extra=.43,kind="",param=0,ref=Y){
    const d=sub(q,p);
    if(length(d)<.01)return ball(p,r,r,r,col,basis,group,kind,param);
    ball(lerp(p,q,.5),r,r*wide,length(d)*.5+r*extra,col,orient(d,ref),group,kind,param);
  }
  function rotate([a,b,c],r){return [plus(mul(a,cos(r)),b,sin(r)),plus(mul(b,cos(r)),a,-sin(r)),c]}
  function local(origin,[a,b,c]){
    return (x,y,z)=>plus(plus(plus(origin,a,x),b,y),c,z);
  }
  // Both dogs use the same facial controls. Dimensions are in rig units,
  // with a shorter stop-to-nose distance and a wider skull for the pale dog.
  const snow=0xfff9f1, silk=0xf9f3eb, lip=0x442f38, pink=0xf88c82;
  let plush, coal;
  function head(b,p) {
    const ax=[unit(b.headAxes.x),unit(b.headAxes.y),unit(b.headAxes.z)];
    const F=local(b.head,ax), s=plush?1:0;
    const smile=clamp(p.eyes.happy), open=clamp(p.eyes.open);
    const tongue=clamp((p.dog.tongue-.12)/.88), lick=p.dog.lick;
    const jaw=clamp((p.mouth.open-.18)/.82);
    headP={o:project(b.head),ax:ax.map(project),smile,open,lookX:p.eyes.lookX,lookY:p.eyes.lookY};
    ball(F(0,.76,-1.03),15.24+s*1.77,14.4+s*.93,15.12+s*.55,coal,ax,1,"face");
    // Cheek planes taper towards the jaw, leaving a visible neck.
    ball(F(0,-3.14,1.15),15.78+2.1*s,10.94+1.26*s,13.7+s,snow,ax,1,"face");
    ball(F(0,-7.26,5.52),12.25+1.3*s,8.33+.67*s,11.41,snow,ax,1,"face");
    for(const sign of [-1,1]){
      const ear=sign>0?p.earL:p.earR;
      const root=rotate(ax,-sign*(.118+.05*s+ear.splay));
      const inc=ear.pitch+.076;
      const earAx=[root[0],plus(mul(root[1],cos(inc)),root[2],-sin(inc)),
        plus(mul(root[2],cos(inc)),root[1],sin(inc))];
      const base=F((9.28+s*1.05)*sign,9.94,-1.7), E=local(base,earAx);
      const data={o:project(base),ax:earAx.map(project)};
      for(let j=0;j<=10;j++){
        const t=j/10, r=6.71+.27*s-2.36*t-(2.68-.37*s)*t*t;
        ball(E(0,(13.8-.78*s)*t,-.96*t*t),r,5.22-(3.14-.47*s)*t,4.16-2.79*t,coal,earAx,10+sign,"ear",data);
      }
    }
    // Long sloping bridge, rounded white muzzle and an articulated lower jaw.
    const width=7.16+.91*s-.90*p.dog.howl, drop=4.66*jaw;
    const M=local(F(0,0,3.46-1.9*s),ax);
    ball(M(0,-10.1-.76*drop,14.4),width-.96,4.06,9.3,silk,ax,4,"chin");
    ball(M(0,-10.55-.41*drop,15.61),width-1.04,1.19+.72*drop,8.67,lip,ax,5,"mouth");
    const ridge=orient(plus(ax[2],ax[1],-.275),ax[1]);
    ball(M(0,-5.86,12.53),width-.58,5.67,11.3,snow,ridge,1,"face");
    ball(M(0,-7.93,16.66),width,4.71,8.69,snow,ax,1,"muzzle");
    ball(M(0,-6.84,24.35),3.16+s*.27,2.15+s*.22,2.17,coal,ax,6,"nose");
    ball(M(0,-7.81,24.36),2.48+s*.27,1.91,1.99,coal,ax,6,"nose");
    if(tongue>.01 || lick>.015){
      const reach=max(tongue,lick), r=2.91*smooth(0,.34,reach);
      const tip=M(.80*sin(p.head.roll*3),-11.82-6.16*tongue*(1-lick)+6.04*lick,24.16+2.7*reach);
      const root=M(0,-11.33-.39*jaw,21.33);
      const mid=M(0,-11.91-2.7*tongue,26.45+3.37*lick);
      for(let j=0;j<=7;j++){
        const t=j/7;
        const center=lerp(lerp(root,mid,t),lerp(mid,tip,t),t);
        ball(center,r,1.79,1.81,pink,ax,7,"tongue");
      }
    }
    // Both toys share the same depth buffer as the muzzle. The far side
    // disappears behind the lips as the head swings into a side view.
    if(p.dog.ball>.018){
      // Keep the shrinking toy seated between the jaws even on interruption.
      // At pickup (.31 of the clip) its centre is still the cursor contact.
      const r=p.dog.ball*6.62, tuck=smooth(.60,.05,p.dog.ball);
      ball(M(0,-13.5+3.7*tuck,25.42-5.48*tuck),r,r,r,0xe8436f,rotate(ax,.61),0,"ball");
    }
    if(p.dog.rope>.018){
      const r=p.dog.rope;
      for(let i=-14;i<=14;i++){
        const x=1.41*i*r;
        for(const d of [-1,1])
          ball(M(x,-12.9+d*1.04*sin(i*.96),23.14+d*1.04*cos(i*.96)),
            1.99*r,1.76*r,1.76*r,d<0?0x159eaa:0xf9c854,ax,d<0?64:65);
      }
      for(const d of [-1,1])ball(M(19.7*d*r,-12.9,23.14),3.5*r,3.58*r,3.65*r,0x32b8ba,ax);
    }
  }
  function body(b,p){
    const {pelvis:pel,chest}=b, D=b._.F.dir,s=plush?1:0;
    const right=unit(D(X)), up=unit(D(Y)), forward=unit(D(Z));
    const along=unit(sub(chest,pel)), norm=unit(cross(along,right)),trans=cross(norm,along);
    const bodyAx=[trans,norm,along];
    const coord=local(lerp(pel,chest,.5),bodyAx);
    coatP={o:project(coord(0,0,0)),ax:bodyAx.map(project)};
    const P=local(pel,bodyAx),C=local(chest,bodyAx);
    // High flank in front of the hips, smooth withers and a deep oval brisket.
    ball(P(0,.6,0),12.25+1.05*s,12.68+.9*s,14.52,coal,bodyAx,2,"coat");
    ball(coord(0,2.22,-2.52),11.26+1.36*s,10.85+1.46*s,27,coal,bodyAx,2,"coat");
    ball(C(0,-.48,-4.21),12.36+1.26*s,14.2+1.19*s,19.93,coal,bodyAx,2,"coat");
    ball(C(0,.43,1.63),12.4+1.23*s,14.6+.64*s,13.45,coal,bodyAx,2,"coat");
    const neck=lerp(chest,b.head,.55);
    tube(C(0,.37,-1.69),neck,12.67+.98*s,coal,2,1.12,1.01,"coat",0,forward);
    tube(lerp(chest,neck,.36),b.head,11.76+.86*s,coal,2,1.11,.83,"coat",0,forward);
    for(const leg of [b.legBL,b.legBR,b.legFL,b.legFR]){
      const {hip,knee,paw,foot}=leg, fore=leg._front,sign=leg._side,group=fore?30+sign:40+sign;
      const F=local(foot,[right,up,forward]);
      const middle=plus(lerp(knee,lerp(hip,paw,.51),.28),forward,fore?-1.04:1.13);
      const top=plus(plus(hip,up,fore?4.54:6.16),right,-sign*(fore?.62:1.2));
      const hock=plus(lerp(paw,middle,.49),forward,fore?-.92:-3.53);
      tube(top,lerp(top,middle,.84),(fore?5.5:6.6)+.76*s,coal,2,fore?1.18:1.37,.85,"coat",0,forward);
      tube(lerp(top,middle,.41),middle,(fore?4.39:5.32)+.55*s,silk,group,1.1,.90,"shin");
      tube(lerp(top,middle,.73),hock,(fore?3.96:4.26)+.65*s,silk,group,1,1.01,"shin");
      tube(lerp(middle,hock,.25),foot,3.95+.57*s,snow,group,1,1.12,"shin");
      ball(F(0,-.63,1.28),4.53+.67*s,4.21+.27*s,6.22+.57*s,snow,[right,up,forward],group,"foot");
    }
    const tail=p.dog.tailPoints.map(a=>b._.F.pt(V(...a)));
    for(let j=1;j<tail.length;j++){
      const f=(j-.5)/(tail.length-1), r=4.45+.63*s+2.23*sin(PI*f)-2.03*smooth(.72,1,f);
      tube(tail[j-1],tail[j],r,coal,8,1.05,1,"tail",f);
    }
  }
  function pattern(x,y,z) {
    // Local coordinates make the lids and coat markings turn with the skull.
    const a=abs(x),s=plush?1:0, right=x>0?1:-1;
    const b=a/(1+.135*s), h=y/(1+.06*s);
    const side=blend(coal,plush?0xcac0be:0xa7a2aa,.75*smooth(8,-8,h));
    const cheek=smooth(1.47,-1.47,h+3.32+.32*(b-11))*smooth(-4,8,z);
    const brow=plush?7.31-.111*(b-7.55)**2:7.68-.191*(b-7.01+.158*h)**2;
    const arch=smooth(-1.37,1.26,brow-h)*smooth(2,10,z);
    const eyeBand=plush?1:smooth(-.54,.99,b-3.63+.14*h-.012*h*h);
    const blaze=plush?0:smooth(.73,-.73,b-1.26+.034*h+.069*max(0,h-4.6)**1.4-.091*max(0,3-h)**1.79)*smooth(14,11,h)*smooth(5,10,z);
    const bib=smooth(-2.10,-5.76,h)*smooth(-8,5,z);
    let c=blend(side,snow,max(blaze,bib,cheek,arch*eyeBand));
    if(!plush && z>7 && b<6.1){
      const stripe=smooth(1.77,.29,abs(b-2.94+.15*h))*smooth(-4.9,-1,h)*smooth(9.7,3.45,h);
      c=blend(c,0x4a4656,stripe*.29);
    }
    c=blend(c,snow,smooth(14.2,21.3,z)*smooth(.7,-2.47,h));
    if(z<6.5 || h>4.63 || h< -4.59 || b>12 || b<2.02)return c;
    // Slightly swept almond aperture. Its upper and lower edges converge at
    // the corners; the pupil can look around without sliding off the face.
    const u=(b-6.51)/3.02, v=(h-(.126-.092*s)*u-.75)/(1.91+.34*s);
    const q=1-u*u;
    if(q<-.11)return c;
    const band=max(0,q), open=headP.open, smile=headP.smile;
    const arc=(.89*smile-.42)*(1-open)*band;
    const l=v-arc, upper=open*(.89*band+.111*sqrt(band)), lower=open*(.90*band+.083*sqrt(band));
    const ink=0x393441;
    const lid=max(l-upper,-l-lower);
    if(lid>.42)return c;
    const rim=(l>0?.227:.019)+.14*(1-open);
    c=blend(c,ink,smooth(rim+.115,rim-.057,lid)*smooth(-.1,.20,q));
    if(lid>0 || open<.15)return c;
    const dx=(u+.057-.135*right*headP.lookX)*1.29,dy=(v-.168-.11*headP.lookY);
    const d=sqrt(dx*dx+dy*dy);
    const iris=blend(0x99ddfa,0x447794,smooth(-.97,.55,dy));
    let eye=blend(0x232334,iris,smooth(.581,.730,d)*smooth(1.19,.96,d));
    eye=blend(eye,0xf6eee9,smooth(1.098,1.204,d));
    const glint=smooth(.275,.11,hypot(dx+right*.275,dy-.271));
    eye=blend(eye,0xfffdfe,.90*glint);
    return blend(c,eye,smooth(-.04,-.20,lid));
  }
  function shade() {
    const pixels=buf.data, H=headP.o, axes=headP.ax;
    const step=1/k,rad=round(k*2.4);
    // Directional soft light with local self-occlusion at fur and limb contacts.
    const v1=w*rad,v2=rad+v1;
    for(let j=0,y=0;y<h;y++)for(let x=0;x<w;x++,j++){
      if(!owner[j])continue;
      const o=objects[owner[j]],z=depth[j];
      const dx=(x-o.cx)*step,dy=(y-o.cy)*step,dz=z-o.z;
      const A=o.A,B=o.B,C=o.C;
      const u=dx*A.x+dy*A.y+dz*A.z,v=dx*B.x+dy*B.y+dz*B.z,f=dx*C.x+dy*C.y+dz*C.z;
      let nx=u*A.x+v*B.x+f*C.x,ny=u*A.y+v*B.y+f*C.y,nz=u*A.z+v*B.z+f*C.z;
      let inv=1/sqrt(nx*nx+ny*ny+nz*nz+.000001);
      nx*=inv;ny*=inv;nz*=inv;
      const shine=o.kind==="nose";
      if(o.group>0&&!shine){
        const soft=o.kind==="tail"||o.kind==="tongue",n=soft?round(k*1.7):max(1,round(k*.84));
        const xx=depth[j-n]-depth[j+n], yy=depth[j-w*n]-depth[j+w*n], z0=2*n*step;
        if(abs(xx)<z0*2.7&&abs(yy)<z0*2.7){
          const k1=1/sqrt(xx*xx+yy*yy+z0*z0),amt=soft?.995:.79;
          nx=(1-amt)*nx+amt*xx*k1;ny=(1-amt)*ny+amt*yy*k1;nz=(1-amt)*nz+amt*z0*k1;
        }
      }
      const edge=1-clamp(nz), diff=clamp(.672-.31*nx-.5*ny+.348*nz);
      let ao=0;
      if(!shine){
        const near=z+1.02;
        ao=clamp((depth[j-rad]-near)*.29)+clamp((depth[j+rad]-near)*.29)+
           clamp((depth[j-v1]-near)*.29)+clamp((depth[j+v1]-near)*.29)+
           clamp((depth[j-v2]-near)*.25)+clamp((depth[j-2*v2]-z-3.2)*.14);
      }
      let c=o.col;
      switch(o.kind){
        case "face":{
          const ax=(x+.5-x0)*step-H.x,ay=(y+.5-y0)*step-H.y,az=z-H.z;
          c=pattern(ax*axes[0].x+ay*axes[0].y+az*axes[0].z,
            ax*axes[1].x+ay*axes[1].y+az*axes[1].z,ax*axes[2].x+ay*axes[2].y+az*axes[2].z);
          break;
        }
        case "coat":{
          const ax=(x+.5-x0)*step-coatP.o.x,ay=(y+.5-y0)*step-coatP.o.y,az=z-coatP.o.z;
          const b=coatP.ax[1],c0=coatP.ax[2];
          const across=ax*b.x+ay*b.y+az*b.z;
          const along=ax*c0.x+ay*c0.y+az*c0.z;
          const under=across-.024*max(0,along-6)**2-.085*max(0,along-23)**2;
          c=blend(snow,blend(plush?0xaaa3aa:0x918f9c,coal,smooth(-2,12,across)),smooth(-7.6,4.48,under));
          break;
        }
        case "ball":c=blend(0xe7606b,0xfff4ca,smooth(.112,.047,abs(v-.39*cos(u*3.1))));break;
        case "shin":case "foot":c=snow;break;
        case "ear":{
          const q=o.param,dx=(x+.5-x0)*step-q.o.x,dy=(y+.5-y0)*step-q.o.y,dz=z-q.o.z;
          const [a,b,e]=q.ax,xx=dx*a.x+dy*a.y+dz*a.z,yy=dx*b.x+dy*b.y+dz*b.z,zz=dx*e.x+dy*e.y+dz*e.z;
          const dist=abs(xx)+.127*yy+.014*yy*yy+.043*min(0,yy-5)**2;
          const lining=smooth(.64,1.72,zz+.005*yy*yy)*smooth(.01,3.56,yy)*smooth(13.82,10.92,yy);
          c=blend(coal,blend(0xdabeba,0xffedde,smooth(1.68,4.31,zz)),lining*smooth(5.93,4.02,dist));
          break;
        }
        case "tail":{
          const t=o.param+f*o.rz/49.28;
          c=blend(coal,snow,smooth(.33,.96,t+.17*ny));
          break;
        }
        case "nose":c=blend(0x292330,0x514751,clamp(.5-.64*ny-.14*nx));break;
        case "muzzle":c=snow;break;
        case "tongue":c=0xfc8c83;break;
        case "mouth":c=0x593c42;break;
      }
      // Broad value groups keep the chest, legs and cheeks readable at 80 px.
      let light=shine?1:(.712+.30*diff)*(1-.023*ao);
      const bounce=shine?0:edge*edge*(.4+.6*diff)*9;

      const i=j*4;
      pixels[i]=(c>>16)*light+bounce;
      pixels[i+1]=(c>>8&255)*light+bounce*.85;
      pixels[i+2]=(c&255)*(light+.03*(1-diff))+bounce*.82;
      pixels[i+3]=255;
    }
    gc.putImageData(buf,0,0);
  }
  function shadow(g,p,rx,ry,alpha){
    const o=project(V(p.x,0,p.z));
    g.save();g.translate(o.x,o.y);g.scale(rx,ry);
    const gradient=g.createRadialGradient(0,0,0,0,0,1);
    gradient.addColorStop(0,"rgba(45,22,28,"+alpha+")");
    gradient.addColorStop(1,"rgba(45,22,28,0)");
    g.fillStyle=gradient;g.fillRect(-1,-1,2,2);g.restore();
  }
  function draw(g,p,res=0){
    const m=g.getTransform();
    const display=hypot(m.a,m.b);
    // Oversample tiny desktop sizes. Larger interactive views are bounded.
    begin(res||min(4,max(2.25,ceil(display*1.28*2)*.5)));
    const b=CatRig.solve(p);
    plush=p.dog.style===1;coal=plush?0x9592a0:0x706f7c;
    body(b,p);head(b,p);shade();
    shadow(g,b.pelvis,28,9,.16);shadow(g,b.chest,24,8,.14);
    for(const leg of [b.legBL,b.legBR,b.legFL,b.legFR])
      if(leg.foot.y<12)shadow(g,leg.foot,11,4,.27*clamp(1.55-.13*leg.foot.y));
    g.save();
    g.imageSmoothingEnabled=true;g.imageSmoothingQuality="high";
    g.drawImage(cvs,-x0/k,-y0/k,w/k,h/k);
    g.restore();
  }
  window.HuskyModel={draw};
})();


