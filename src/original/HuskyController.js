// Mouse, tray and idle actions share a single clock. A step is sampled in
// device-independent pixels. Presentation and state are independent of DPI.
(() => {
  "use strict";
  const {min,max,abs,exp,PI,sin,cos,hypot,atan2}=Math,TAU=2*PI;
  const clamp=(v,a,b)=>max(a,min(v,b)),mix=(a,b,u)=>a+(b-a)*u;
  function ramp(a,b,t){const u=clamp((t-a)/(b-a),0,1);return u*u*(3-2*u);}
  const {wrap}=CatPose;
  const choose=["paw","paw","fetch","tug","jump","lick"];
  const gait={walk:0,trot:.52,run:1};
  const turns={sit:.42,sleep:.21,lie:.58,howl:.91,tilt:.15,pant:.33,lick:.32,shake:.36,
               wag:.61,stretch:.91,bow:.71,tug:.72,paw:.88,play:.71,sniff:1.02,dig:.94,
               fetch:.86,jump:.63,idle:.37,walk:1.16,trot:1.24,run:1.32,
               give:.34,yawn:.66,spin:.30};
  const rest=["tilt","sniff","sit","lie","yawn","sleep"];
  const settling=new Set(["sit","lie","yawn","sleep"]);
  // Match the rendered toy centre. HuskyModel uses unit head axes, while
  // CatRig.hp includes its own head scale (and any pose stretch).
  function heldToy(b,style,fetch){
    const {y,z}=b.headAxes;
    const up=fetch?-13.5:-12.9;
    const forward=fetch?(style===1?27:28.9):(style===1?24.7:26.6);
    return b._.hp(0,up/hypot(y.x,y.y,y.z),forward/hypot(z.x,z.y,z.z));
  }
  function blend(a,b,k){
    if(k>=1)return b;
    const {dog:from,...aa}=a,{dog:to,...bb}=b;
    const p=CatPose.lerp(aa,bb,k);
    p.dog={...to};
    for(const key of ["tongue","howl","lick","ball","rope"])
      p.dog[key]=mix(from[key]||0,to[key]||0,k);
    p.dog.tailPoints=to.tailPoints.map((v,i)=>v.map((x,j)=>mix(from.tailPoints[i][j],x,k)));
    return p;
  }
  function create(){
    let last,px,py,x,y,yaw,heading,speed=0,stepPhase=0,act=null,side=-1,previous=null,
        handoff=null,restAt=0,index=0,round=0,face=1,fastAt=-20,pace=0,travel=0,
        motion=0,pending=0,tailSide=1;
    function step(o){
      const t=o.time,zoom=o.zoom,init=last===undefined,dt=init?.016:clamp(t-last,.001,.075);
      const dx=init?0:o.x-px,dy=init?0:o.y-py,dist=hypot(dx,dy);
      const ease=(a,b,k)=>mix(a,b,1-exp(-dt*k));
      last=t;px=o.x;py=o.y;
      if(init) {
        face=px<105*zoom?-1:1;
        heading=yaw=.48*face;tailSide=-face;restAt=t+1.15;
      }
      const raw=min(1450,dist/(zoom*dt));
      speed=ease(speed,raw,raw>speed?12:8.2);
      if(speed>305)fastAt=t;
      if(dist>.12){
        travel=dx*travel<0?dx:clamp(travel+dx,-124,124);
        if(abs(travel)>12*zoom)face=travel>0?1:-1;
        const bearing=atan2(dx,dy*.74);
        heading=wrap(heading+wrap(bearing-heading)*(1-exp(-dt*23)));
      }
      if(px<72*zoom)face=-1;
      if(px>o.width-72*zoom)face=1;
      function transition(duration){
        handoff=previous?{pose:previous,at:t,duration}:null;
      }
      function begin(name,source){
        if(!Object.hasOwn(HuskyDurations,name))return;
        if(act && source==="button" && name===act.name && name!=="paw" && t-act.at<.21)return;
        if(act || (handoff && source!=="rest") || (speed>65 && name!=="paw")){
          const paw=name==="paw"&&source==="button";
          transition(paw && (!previous || previous.chest.y>22)?.052:.16);
        }
        if(name==="paw" || name==="tilt" || name==="give")side=-side;
        act={name,at:t,duration:name==="paw"&&source==="button"?.174:HuskyDurations[name],source,hit:false};
      }
      const input=dist>.1||o.press||o.wheel||o.drag||o.busy||o.demo;
      if(input){
        if(index>0)round++;
        index=0;restAt=t+1.12;
      }
      if(act && (act.source==="rest" && input ||
          act.source==="drag" && !o.drag ||
          act.source==="button" && dist>6*zoom && act.name!=="paw" && act.name!=="tug" ||
          act.source==="demo" && dist>30*zoom)){
        transition(.18);act=null;
      }
      if(act && t-act.at>=act.duration && !(act.name==="sleep"&&act.source==="rest")){
        if(act.source==="rest" && settling.has(act.name)) {
          transition(.63);restAt=t;
        }
        else if(act.source==="rest")restAt=t+.32;
        else restAt=t+1.15;
        act=null;
      }
      if(o.demo || o.press>1 || o.wheel)pending=0;
      if(o.press===1 && choose[o.toy||0]==="paw")pending=min(8,pending+1);
      if(o.demo)begin(o.demo,"demo");
      else if(pending){
        if(!act || act.name!=="paw" || act.hit){pending--;begin("paw","button");}
      }
      else if(o.press===1)begin(choose[o.toy]||"paw","button");
      else if(o.press===2)begin("bow","button");
      else if(o.press===3)begin("howl","button");
      else if(o.wheel)begin(o.wheel>0?"shake":"dig","button");
      else if(o.drag && !act)begin(o.toy===2 || o.toy===3?"tug":"play","drag");
      else if(!act && t>=restAt && !input && speed<6) {
        let name=rest[index]||"sleep";
        if(index===0)name=t-fastAt<3.7?"pant":["tilt","wag","lick","bow"][round%4];
        if(index===1 && round%2)name="stretch";
        index++;begin(name,"rest");
      }
      const name=act?act.name:"";
      let u=act?clamp((t-act.at)/act.duration,0,1):0;
      if(name==="paw" && !act.hit)u=min(u,.32);
      const fade=name==="paw"?.16:min(.24,(name==="sleep"?.65:.32)/(act?act.duration:1));
      const keep=act && act.source==="rest" && settling.has(name);
      // From sitting all the way to sleep, blend one resting pose directly
      // into the next. Don't stand up again between lying down and yawning.
      const weight=keep&&name!=="sit"?1:ramp(0,fade,u)*(keep?1:1-ramp(1-fade,1,u));
      motion=ease(motion,ramp(4,57,speed),17);
      const isGait=Object.hasOwn(gait,name);
      const basePace=ramp(46,245,speed);
      pace=ease(pace,basePace,11);
      const stride=isGait?mix(pace,gait[name],weight):pace;
      const moving=isGait?max(motion,weight):motion*(1-weight);
      const units=34+21*ramp(.04,.48,stride)+34*ramp(.61,1,stride);
      const cadence=isGait?1.45+1.28*stride:clamp(speed/units,1.05,3.26);
      stepPhase+=dt*TAU*cadence*moving;
      let target=face*.44;
      if(act)target=face*(turns[name]??.44);
      const swat=name==="paw" && act.source==="button";
      if(swat)target=.53*face;
      if(motion>.08 && (!act || (act.source!=="demo" && name!=="sleep")))
        target+=wrap(heading-target)*motion*(swat?1:1-.88*weight);
      const change=clamp(wrap(target-yaw),-1.5,1.5);
      yaw=wrap(yaw+clamp(change*(1-exp(-dt*9.7)),-.30,.30));
      const turn=clamp(change*.88,-1,1);
      tailSide=ease(tailSide,-face,4.2);
      const style=o.style===1?1:0;
      let p=HuskyPose({time:t,beat:stepPhase,walk:motion,run:pace,turn,tailSide,style,
        action:name,weight,phase:u,side},yaw);
      // A running dog can tap with one forepaw without stopping the rest of
      // the stride or bouncing the tail from trailing to upright and back.
      if(swat && motion>.02){
        const movingPose=HuskyPose({time:t,beat:stepPhase,walk:motion,run:pace,turn,tailSide,style},yaw);
        const key=side>0?"legFL":"legFR", hand=p[key];
        const trail=movingPose.dog.tailPoints;
        p=blend(p,movingPose,.56*motion);
        p[key]=hand;
        p.dog.tailPoints=trail;
      }
      p.dog.ball=name==="fetch"?ramp(.24,.36,u)*(1-ramp(.79,.93,u)):0;
      p.dog.rope=name==="tug"?weight:0;
      if(handoff){
        const k=ramp(0,handoff.duration,t-handoff.at);
        p=blend(handoff.pose,p,k);
        if(k>=1)handoff=null;
      }
      previous=p;
      // The body follows with some inertia, but the planted paw and muzzle
      // meet the actual hotspot at the contact frame. Do not snap the body
      // all the way back to the controller's original anchor on release.
      // At high speed the follower already trails the pointer by its filter
      // delay. Compensate so a running dog needn't teleport to tap the dot.
      const reach=42+(swat?motion:moving)*(12-23*pace);
      const tx=px-zoom*reach*sin(yaw),ty=py-zoom*(5+12*cos(yaw));
      if(init || hypot(x-tx,y-ty)>390*zoom){x=tx;y=ty;}
      x=ease(x,tx,10+8*pace);y=ease(y,ty,10+8*pace);
      let hit=0,alignment=0;
      if(name==="paw" || name==="fetch" || name==="tug"){
        const b=CatRig.solve(p);
        const paw=name==="paw",fetch=name==="fetch";
        const contact=paw?.32:fetch?.31:.24;
        const q=CatRig.project(paw?(side>0?b.legFL.foot:b.legFR.foot):heldToy(b,style,fetch));
        const a=ramp(swat?-.13:0,contact,u)*(1-ramp(fetch?.40:.53,fetch?.76:.98,u));
        alignment=a;
        x=mix(x,px-q.x*zoom,a);y=mix(y,py-q.y*zoom,a);
        if(!act.hit && u>=contact){act.hit=true;hit=paw?(side>0?1:2):0;}
      }
      const margin=(n,total)=>min(n*zoom,total*.5);
      const mx=margin(64-42*alignment,o.width);
      x=clamp(x,mx,o.width-mx);
      y=clamp(y,margin(93-37*alignment,o.height),o.height-margin(26-16*alignment,o.height));
      const state=name || (moving>.16?(stride>.77?"run":stride>.26?"trot":"walk"):"idle");
      return {x,y,state,hit,pose:p};
    }
    return {step};
  }
  window.HuskyController={create};
  if(typeof document==="undefined")return;
  const canvas=document.createElement("canvas"),g=canvas.getContext("2d");
  let ctrl;
  function render(px,py,width,height,dpi,zoom,size,press,wheel,reset,time,drag,busy,demo,toy,style=0){
    if(reset||!ctrl)ctrl=create();
    const t=time<0?performance.now()/1000:time/1000;
    const frame=ctrl.step({x:px/dpi,y:py/dpi,width:width/dpi,height:height/dpi,
      zoom,time:t,press,wheel,drag,busy,demo,toy,style});
    const ox=Math.round(frame.x*dpi-size*.5),oy=Math.round(frame.y*dpi-size*.69);
    if(canvas.width!==size)canvas.width=canvas.height=size;
    g.resetTransform();g.clearRect(0,0,size,size);
    g.save();g.setTransform(zoom*dpi,0,0,zoom*dpi,frame.x*dpi-ox,frame.y*dpi-oy);
    HuskyModel.draw(g,frame.pose);
    g.restore();
    return [ox,oy,frame.state,frame.hit,0,"","",canvas.toDataURL().split(",")[1]].join("|");
  }
  window.paintHusky=render;
})();
