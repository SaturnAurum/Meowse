// Additional poses in the same local, articulated skeleton space as the desktop rig.
(() => {
  "use strict";
  const {ss, bump, win, mix, clamp, TAU} = CatClips.tools;
  const {make, lerp} = CatPose;
  const {sin,cos,PI} = Math;
  const toyAction = ["", "", "knead", "swipe", "clap", "snack"];
  const seconds = {tap:.18, loaf:3.9, wiggle:2.5, pounce:.92, knead:1.53, swipe:1.04, clap:1.06, snack:1.58, wash:2.6, scratch:2.6};
  const touches = {
    tap:[.17], pounce:[.55], knead:[.27,.47,.67,.87], swipe:[.26,.51,.76], clap:[.48], snack:[.46,.66]
  };
  function loaf(t) {
    const breath = .55+.55*sin(2.38*t), blink = bump((t/4)%1,.61,.063);
    return make({
      pelvis:{y:13+breath*.6,z:-11}, chest:{y:14+breath,z:10},
      head:{y:36+breath,z:19,yaw:.19*sin(1.3*t), roll:.045*cos(1.6*t),pitch:.06},
      earL:{splay:.09+.26*bump((t/3)%1,.2,.042)}, earR:{splay:.09},
      legFL:{x:5,y:4,z:9,curl:1}, legFR:{x:-5,y:4,z:9,curl:1},
      legBL:{x:10,y:2,z:-5,curl:1}, legBR:{x:-10,y:2,z:-5,curl:1},
      tail:{side:1.56,lift:-.12,curlSide:2.45+.1*sin(t*2),curlUp:.06,ground:1},
      eyes:{open:(.62+.14*cos(t*2))*(1-blink),happy:.25}, shadow:{scale:.94}
    });
  }
  function stalk(t,strength=1) {
    const beat=TAU*t*3.75, w=sin(beat)*strength;
    // Opposing hock loads. The shoulders and muzzle stay nearly stationary.
    return make({
      pelvis:{x:6.3*w,y:24+2*w*w,z:-17,roll:-.19*w},
      chest:{x:-w,y:13.6+.8*w*w,z:14,roll:.052*w},
      head:{x:-.45*w,y:33+cos(beat*2)*.5,z:28,pitch:.1,roll:.017*w},
      legFL:{x:11,z:26},legFR:{x:-11,z:26},
      legBL:{x:13,y:Math.max(0,-4*w),z:-16+3*w,curl:.3},
      legBR:{x:-13,y:Math.max(0,4*w),z:-16-3*w,curl:.3},
      tail:{lift:.24+.15*w,side:-.33*w,curlUp:.33,curlSide:.85*sin(beat-1.1)*strength,wave:.13,phase:-beat},
      earL:{splay:.21,pitch:.22},earR:{splay:.21,pitch:.22},eyes:{open:1.17,lookY:-.45}
    });
  }
  function pounce(t) {
    const u=clamp((t-.26)/.29), air=4*u*(1-u), land=ss(.44,.55,t)*(1-ss(.66,.91,t));
    const launch=ss(.25,.43,t), push=ss(.32,.5,t);
    const p=stalk(t*1.52,1-launch);
    p.root.y=23*air; p.shadow.scale=1-.35*air;p.shadow.alpha=1-.55*air;
    p.chest.y+=14*air-2*land;p.pelvis.y+=3*air-10*land;
    p.head.y+=14*air-3*land;p.head.pitch+=.21*push;
    // The ears trail the jump, then flick back up as weight transfers forward.
    p.earL.pitch+=.32*air-.15*land;p.earR.pitch+=.27*air-.13*land;
    p.root.squash=1-.085*land+.043*air;
    p.tail.lift+=.48*push; p.tail.curlUp+=.45*land;
    for(const sign of [-1,1]){
      const arm=sign>0?p.legFL:p.legFR, leg=sign>0?p.legBL:p.legBR;
      arm.x=sign*(11-6*push);arm.z+=15*launch;arm.y=9*air;
      leg.z+=-15*air+6*land;leg.y+=3*air;
    }
    p.eyes.open=1.19-.93*bump(t,.575,.066);
    return p;
  }
  function knead(t) {
    const a=(t-.27)*PI/.20, w=cos(a);
    const p=make({
      pelvis:{y:18,z:-12}, chest:{x:2*w,y:21-2*w*w,z:12,roll:-.105*w},
      head:{x:2*w,y:42-3*w*w,z:20,pitch:.22,roll:-.08*w},
      legBL:{x:13,z:-5},legBR:{x:-13,z:-5},
      tail:{lift:.16,side:1.24,curlSide:1.28+.3*sin(a*.39),curlUp:.04},
      eyes:{open:.15,happy:.93},fx:{hearts:win(t,.17,.96,.14),phase:t}
    });
    for(const sign of [-1,1]){
      const up=(1-w*sign)*.5;
      Object.assign(sign>0?p.legFL:p.legFR,{x:sign*6.7,y:13*up,z:32-10*up,curl:.89*up});
    }
    return p;
  }
  function swipe(t) {
    const p=make({
      pelvis:{y:17,z:-11},chest:{y:28,z:10},head:{y:51,z:16,pitch:.24},
      legBL:{x:13,z:-10},legBR:{x:-13,z:-10},
      tail:{side:.42*sin(13*t),lift:.75,curlUp:.8,curlSide:.5*cos(13*t)},
      eyes:{open:1.1,lookY:-.5}
    });
    for(let i=0;i<3;i++){
      const sign=i===1?-1:1, s=t-touches.swipe[i];
      const up=win(s,-.208,0,.096), reach=win(s,-.11,.157,.082);
      const rake=win(s,-.111,.119,.082);
      const arm=sign===1?p.legFL:p.legFR;
      arm.x+=sign*(14*up-11*ss(-.044,.045,s)*reach);
      arm.y+=36*up+6*reach;arm.z+=20*reach;
      arm.curl=up*.88;
      p.chest.x+=sign*(4*rake-3*up);p.chest.roll+=sign*(.23*up-.16*rake);
      p.head.x+=sign*4*rake;p.head.roll-=sign*.18*up;
      p.head.y-=10*rake;p.chest.y-=7*rake;
    }
    return p;
  }
  function clap(t) {
    const rise=win(t,.06,.92,.3), close=win(t,.33,.7,.14), jump=win(t,.22,.68,.22);
    const p=make({
      pelvis:{y:16+7*rise,z:-6},chest:{y:27+14*rise,z:6-8*rise},
      head:{y:51+13*rise,z:12-10*rise,pitch:-.35*rise+.47*close,roll:.09*sin(7*t)},
      legBL:{x:11,z:-5},legBR:{x:-11,z:-5},eyes:{lookY:1-rise*close,open:1.2-.99*bump(t,.53,.10)},
      tail:{lift:.08,side:1.02-.53*rise,curlSide:1.16,curlUp:.12},
      root:{y:jump*9},shadow:{scale:1-.28*jump}
    });
    for(const sign of [-1,1]){
      const arm=sign===1?p.legFL:p.legFR;
      arm.x=sign*(10+17*rise-22*close); arm.y=42*rise-11*close; arm.z=17+8*rise+7*close;
      arm.curl=.65*close;
    }
    return p;
  }
  function snack(t) {
    const lean=win(t,.1,.94,.28), bite=bump(t,.46,.084)+bump(t,.66,.084);
    const p=stalk(0,0);
    p.head.y=46-21*lean-4*bite;p.head.z=22+9*lean;
    p.chest.y=21-7*lean;p.head.pitch=.24+.45*lean;p.head.roll=.135*sin(6.6*t);
    p.mouth.open=.92*bite;p.eyes.open=1-.95*bite;
    p.tail.lift=.96;p.tail.curlUp=.83;p.tail.side=.28*sin(t*TAU*2);
    p.fx.hearts=win(t,.41,1,.17);p.fx.phase=t;
    return p;
  }
  function wash(t) {
    const p=CatClips.clips.sit.pose(t*.66);
    const stroke=(t*3)%1, lick=bump(stroke,.2,.19), rub=bump(stroke,.64,.33);
    p.head.yaw=.25;p.head.pitch=.32-.19*rub;p.head.roll=-.17+.32*rub;
    p.head.y-=6+2*lick;
    Object.assign(p.legFL,{x:7+10*rub,y:31+24*rub,z:31-10*rub,curl:.93});
    p.eyes.open=.22;p.eyes.happy=.89;p.mouth.open=.8*lick;
    p.tail.curlSide+=.24*cos(9*t);
    return p;
  }
  function tap(t,side) {
    // Shorten the backswing and cross the forepaw towards the same target
    // from either side. The planted feet and body stay put during a burst.
    const clip=CatClips.clips[side===2?"pawRight":"pawLeft"];
    const u=t<.17 ? mix(.19,clip.hit,t/.17) : mix(clip.hit,1,(t-.17)/.83);
    const p=clip.pose(u), paw=side===2?p.legFR:p.legFL;
    const reach=ss(0,.17,t)*(1-ss(.39,.78,t));
    paw.x*=1-reach;
    paw.y*=.68;
    p.eyes.lookY=-.55;
    return p;
  }
  // A low coil, a hind-leg spring and a single diagonal rake. Time is in
  // seconds; the shoulder leads on the way up, the wrist on the way down.
  const strike=.57, release=.83;
  function scratchPose(t){
    const load=bump(t,.276,.217), reach=ss(.32,strike,t), cut=ss(strike,release,t);
    const arm=reach-cut, air=win(t,.31,.805,.245), sweep=win(t,.48,1.12,.217);
    const land=bump(t,.84,.209), set=ss(.89,1.39,t), glance=ss(1.13,1.58,t);
    const flick=bump(t,1.84,.164), blink=bump(t,1.59,.095);
    const p=make({
      root:{x:-14-6*load+20*reach-27*cut,y:27*air,yaw:.2+.24*arm,
        squash:1-.081*load+.052*air-.093*land},
      pelvis:{y:25-6*load-7*arm-11*set,z:-15+9*arm+9*set},
      chest:{x:-3*arm+2*land,y:27-12*load+10*arm-12*land+6*set,z:13-10*arm-9*set,roll:.26*arm-.13*sweep},
      head:{x:-7*arm+2*land,y:51-17*load+8*arm-17*land+11*set+.7*sin(7*t),
        z:22-13*arm-10*set,yaw:.23-.44*glance,pitch:-.26*load+.06*arm+.43*land-.19*glance,
        roll:-.19*arm+.12*land+.18*glance},
      legFL:{x:10+28*arm+8*sweep,y:54*arm+9*bump(t,1.08,.186),z:20-8*arm+16*sweep,curl:.57*arm},
      legFR:{x:-11-9*air,y:24*air,z:17+9*air,curl:.66*air},
      legBL:{x:12+5*air+4*set,y:2*air,z:-16+9*air+23*set,curl:.39*air},
      legBR:{x:-12-4*set,y:3*air,z:-16+4*air+23*set,curl:.41*air},
      eyes:{open:(1.04+.15*load-.83*land-.20*glance)*(1-blink),lookX:.62*(1-glance),lookY:.53*load-.41*land},
      earL:{pitch:.38*air,splay:.22*load+.12*land+.35*flick},earR:{pitch:.39*air,splay:.26*load+.15*land},
      tail:{side:-1.13+.31*air+.23*set,lift:.34+.17*load-.52*air-.42*set,
        curlSide:.24+.32*sin(7*t)+.39*set,curlUp:.47+.63*land-.06*set,wave:.26,phase:11*t,ground:1},
      shadow:{scale:1-.27*air,alpha:1-.65*air}
    });
    return p;
  }
  const poses={tap,loaf:t=>loaf(3.9*t), wiggle:t=>stalk(t*2.5), pounce,knead,swipe,clap,snack,wash,
    scratch:t=>scratchPose(t*seconds.scratch)};
  // Measure a contact pose in screen space so paws meet the actual cursor hotspot.
  function aim(name,yaw,side) {
    const pose=poses[name](touches[name][0],side);pose.root.yaw=yaw;
    const bones=CatRig.solve(pose), project=CatRig.project;
    if(name==="snack"){
      const v=bones.head, d=bones.headAxes.z, u=bones.headAxes.y;
      return project({x:v.x+20*d.x-6*u.x,y:v.y+20*d.y-6*u.y,z:v.z+20*d.z-6*u.z});
    }
    const a=project(bones.legFL.paw), b=project(bones.legFR.paw);
    if(name==="tap")return side===2?b:a;
    if(name==="swipe")return a;
    return {x:(a.x+b.x)*.5,y:(a.y+b.y)*.5};
  }
  function create(){
    let active=null, lastInput=-Infinity, lastPause=-Infinity, oldX,oldY, oldFrame=null;
    let mood=0, activeUntil=0, hold=null, quietUntil=0, nextDrag=0;
    let taps=0,side=2,hunted=false,recovery=null;
    function step(f,o){
      const {x,y,time,press,drag,grab,busy,volume,wheel,demo,toy,rest,plain,width,height}=o;
      const moved=x!==oldX||y!==oldY;
      oldX=x;oldY=y;
      if(lastInput===-Infinity) lastInput=time;
      if(moved||press||wheel||busy||grab||volume||demo||drag){
        if(time-lastInput>3.2) mood=(mood+1)%3;
        lastInput=time;
        hunted=false;
      }
      let idle=time-lastInput;
      function releaseHunt(){
        // Fade only the hunting offset. The underlying controller can keep
        // walking at full speed while the shoulders turn back to the pointer.
        if(oldFrame)recovery={time,x:oldFrame.x-f.x,y:oldFrame.y-f.y,pose:oldFrame.pose};
      }
      function start(name,preview=false,hunt=false){
        if(!poses[name])return;
        recovery=null;
        let yaw=clamp(CatPose.wrap(f.pose.root.yaw),-1.19,1.19);
        if(Math.abs(yaw)<.52)yaw=yaw>0?.66:-.66;
        if(x<65*f.scale)yaw=-.84;
        else if(x>width-65*f.scale)yaw=.84;
        if(name==="loaf"||name==="wash") yaw=-.58;
        if(name==="clap")yaw*=.62;
        if(hunt && hold)yaw=hold.yaw;
        if(name==="tap")yaw=f.pose.root.yaw;
        const mark=touches[name]?aim(name,yaw,side):null;
        active={name,start:time,preview,hunt,yaw,mark,contact:-1,from:oldFrame};
        if(name==="scratch"){
          // Freeze only the visual anchor. Desktop input remains live and
          // the controller keeps walking underneath the exit crossfade.
          active.x=clamp(f.x,Math.min(width/2,78*f.scale),width-85*f.scale);
          active.y=clamp(f.y,Math.min(height/2,119*f.scale),height-47*f.scale);
        }
        hold=null;activeUntil=0;nextDrag=time+seconds[name]+.13;
      }
      const free=["idle","sit","lieDown","sleep","walk","wake"].includes(f.state);
      const hunting=toy===1 && plain && rest===0 && !drag && !moved && time>quietUntil;
      if(active?.hunt && !hunting){active=null;releaseHunt();}
      if(demo){
        taps=0;active=null; hold=null;quietUntil=time+(poses[demo]?seconds[demo]:4.2);
        if(poses[demo])start(demo,true);
      }else if(active?.name==="scratch"){
        lastInput=time;
      }else if(press>1||grab||volume||wheel||busy||f.state==="spinFall"||f.state==="purr360"){
        taps=0;active=null;
      }else if(toy===1 && (press===1 || taps)){
        if(press===1)taps=Math.min(taps+1,8);
        if(active?.name!=="tap" || active.contact>=0){
          --taps;side=3-side;start("tap");
        }
      }else if(toy && press===1){
        if(!active||time-active.start>.285)start(toyAction[toy]);
      }else if(drag&&toy>2&&time>nextDrag&&!active){
        start(toyAction[toy]);
      }else if(!active && hunting && !hunted && free && idle>=1.72 && idle<2.35){
        hunted=true;start("pounce",false,true);
      }
      if(active && time-active.start>=seconds[active.name] && !(active.name==="tap" && active.contact<0)){
        if(!active.hunt){lastInput=time;idle=0;}
        active=null;
      }
      if(active){
        const a=active, name=a.name, elapsed=time-a.start, tapping=name==="tap";
        let t=elapsed/seconds[name];
        if(tapping){
          // Use the controller's current heading throughout a click burst.
          // Locking to the initial yaw makes the body snap back on release.
          if(a.yaw!==f.pose.root.yaw){
            a.yaw=f.pose.root.yaw;a.mark=aim(name,a.yaw,side);
          }
          if(a.contact<0)t=Math.min(t,touches.tap[0]);
        }
        const p=poses[name](t,side), claw=name==="scratch";
        if(!claw)p.root.yaw=a.yaw;
        const enter=tapping?ss(-.028,.03,elapsed):ss(0,claw?.24:.14,elapsed), leave=ss(tapping?.56:claw?.873:.825,1,t);
        const contact=touches[name];
        let tx=f.x,ty=f.y;
        if(a.mark){
          tx=x-a.mark.x*f.scale;ty=y-a.mark.y*f.scale;
          if(name==="pounce"){
            const back=(1-ss(.25,.55,t))*31;
            tx-=Math.sin(a.yaw)*back*f.scale;ty-=Math.cos(a.yaw)*back*.37*f.scale;
          }
          // Near the edges keep the face on screen while reaching for the toy.
          if(!tapping && name!=="pounce"){
            ty=clamp(ty,Math.min(55*f.scale,height/2),height-10*f.scale);
            tx=clamp(tx,Math.min(32*f.scale,width/2),width-32*f.scale);
          }
        }
        let hit=0;
        if(claw){
          tx=a.x;ty=a.y;f.grip=null;
          if(elapsed>=strike && a.contact<0){a.contact=0;hit=1;}
        }
        if(contact){
          for(let k=0;k<contact.length;k++)if(t>=contact[k]&&a.contact<k){
            a.contact=k; hit=tapping?side:name==="clap"||name==="pounce"?3:k%2+1;
          }
        }
        const from=a.from||f;
        f.pose=lerp(lerp(from.pose,p,enter),f.pose,leave);
        f.x=mix(mix(from.x,tx,enter),f.x,leave);
        f.y=mix(mix(from.y,ty,enter),f.y,leave);
        f.state=tapping?(side===1?"pawLeft":"pawRight"):name;
        f.trick={name,t,hit,x,y,show:plain||a.preview};
        hold=null;
      }else{
        let name="";
        if(time>quietUntil && free && !busy && !drag && !grab && rest!==3){
          if(rest===1&&idle>1.2)name="loaf";
          else if(rest===2&&idle>.48)name="wiggle";
          else if(rest===0){
            if(idle>.52 && idle<1.8 && (toy===1||toy===3||toy===4||mood===0))name="wiggle";
            if(mood===1 && !hunting && idle>1.65&&idle<4.25)name="wash";
            if(idle>(mood===1 && !hunting?4.25:2.35)&&idle<7.2)name="loaf";
          }
        }
        if(name){
          if(!hold||hold.name!==name){
            let yaw=clamp(CatPose.wrap(f.pose.root.yaw),-1.23,1.23);
            if(name!=="wiggle")yaw=yaw>=.1?.62:-.62;
            hold={name,start:time,yaw,from:oldFrame};
          }
          const s=time-hold.start;
          const p=name==="wiggle"?stalk(s,.12+.88*bump((s%3.7),.57,.75)):
              name==="wash"?wash(s/2.6):loaf(s);
          p.root.yaw=hold.yaw;
          const k=ss(0,name==="wiggle"?.19:.43,s);
          if(name==="wiggle" && hunting){
            const pull=ss(0,.59,s)*31*f.scale;
            const mark=hold.mark ||= aim("pounce",hold.yaw);
            f.x=mix(f.x,x-mark.x*f.scale-sin(hold.yaw)*pull,k);
            f.y=mix(f.y,y-mark.y*f.scale-cos(hold.yaw)*pull*.37,k);
          }
          if(name==="loaf" && rest===0) {
            // Tuck the chin and lower the head before handing off to curled sleep.
            const nap=ss(5.95,7.2,idle);
            p.head.y-=nap*8; p.eyes.open*=1-nap;
            p.head.roll+=.15*nap;
          }
          f.pose=lerp((hold.from||f).pose,p,k); f.state=name;
          lastPause=time; activeUntil=0;
        }else if(hold){
          if(hold.mark)releaseHunt();
          hold=null;activeUntil=time+.19;
        }
        if(recovery){
          const k=ss(-.025,.12,time-recovery.time);
          f.x+=recovery.x*(1-k);f.y+=recovery.y*(1-k);
          f.pose=lerp(recovery.pose,f.pose,k);
          if(k>=1)recovery=null;
        }else if(!name && oldFrame && time<activeUntil)
          f.pose=lerp(oldFrame.pose,f.pose,ss(0,.19,time-lastPause));
      }
      oldFrame={pose:f.pose,x:f.x,y:f.y};
      return f;
    }
    return {step};
  }
  // Fit the grooves to the solved wrist path, then move the drawing front
  // with the actual paw. Nothing is sampled from the user's desktop.
  function rakeGlass(g,f,t){
    if(t<strike-.08 || t>=2.26)return;
    const paw=CatRig.project(CatRig.solve(f.pose).legFL.foot);
    const fade=1-ss(1.69,2.26,t);
    const progress=t<strike?0:t>=release?1:clamp((paw.y+76)/85);
    const cut=(u,k)=>[46-3*u-38*u*u+k*(6+4*u),-76+85*u+k*(1+4*u)];
    g.save();g.translate(f.x,f.y);g.scale(f.scale,f.scale);
    g.lineCap="round";g.lineJoin="round";
    function shape(points,fill,alpha){
      g.beginPath();
      for(const p of points)g.lineTo(...p);
      g.closePath();g.globalAlpha=fade*alpha;g.fillStyle=fill;g.fill();
    }
    function crack(k,u,...points){
      if(progress<u)return;
      const [x,y]=cut(u,k);
      g.beginPath();g.moveTo(x,y);
      for(let i=0;i<points.length;i+=2)g.lineTo(x+points[i],y+points[i+1]);
      g.globalAlpha=.58*fade;g.lineWidth=1.4;g.strokeStyle="#223146";g.stroke();
      g.globalAlpha=.94*fade;g.lineWidth=.68;g.strokeStyle="#ebfcff";g.stroke();
    }
    if(progress>0){
      // Branches start on a cut edge; a pale facet and a dark undercut
      // keep the transparent fracture legible on both light and dark windows.
      crack(-1,.11,-7,-8,-10,-7,-19,-16,-21,-16,-24,-23);
      crack(-1,.11,-7,-8,-13,-12,-12,-23);
      crack(0,.04,6,-5,8,-12,16,-19);
      crack(1,.19,7,-6,13,-5,19,-12,29,-14);
      crack(1,.19,7,-6,13,-5,21,1,24,0);
      crack(1,.39,6,-5,13,-5,16,-1,28,-3);
      crack(1,.39,6,-5,13,-5,12,-12,19,-17);
      crack(1,.72,9,-1,13,4,21,5,24,10);
      crack(1,.72,9,-1,19,-7);
      crack(1,.88,8,1,11,10,19,16);
      crack(-1,.88,-6,-1,-9,-5,-12,-4);
      crack(0,.96,-1,6,-9,11,-19,12,-26,20);
      crack(0,.96,-1,6,-9,11,-11,19);
      for(let k=-1;k<=1;k++){
        const start=k<0?.064:k>0?.103:0,end=k<0?.908:k>0?.956:1;
        if(progress<=start)continue;
        function ribbon(lo,hi,color,alpha){
          const path=[],back=[];
          for(let i=0;i<=28;i++){
            const u=Math.min(progress,mix(start,end,i/28));
            const [x,y]=cut(u,k),a=(u-start)/(end-start);
            const r=Math.pow(sin(PI*a),.59)*(k?.87:1)*(1+.095*sin(i*3.7+k*11));
            path.push([x+lo*r,y]);back.push([x+hi*r,y]);
            if(u>=progress)break;
          }
          shape(path.concat(back.reverse()),color,alpha);
        }
        ribbon(-3.45,3.6,"#82d6ff",.32);
        ribbon(-2.62,2.4,"#152032",.85);
        ribbon(-1.63,1.82,"#324357",.99);
        ribbon(-2.27,-1.38,"#b3ecff",.95);
        ribbon(.36,2.54,"#f4fdff",1);
      }
      // Little rotating chips separate from the contact edge and fall.
      for(let i=0;i<18;i++){
        const u=(i+.5)/18, age=t-strike-(release-strike)*(.1+.76*u);
        if(u>progress||age<0||age>.45)continue;
        const dir=i%4===1?-1:1,[x,y]=cut(u,dir),a=4*i+age*(i%2?13:-8);
        const radius=1.3+1.45*(.5+.5*sin(7*i)),w=radius*cos(15*age);
        const alpha=1-ss(.13,.42,age);
        g.save();g.translate(x+dir*(5+age*(32+11*(i%6))),y-(57+8*(i%5))*age+284*age*age);
        g.rotate(a);
        shape([[-w,0],[0,-1.65*radius],[w,.42],[0,.85*radius]],"#40546d",alpha*.79);
        shape([[-w,0],[0,-1.65*radius],[w,.42]],"#c1efff",alpha);
        shape([[0,.85*radius],[0,-1.65*radius],[w,.42]],"#fff",alpha);
        g.restore();
      }
    }
    // Three ivory claw tips flash on extension and retract on contact.
    const reach=win(t,strike-.08,release+.072,.067);
    if(reach>0){
      for(let k=-1;k<=1;k++){
        const x=paw.x+k*3.85,y=paw.y+3.1+k*.7;
        shape([[x-1.2,y],[x+.62,y],[x+.16,y+3*reach],[x-2.62,y+6*reach]],
          "#fff8e9",reach);
      }
    }
    for(const [k,u,at] of [[0,0,strike],[0,.71,.786],[1,.19,1.257],[-1,.87,1.733]]){
      const r=bump(t,at+.046,.125);
      if(!r||progress<u)continue;
      const [x,y]=cut(u,k);
      g.save();g.translate(x,y);g.scale(r,r);g.rotate(.23);
      shape([[-11,0],[-1.8,-2],[0,-13],[1.8,-2],[11,0],[1.8,2],[0,13],[-1.8,2]],"#70cfff",.79);
      shape([[-9,0],[-1,-1],[0,-10],[1,-1],[9,0],[1,1],[0,10],[-1,1]],"#fff",1);
      g.restore();
    }
    g.restore();
  }
  function accents(g,frame){
    const a=frame.trick;
    if(a?.name==="scratch")return rakeGlass(g,frame,a.t*seconds.scratch);
    if(!a||!a.show||!touches[a.name])return;
    g.save();g.translate(a.x,a.y);g.scale(frame.scale,frame.scale);
    for(const at of touches[a.name]){
      const u=(a.t-at)*seconds[a.name]/.225;
      if(u<0||u>1)continue;
      g.globalAlpha=1-u;g.lineWidth=1.9;g.lineCap="round";
      if(a.name==="swipe"){
        for(let j=-1;j<=1;j++){
          g.strokeStyle="#39c9c6";g.beginPath();g.moveTo(9+j*4,-16+9*u);
          g.quadraticCurveTo(j*4,1+7*u,-10+j*4,5+10*u);g.stroke();
        }
      }else if(a.name==="pounce" || a.name==="tap"){
        g.strokeStyle="#ff3030";g.beginPath();g.arc(0,0,5+u*(a.name==="tap"?8:16),0,TAU);g.stroke();
      }else{
        g.strokeStyle=a.name==="knead"?"#ff668d":a.name==="clap"?"#56bdff":"#ffac43";
        for(let j=0;j<5;j++){
          const ang=(j/5+.08)*TAU,r=12+u*9;
          g.beginPath();g.moveTo(cos(ang)*r,sin(ang)*r);g.lineTo(cos(ang)*(r+4),sin(ang)*(r+4));g.stroke();
        }
      }
    }
    g.restore();
  }
  window.PawPlay={create,accents,special:k=>Object.hasOwn(poses,k)};
})();
