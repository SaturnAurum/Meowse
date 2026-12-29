// Petting in model space: solve walking anatomy first, then orbit the camera.
// Only the pet view installs this adapter. Normal desktop poses do not use it.
(() => {
  "use strict";
  const {sin,cos,abs,hypot,min,max,exp,PI,floor}=Math;
  const clip=(x,a=0,b=1)=>max(a,min(b,x)), mix=(a,b,t)=>a+(b-a)*t;
  const smooth=x=>(x=clip(x),x*x*(3-2*x));
  const limbs=["","legFL","legFR","legBL","legBR"];
  const zones=["head","ear","cheek","chin","chest","back","belly","paw","tail","base"];
  const good={head:.94,cheek:1,chin:1,ear:.61,back:.63,chest:.76};
  const dot=(a,b)=>a.x*b.x+a.y*b.y+a.z*b.z;
  const delta=(a,b)=>({x:a.x-b.x,y:a.y-b.y,z:a.z-b.z});
  const dist=(a,b)=>hypot(a.x-b.x,a.y-b.y,a.z-b.z);
  const pos=(p,a)=>dot(p,a)/max(.001,dot(a,a));
  const wrap=x=>Math.atan2(sin(x),cos(x));
  function init(s){
    const power={};
    for(const name of [...zones,"earL","earR","cheekL","cheekR",...limbs])power[name]=0;
    Object.assign(s,{zone:"",power,side:1,limb:"",dirX:0,dirY:0,warn:0,love:0,paw:0,
      supine:0,rollTo:0,yaw:-.18,goal:-.18,tilt:0,tiltTo:0,orbit:false,previous:null,
      cue:"",nextVoice:0,purrAt:0,purring:false,voiceOpen:0,syllable:-9,
      goodAt:-9,quietUntil:-1,swipes:[],strokeId:0,reflex:0,lastZone:"",ready:false});
    s.orbitBones=b=>orbit(s,b);
    s.bindSurface=data=>{s.surface=data;};
    s.fur=g=>fur(s,g);
    s.pads=pixels=>pads(s,pixels);
  }
  function orbit(s,b){
    const roll=s.supine*1.40, cr=cos(roll),sr=sin(roll);
    const pitch=s.tilt+.16-.28*s.supine-CatRig.ELEVATION;
    const cy=cos(s.yaw),sy=sin(s.yaw),cp=cos(pitch),sp=sin(pitch);
    function vec(v){
      const x=v.x*cr-v.y*sr,y=v.y*cr+v.x*sr,z=v.z*cy-x*sy;
      return {x:x*cy+v.z*sy,y:y*cp-z*sp,z:z*cp+y*sp};
    }
    function point(v){return vec({x:v.x,y:v.y-40,z:v.z-2});}
    const {hp,F}=b._;
    const {dir,pt,vec:vector}=F;
    F.dir=v=>vec(dir(v));F.vec=v=>vec(vector(v));F.pt=v=>point(pt(v));
    b._.hp=(x,y,z)=>point(hp(x,y,z));
    b._.back=vec(b._.back);
    for(const name of ["mid","neckCtl"]) b._[name]=point(b._[name]);
    for(const name of ["head","chest","pelvis","neck","spine","root"])b[name]=point(b[name]);
    for(const name of ["x","y","z"])b.headAxes[name]=vec(b.headAxes[name]);
    for(const name of ["earL","earR"])for(const k of ["base","tip"])b[name][k]=point(b[name][k]);
    for(const name of limbs.slice(1))for(const k of ["hip","knee","paw","foot","toe","floor"])
      b[name][k]=point(b[name][k]);
    b.tail=b.tail.map((pt,i)=>b["tail"+i]=point(pt));
  }
  // Use the very same visible surface that received its coat pigment. A
  // paw in front of the face cannot be mistaken for a cheek behind it.
  function pick(s,x,y){
    const {s:m,h,bones:b,scale,width,height,ox,oy,owner,depth,gap}=s.surface;
    const col=floor((x-ox)*scale),row=floor((y-oy)*scale);
    if(col<0||row<0||col>=width||row>=height)return null;
    const i=row*width+col,j=owner[i],d=depth[i];
    if(j===255||gap[i]>2.5||!Number.isFinite(d))return null;
    const id=m.part[j],p={x,y:d*h.SE-y*h.CE,z:d*h.CE+y*h.SE};
    let zone="",limb="",side=dot(delta(p,b.pelvis),b._.F.dir({x:1,y:0,z:0}))>=0?1:-1;
    if(id===h.EARL||id===h.EARR){
      zone="ear";side=id===h.EARL?1:-1;
    }else if(id===h.SKULL){
      const a=delta(p,b.head),X=pos(a,b.headAxes.x),Y=pos(a,b.headAxes.y),Z=pos(a,b.headAxes.z);
      side=X>0?1:-1;
      if(Y< -8.2&&Z>1.1&&abs(X)<16.7)zone="chin";
      else if(Y<5.9&&abs(X)>8.6&&Z> -6)zone="cheek";
      else zone="head";
    }else if(id===h.TAIL){
      zone=dist(p,b.tail[0])<10.5?"base":"tail";
    }else if(id>=1&&id<=4){
      limb=limbs[id];side=b[limb]._side;
      if(dist(p,b[limb].foot)<11.4||dist(p,b[limb].toe)<10)zone="paw";
      else {zone=b[limb]._front?"chest":"back";limb="";}
    }else{
      const dv=delta(p,b.pelvis),axis=delta(b.chest,b.pelvis);
      const t=pos(dv,axis),back=dot(dv,b._.back);
      if(dist(p,b.tail[0])<12)zone="base";
      else if(back>1.5)zone="back";
      else if(t>.52)zone="chest";
      else zone="belly";
    }
    return {x,y,d,id,side,limb,zone};
  }

  function stopPurr(s){
    if(s.purring){s.purring=false;s.cue="stop";}
  }
  function call(s,name,t){
    if(t<s.nextVoice)return;
    s.cue=name;s.purring=false;s.purrAt=t+.81;
    s.nextVoice=t+(name==="question"?2.8:2.15);
    s.syllable=name==="trill"?-10:t;
  }
  function touch(s,q,x,y,dx,dy,t,tap,held){
    const distance=hypot(dx,dy);
    if(!q || (!tap && (distance<.24||distance>36)))return;
    const {zone,side,limb}=q;
    const pleasant=good[zone]||0, strength=(tap?.74:min(.94,.12+distance*.11))*(held?1.14:1);
    s.zone=zone;s.side=side;s.limb=limb;s.touched=t;
    if(distance>.1){
      s.dirX=dx/distance*cos(s.yaw);s.dirY=-dy/distance;
    }
    const excite=key=>s.power[key]=min(1,s.power[key]+strength);
    excite(zone);
    if(zone==="cheek"||zone==="ear")excite(zone+(side>0?"L":"R"));
    if(limb)excite(limb);
    s.paw=s.power.paw;
    if(pleasant){
      if(t>s.quietUntil){
        const first=t-s.goodAt>1.12;
        s.goodAt=t;s.love=clip(s.love+pleasant*(tap?.22:.011*min(distance,10)+.007));
        if(first || (tap && s.love<.55))call(s,zone==="chin"||zone==="cheek"||zone==="ear"?"trill":"mew",t);
        if(t>s.emitted+.51 && s.love>.12){
          s.emitted=t;
          if(s.hearts.length===3)s.hearts.shift();
          const crown=zone==="head"||zone==="cheek"||zone==="chin"||zone==="ear";
          s.hearts.push({x:s.x+(crown?side*8*s.scale:0),y:s.y-(crown?14*s.scale:0),t,drift:9*sin(13*t)});
        }
      }
    }else{
      s.love*=.48;s.goodAt=-10;s.hearts.length=0;
      s.reflex=clip(s.reflex+strength*(zone==="base"?.38:.61));
      s.warn=max(s.warn,.23+.77*s.reflex);
      stopPurr(s);
      if(s.reflex>.32||tap)call(s,"question",t);
      if(s.reflex>.75)s.quietUntil=t+.94;
    }
    const ux=distance>.05?dx/distance:.12,uy=distance>.05?dy/distance:1;
    // A short history of separate contacts lets the coat spring back along
    // the path, while the next tuft is already bending under the fingers.
    if(s.swipes.length>=10)s.swipes.shift();
    s.swipes.push({...q,t,ux,uy,strength,id:q.id,seed:++s.strokeId});
  }

  // Lay the small paw beans on the visible tips. The sole normal turns
  // with the legs, so pads disappear behind the foot during rotation.
  function pads(s,pixels){
    if(s.supine<.1)return;
    const {s:m,h,bones:b,width,height,ox,oy,scale,owner,depth}=s.surface;
    const X=b._.F.dir(h.V(1,0,0)),Y=b._.F.dir(h.V(0,1,0)),Z=b._.F.dir(h.V(0,0,1));
    const show=smooth((h.project(Z).depth-.12)/.55)*smooth((s.supine-.1)/.77);
    if(show<.01)return;
    const spots=[[-2.39,1.02,.73,1.04],[-.86,2.2,.75,1.12],[.86,2.2,.75,1.12],[2.39,1.02,.73,1.04],
      [0,-.74,1.74,1.53],[-1.31,-1.52,.96,.96],[1.31,-1.52,.96,.96]];
    for(let part=1;part<=4;part++){
      const foot=b[limbs[part]].foot,center=h.project(foot),r=8;
      const xmin=max(0,floor((center.x-ox-r)*scale)),xmax=min(width,(center.x-ox+r)*scale);
      const ymin=max(0,floor((center.y-oy-r)*scale)),ymax=min(height,(center.y-oy+r)*scale);
      for(let y=ymin;y<ymax;y++)for(let x=xmin;x<xmax;x++){
        const i=y*width+x;
        if(m.part[owner[i]]!==part)continue;
        const dy=oy+(y+.5)/scale;
        const d=delta(h.V(ox+(x+.5)/scale,depth[i]*h.SE-dy*h.CE,depth[i]*h.CE+dy*h.SE),foot);
        if(dot(d,Z)<1)continue;
        const a=dot(d,X),v=dot(d,Y);
        let q=2;
        for(const [u,b,w,h] of spots)q=min(q,((a-u)/w)**2+((v-b)/h)**2);
        if(q>1.32)continue;
        const off=4*i,k=show*smooth((1.32-q)/.55),shine=1-.112*q;
        pixels[off]=mix(pixels[off],245*shine,k);
        pixels[off+1]=mix(pixels[off+1],151*shine,k);
        pixels[off+2]=mix(pixels[off+2],156*shine,k);
        pixels[off+3]=max(pixels[off+3],255*k);
      }
    }
  }
  function fur(s,g){
    const {s:m,width,height,ox,oy,scale,owner,depth}=s.surface;
    // Individual ribbons lean in the stroke direction and relax past their
    // resting angle. Only fibres on the exposed side of this limb can move.
    const now=s.t;
    for(const a of s.swipes){
      const age=(now-a.t)/.47;
      const k=(1-age)**2*(.55+.45*a.strength);
      if(k<.007)continue;
      const stretch=cos(3.9*age), rx=7.4, ry=8.7;
      g.save();g.lineCap="round";
      const u=a.ux,v=a.uy;
      for(let pass=0;pass<2;pass++){
        g.beginPath();
        for(let j=0;j<32;j++){
          const r=Math.sqrt((j+.5)/32), phi=j*2.39996+1.71*(a.seed%6);
          const offset=r*rx*cos(phi), d=r*ry*sin(phi);
          const x=a.x+offset*v+d*u, y=a.y-offset*u+d*v;
          const c=floor((x-ox)*scale),l=floor((y-oy)*scale);
          if(c<0||c>=width||l<0||l>=height)continue;
          const z=c+l*width;
          if(m.part[owner[z]]!==a.id||abs(depth[z]-a.d)>7.4)continue;
          const len=(1-r*.68)*(2.8+2.9*stretch);
          const bend=(.81+.39*sin(20*j))*(offset*.17+stretch);
          const ox1=pass?.25*v:0,oy1=pass?-.25*u:0;
          g.moveTo(x+ox1,y+oy1);
          g.quadraticCurveTo(x+ox1+u*len*.48,y+oy1+v*len*.48,x+ox1+u*len+v*bend,y+oy1+v*len-u*bend);
        }
        g.lineWidth=pass?.44:.69;
        g.strokeStyle=pass?"rgba(255,246,221,"+(.46*k)+")":"rgba(68,42,39,"+(.21*k)+")";g.stroke();
      }
      g.restore();
    }
  }

  function paint(g,s,o){
    if(!s.power)init(s);
    const {side,x,y,t,dt,orbit,wheel,flip,home,held,tap}=o;
    const zoom=s.scale*1.37, cx=side*.5,cy=side*.50;
    const dx=s.ready?(x-s.x)/zoom:0,dy=s.ready?(y-s.y)/zoom:0;
    s.x=x;s.y=y;s.ready=true;s.cue="";
    if(home||flip){
      s.rollTo=home?0:1-s.rollTo;
      s.goal=s.yaw+wrap((s.rollTo?0:-.18)-s.yaw);s.tiltTo=0;
    }else if(orbit&&s.orbit){
      s.goal+=clip(dx,-26,26)*.031;
      s.tiltTo=clip(s.tiltTo+clip(dy,-26,26)*.026,-1.53,1.34);
    }else if(wheel)s.goal+=wheel*PI/12;
    s.orbit=orbit;
    s.yaw=mix(s.yaw,s.goal,1-exp(-dt*(orbit?31:18)));
    s.tilt=mix(s.tilt,s.tiltTo,1-exp(-dt*20));
    s.supine=mix(s.supine,s.rollTo,1-exp(-dt*7.9));
    const moving=orbit||wheel||flip||home||abs(s.goal-s.yaw)>.018||
      abs(s.tiltTo-s.tilt)>.02||abs(s.supine-s.rollTo)>.025;
    if(moving){
      s.swipes.length=0;s.hearts.length=0;s.goodAt=-10;s.previous=null;
      stopPurr(s);
    }
    s.swipes=s.swipes.filter(a=>t-a.t<.47);
    for(const name in s.power)s.power[name]*=exp(-dt*(moving?16:4.45));
    s.warn*=exp(-dt*3.7);s.reflex*=exp(-dt*1.72);
    s.love*=exp(-dt*(t-s.goodAt<.55?.23:1.78));
    s.paw=s.power.paw;
    s.voiceOpen=max(0,sin(PI*clip((t-s.syllable)/.388)))*.8;
    s.pressure=max(...zones.map(z=>s.power[z]));
    const p=CatTouchPose(s,t);p.petView=s;
    g.save();g.setTransform(zoom,0,0,zoom,cx,cy);
    CatRig.draw(g,p,{x:0,y:0,scale:1,shadow:false,outline:false,fx:false});g.restore();
    const ax=(x-cx)/zoom,ay=(y-cy)/zoom;
    const within=x>=0&&y>=0&&x<side&&y<side;
    const contact=within&&!moving&&g.getImageData(floor(x),floor(y),1,1).data[3]>155?pick(s,ax,ay):null;
    s.on=!!contact;s.hover=contact?contact.zone:"";
    if(contact&&(tap||s.previous))touch(s,contact,ax,ay,dx,dy,t,!!tap,!!held);
    s.previous=contact;
    if(s.purring&&t-s.goodAt>.72)stopPurr(s);
    if(!s.cue&&!s.purring&&s.love>.42&&t-s.goodAt<.28&&t>s.purrAt&&t>s.quietUntil){
      s.cue="purr";s.purring=true;
    }
    return s.cue;
  }
  window.CatTouch={paint,pick,zones};
})();

