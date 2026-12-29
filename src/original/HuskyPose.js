// Siberian husky. +Y up, +Z muzzle, anatomical left on +X.
// See docs/哈士奇动作参考.md for gait and behavior references. Timings are
// authored for legibility at desktop size. All curves are sampled in seconds.
(() => {
  "use strict";
  const {sin,cos,PI,min,max,sqrt,floor,abs}=Math, tau=2*PI;
  const sat=x=>min(1,max(0,x||0)), signed=x=>min(1,max(-1,x||0));
  const mix=(a,b,w)=>a+(b-a)*w;
  const smooth=x=>{const u=sat(x);return u*u*(3-2*u);};
  const ramp=(a,b,u)=>smooth((u-a)/(b-a));
  const pulse=(u,a,b,c,d)=>ramp(a,b,u)*(1-ramp(c,d,u));
  const bell=(u,c,w)=>.5+.5*cos(PI*sat(abs(u-c)/w));
  const wrap=u=>u-floor(u);
  const foot=(x,z,y=0,curl=0)=>({x,y,z,curl});
  const durations=window.HuskyDurations=Object.freeze({
    idle:2.5,walk:2.4,trot:2.25,run:1.96,paw:.34,dig:1.55,bow:1.65,
    howl:2.75,tilt:2.05,shake:1.28,sniff:2.56,sit:3.3,pant:2.5,lie:3.9,
    sleep:5.4,stretch:2.45,jump:1.08,wag:2.1,lick:1.44,play:2.15,fetch:1.72,tug:1.8,
    give:2.1,yawn:2.65,spin:1.86
  });
  function pose(spec,dog) {
    const p=CatPose.make(spec);
    p.dog=Object.assign({tongue:0,lick:0,howl:0,wrap:0,lay:0,wag:0,
      lag:0,trail:0,wave:0,spin:0,stance:0,low:0,dash:0,smile:0,scent:0,pick:0},dog);
    return p;
  }
  function blend(a,b,w) {return w<=0?a:w>=1?b:CatPose.lerp(a,b,w);}
  function stand(t,yaw,turn) {
    const breath=sin(t*2.48-.3), listen=sin(t*1.53), twist=sin(t*1.01);
    return pose({
      pelvis:{x:.28*twist,y:29+.21*breath,z:-18},
      chest:{x:.37*listen,y:31+.49*breath,z:17},
      head:{x:.63*listen,y:51+.54*sin(t*2.48-.53),z:29,
        yaw:-.21*sin(yaw)+.072*listen+.18*turn,pitch:-.12+.031*sin(t*1.28),roll:.036*twist-.057*turn},
      legFL:foot(9.3,18.9),legFR:foot(-9.3,18.9),
      legBL:foot(9.6,-19),legBR:foot(-9.6,-19),
      eyes:{lookX:.32*listen+.48*turn,lookY:.09*twist},
      mouth:{open:.12+.044*breath}
    },{stance:1,smile:1});
  }

  // During stance the paw moves back at a constant local speed. Swing uses a
  // cubic return so velocity at touch-down and lift-off matches the ground.
  function stride(cycle,fore,sign,trot,gallop) {
    const left=sign===1;
    // Walk: LH LF RH RF. Trot: LH+RF, RH+LF. Fast gallop: two short
    // separated hind and fore contacts with suspension between the pairs.
    const walkPhase=(left?0:.5)+(fore?.25:0);
    const trotPhase=(left?0:.5)+(fore?.5:0);
    const dashPhase=fore?(left?.54:1.44):(left?0:.105);
    const contact=mix(mix(walkPhase,trotPhase,trot),dashPhase,gallop);
    const u=wrap(cycle-contact);
    const duty=.67-.177*trot-.208*gallop, stride=34+21*trot+34*gallop;
    const z=(.5*duty-u+ramp(duty,1,u))*stride;
    const swing=sat((u-duty)/(1-duty));
    const lift=sin(PI*swing)**2;
    const curl=sin(PI*swing**.88)**2;
    const y=(fore?6.3:5.7)*(1+.28*trot+.71*gallop)*lift;
    // Both sides converge toward the line of travel as speed increases.
    const x=sign*((fore?9.25:9.55)-2.4*trot-.91*gallop+.58*lift);
    return foot(x,(fore?18.9:-19)+z+(fore?2:-1)*gallop,y,(fore?.67:.44)*curl);
  }
  function travel(t,beat,speed,turn,yaw) {
    const trot=ramp(.04,.48,speed), gallop=ramp(.61,1,speed);
    const swing=sin(beat-.7), spring=cos(beat*2-.38);
    const lead=sin(beat-.64), extend=sin(beat-.27);
    const stretch=3.5*gallop*extend;
    const p=stand(t,yaw,turn),q=beat/tau;
    p.legBL=stride(q,false,1,trot,gallop);p.legBR=stride(q,false,-1,trot,gallop);
    p.legFL=stride(q,true,1,trot,gallop);p.legFR=stride(q,true,-1,trot,gallop);
    // Level, economical trot, then allow the spine to flex in the gallop.
    p.pelvis.x=1.27*swing-.73*turn;
    p.pelvis.z-=stretch;
    p.pelvis.y=29+.94*spring+(1.3-4.1*lead)*gallop;
    p.pelvis.roll=-.067*spring+.05*swing;
    p.chest.x=.95*sin(beat-1.73)+1.04*turn;
    p.chest.z+=stretch;
    p.chest.y=31+1.07*cos(2*beat-.6)+(1+3.97*lead)*gallop;
    p.chest.roll=.062*swing-.12*turn;
    p.head.x=.64*sin(beat-2)+1.39*turn;
    p.head.y=49.5-4*trot-2.8*gallop+.75*cos(2*beat-1.24)+3.2*gallop*sin(beat-.93);
    p.head.z=31+5*trot+3*gallop+stretch;
    p.head.pitch=.021+.039*trot+.054*cos(beat*2-.63);
    p.head.roll=-.043*swing-.085*turn;
    p.head.yaw=-.062*sin(yaw)+.245*turn;
    p.earL.pitch=p.earR.pitch=.06+.14*trot+.22*gallop+.042*cos(beat*2-1.19);
    p.mouth.open=.16+.32*trot+.12*gallop+.048*spring;
    p.dog.tongue=trot*(.49+.14*gallop+.062*sin(2*beat-1.24));
    p.dog.trail=.47+.35*trot+.18*gallop;
    p.dog.stance=0;p.dog.dash=gallop;p.dog.smile=1-trot;
    // Tail is behind the yaw pivot. A small local counter-swing preserves
    // its world direction for a moment when the dog reverses course.
    p.dog.wave=.12*sin(beat-1.14)+.20*turn;
    return p;
  }
  function sit(t,yaw) {
    const b=sin(2.51*t), scan=sin(1.47*t);
    return pose({
      pelvis:{y:14.8+.16*b,z:-12.7},
      chest:{y:32+.62*b,z:9.8},
      head:{x:.39*scan,y:55+.62*sin(2.51*t-.18),z:18.3,pitch:-.151+.024*b,
        yaw:-.18*sin(yaw)+.065*scan,roll:.046*sin(1.34*t)},
      legFL:foot(9.3,21),legFR:foot(-9.3,21),
      legBL:foot(14.3,1.3),legBR:foot(-14.3,1.3),
      mouth:{open:.16+.045*b},eyes:{lookX:.22*scan}
    },{lay:1,smile:1});
  }
  function lie(t,yaw) {
    const b=sin(2.19*t), scan=sin(1.26*t);
    return pose({
      pelvis:{y:13.2+.21*b,z:-17.5},
      chest:{y:13.4+.53*b,z:12.9},
      head:{x:.62*scan,y:28.6+.42*b,z:29.2,pitch:-.17+.03*scan,
        yaw:-.21*sin(yaw)+.08*scan,roll:.034*cos(t)},
      legFL:foot(11.7,39.4),legFR:foot(-11.7,39.4),
      legBL:foot(13.4,-20,.6,.72),legBR:foot(-13.4,-20,.6,.72),
      eyes:{open:.84,lookX:.22*scan},earL:{splay:.12},earR:{splay:.11}
    },{lay:1,low:1});
  }
  function sleep(t) {
    const b=sin(1.83*t);
    // The trunk folds to one side. The brush comes around the opposite flank
    // to meet the muzzle, as when keeping the nose warm in the snow.
    return pose({
      pelvis:{x:8,y:13.7+.23*b,z:-7},
      chest:{x:-7,y:13.9+.54*b,z:2},
      head:{x:-11,y:19.2+.36*b,z:16,yaw:1.12,pitch:.075,roll:-.18},
      legFL:foot(4,16,.7,.89),legFR:foot(-12,12,.7,.9),
      legBL:foot(15,-2,.6,.89),legBR:foot(4,-4,.6,.92),
      eyes:{open:0,happy:.66},earL:{pitch:.18,splay:.24},earR:{pitch:.2,splay:.19},
      fx:{zzz:1,phase:wrap(t/3.8)}
    },{lay:1,low:1,wrap:1});
  }
  function bow(t,push,wag) {
    const b=sin(t*3.4), rock=sin(t*10.3)*wag;
    return pose({
      pelvis:{x:2.12*rock,y:31.6+.7*b,z:-17-2*push,roll:.05*rock},
      chest:{x:.58*rock,y:13.3+.74*b,z:14.3+push*3},
      head:{x:1.76*rock,y:31.7+1.35*b,z:29.6+push*3,
        pitch:-.17+.04*b,roll:.09*rock,yaw:.08*rock},
      legFL:foot(12.2,38.4),legFR:foot(-12.2,38.4),
      legBL:foot(10.5,-21.5),legBR:foot(-10.5,-21.5),
      eyes:{open:1.05,lookY:.45},mouth:{open:.34+.19*wag+.05*b},
      earL:{pitch:.09,splay:.07},earR:{pitch:.09,splay:.07}
    },{wag,tongue:.10+.37*wag,low:1});
  }
  // Two-link foreleg reach with the sternum shifting over the supporting paw.
  function tap(t,yaw,side,u) {
    const p=stand(t,yaw,0),paw=side>0?p.legFL:p.legFR;
    const load=pulse(u,0,.18,.41,.81), forward=pulse(u,.04,.32,.49,.95);
    const lift=bell(u,.17,.15), withdraw=bell(u,.675,.19);
    paw.x=side*(9.3+2*lift-6.4*forward);
    paw.y=13.4*lift+6.44*withdraw;
    paw.z=18.9+18.1*forward;
    paw.curl=.49*lift+.3*withdraw;
    p.chest.x-=side*3.9*load;p.chest.y-=5.8*forward;
    p.chest.z+=3*forward;p.chest.roll+=side*(.11*lift-.1*forward);
    p.head.y-=7.21*forward;p.head.pitch+=.38*forward;
    p.head.roll-=side*.088*load;p.head.z+=5.4*forward;
    p.eyes.lookY=-.55*forward;p.dog.wag=.17*load;
    return p;
  }
  function dig(t,u) {
    const p=bow(t,.16,.35);
    p.dog.low=.42;
    const strokes=u*4.75;
    p.pelvis.y-=2.9;p.chest.y=22.5+1.05*cos(tau*strokes*2);
    p.head.y=28.8+1.48*sin(tau*strokes*2-.56);p.head.z=31.6;
    p.head.pitch=.48+.039*cos(tau*strokes*2);p.head.roll=.087*sin(tau*strokes);
    p.eyes.lookY=-.74;p.mouth.open=.05;p.dog.tongue=0;
    for(const side of [1,-1]) {
      const v=wrap(strokes+(side===1?0:.5)), arm=side===1?p.legFL:p.legFR;
      const swing=sat((v-.4)/.6);
      const scoop=sin(PI*swing)**2;
      // Keep the wrist below the shoulder throughout the return arc, so
      // the elbow remains on the same branch of the two-link IK solution.
      arm.x=side*(7.3+1.89*scoop);arm.y=7.77*scoop;
      arm.z=38.5-22.4*ramp(0,.4,v)+22.4*smooth(swing);
      arm.curl=.18+.64*scoop;
    }
    p.chest.x=-2.01*sin(tau*strokes);p.chest.roll=.17*cos(tau*strokes);
    return p;
  }
  function howl(t,yaw,u) {
    const p=sit(t,yaw);
    const lift=pulse(u,.03,.28,.79,.95);
    const note=pulse(u,.17,.29,.66,.83);
    const reply=bell(u,.876,.069);
    const vibrato=sin(42*u)*.68+sin(69*u)*.32;
    p.head.pitch-=.77*lift+.12*reply;p.head.roll=.07*sin(6.2*u);
    p.head.y+=4.5*lift+.64*vibrato*note;p.head.z-=8.3*lift;
    p.head.yaw*=1-.8*lift;
    p.chest.y+=2.07*lift+.5*vibrato*note;p.chest.z-=1.8*lift;
    p.mouth.open=.034+(.79+.102*vibrato)*note+.59*reply;
    p.eyes.open=1-.91*lift;
    p.earL.splay=.22*lift;p.earR.splay=.19*lift;
    p.dog.howl=note+.61*reply;p.dog.wag=.2;p.dog.smile=0;
    return p;
  }
  function tilt(t,yaw,u,side) {
    const p=sit(t,yaw);
    const lean=side*(pulse(u,.07,.24,.42,.62)-.81*pulse(u,.48,.64,.79,.95));
    p.head.x-=5.4*lean;p.head.roll+=.43*lean;p.head.y-=1.14*abs(lean);
    p.head.yaw-=.14*lean;p.eyes.lookX=.48*lean;p.eyes.open=1.08;
    p.earL.splay=.21*max(0,-lean);p.earR.splay=.21*max(0,lean);
    p.earL.pitch=-.12*max(0,lean);p.earR.pitch=-.12*max(0,-lean);
    p.mouth.open=.03;p.dog.wag=.18;p.dog.smile=0;
    return p;
  }
  function shake(t,yaw,u) {
    const p=stand(t,yaw,0);
    // A wet shake propagates from muzzle to tail. The feet stay planted.
    const wave=delay=>{
      const x=u-delay;
      return sin(tau*(5.4*durations.shake)*x)*pulse(x,.01,.15,.57,.79);
    };
    const head=wave(0), neck=wave(.046), rump=wave(.122);
    p.head.roll=.49*head;p.head.yaw=.29*head;
    p.head.x=3.56*head;p.head.y-=4.8;
    p.earL.pitch=.22+.39*wave(.07);p.earR.pitch=.22-.39*wave(.07);
    p.earL.splay=.23+.18*wave(.055);p.earR.splay=.23-.18*wave(.055);
    p.chest.roll=.19*neck;p.chest.x=2.85*neck;
    p.pelvis.roll=.11*rump;p.pelvis.x=1.64*rump;
    p.eyes.open=1-.94*pulse(u,.02,.1,.69,.84);
    p.mouth.open=0;p.dog.lag=.21*wave(.18);p.dog.trail=.64;p.dog.smile=0;
    return p;
  }
  function sniff(t,yaw,u) {
    const p=stand(t,yaw,0), sweep=sin(tau*1.19*u-.61), nose=sin(tau*(5*durations.sniff)*u);
    p.chest.y=22.4+.57*nose;p.chest.z=19.8;
    p.chest.x=1.65*sweep;p.chest.roll=-.055*sweep;
    p.head.y=24.8+.74*nose;p.head.z=36.3;
    p.head.x=6.3*sweep;p.head.yaw=.44*sweep;p.head.pitch=.69-.017*nose;
    p.earL.splay=.16;p.earR.splay=.14;p.eyes.lookY=-.7;
    p.mouth.open=0;p.dog.trail=.46;p.dog.smile=0;p.dog.scent=1;
    return p;
  }
  function pant(t,yaw) {
    const p=sit(t,yaw), breath=sin(18.73*t);
    p.head.pitch-=.051+.023*breath;
    p.chest.y+=.73*breath;p.head.y+=.47*breath;
    p.mouth.open=.72+.093*breath;p.dog.tongue=.89+.082*sin(18.73*t-.61);
    p.eyes.open=.83;p.eyes.happy=.31;p.dog.wag=.41;
    return p;
  }
  function stretch(t,yaw,u) {
    const rear=stand(t,yaw,0);
    rear.pelvis.y=21;rear.pelvis.z=-12;rear.chest.y=33.1;
    rear.head.y=54;rear.head.pitch=-.32;
    rear.legBL=foot(9.2,-36,0,.33);rear.legBR=foot(-9.2,-34,0,.33);
    rear.dog.trail=.73;rear.dog.stance=0;rear.dog.smile=0;
    const p=blend(bow(t,1,.08),rear,ramp(.39,.74,u));
    p.mouth.open=.04+.89*bell(u,.53,.27);
    p.dog.tongue=.36*bell(u,.55,.28);
    p.eyes.open=.98-.92*bell(u,.5,.41);
    return p;
  }
  function jump(t,yaw,u) {
    const p=stand(t,yaw,0);
    const load=bell(u,.17,.167), launch=pulse(u,.13,.29,.41,.58);
    const air=sat((u-.265)/.418), lift=4*air*(1-air);
    const land=bell(u,.722,.137), rear=bell(u,.812,.136);
    p.root.y=19*lift;
    p.chest.y+=6*launch-10*load-10.1*land;
    p.pelvis.y-=10.4*load+7.55*rear;
    p.head.y+=7.41*launch-9*load-10*land;
    p.head.pitch+=.25*land-.28*launch+.13*lift;
    p.earL.pitch=p.earR.pitch=.24*lift-.13*land;
    for(const side of [1,-1]) {
      const arm=side===1?p.legFL:p.legFR, leg=side===1?p.legBL:p.legBR;
      arm.y=14*launch+6*lift;arm.z+=10*lift+5*land;
      arm.curl=.86*launch;leg.z-=12*lift;leg.y=4*lift;
    }
    p.eyes.open=1-.86*land;p.mouth.open=.15+.48*lift;
    p.dog.trail=.43*lift;p.dog.tongue=.36*lift;p.dog.stance=0;p.dog.smile=0;
    return p;
  }
  function wag(t,yaw) {
    const p=stand(t,yaw,0), swing=sin(13.2*t);
    p.pelvis.x=3.54*swing;p.pelvis.roll=.104*swing;p.chest.x=1.28*swing;
    p.head.roll=-.104*swing;p.head.y+=1.04*cos(26.4*t);
    p.mouth.open=.54;p.dog.tongue=.56;
    p.eyes.happy=.47;p.dog.wag=1;
    return p;
  }
  function lick(t,yaw,u) {
    const p=sit(t,yaw), tongue=bell(u,.31,.156)+bell(u,.67,.18);
    p.head.pitch-=.168*tongue;p.head.roll=.15*sin(tau*u);
    p.mouth.open=.13+.39*tongue;
    p.dog.tongue=(.16+1.54*(1-tongue))*tongue;p.dog.lick=tongue;p.dog.wag=.42;p.dog.smile=0;
    p.eyes.open=1-.85*tongue;
    return p;
  }
  function fetch(t,yaw,u) {
    const p=blend(stand(t,yaw,0),sniff(t,yaw,.08),pulse(u,.02,.28,.41,.67));
    p.dog.pick=p.dog.scent;p.dog.smile=0;
    p.head.roll+=.2*bell(u,.71,.22);
    p.head.pitch-=.19*bell(u,.77,.23);
    p.mouth.open=.12+.72*bell(u,.30,.14)+.29*pulse(u,.33,.41,.83,.94);
    p.dog.wag=.93*ramp(.32,.66,u);p.eyes.open=1-.69*bell(u,.36,.07);
    return p;
  }
  function tug(t,yaw,u) {
    const p=stand(t,yaw,0), pull=sin(14*u), shake=sin(21*u);
    p.chest.y=22+1.41*pull;p.chest.z=11+2.37*pull;
    p.pelvis.z=-22+1.6*pull;
    p.head.z=30+2.84*pull;p.head.y=28+2.46*pull;
    p.head.pitch=.135;p.head.x=4.64*shake;p.head.yaw=.32*shake;
    p.legFL=foot(12.1,28);p.legFR=foot(-12.1,26);
    p.legBL=foot(11,-28);p.legBR=foot(-11,-27);
    p.earL.pitch=p.earR.pitch=.14-.12*pull;
    p.mouth.open=.42-.069*pull;p.dog.wag=.67;p.dog.smile=0;p.dog.stance=0;
    return p;
  }
  function give(t,yaw,u,side) {
    const p=sit(t,yaw), paw=side===1?p.legFL:p.legFR;
    const brace=pulse(u,.09,.29,.72,.91);
    const lift=pulse(u,.15,.34,.67,.86), offer=pulse(u,.23,.42,.60,.80);
    const bounce=offer*sin((u-.41)*tau*5);
    p.chest.x-=side*3.1*brace;p.chest.roll+=side*.085*brace;
    p.head.x-=side*1.46*brace;p.head.roll+=side*.14*offer;
    p.head.pitch+=.13*lift;p.eyes.lookY=-.36*offer;
    paw.x+=side*(2.85*lift-2.41*offer);paw.y=20.9*lift+1.41*bounce;
    paw.z+=16.7*offer;paw.curl=.68*lift-.53*offer;
    p.mouth.open+=.24*brace;p.dog.tongue=.31*brace;p.dog.wag=.63*brace;
    return p;
  }
  function yawn(t,yaw,u) {
    const p=lie(t,yaw);
    const inhale=pulse(u,.08,.36,.54,.85), open=pulse(u,.21,.46,.59,.79);
    const relax=ramp(.71,.96,u);
    p.chest.y+=1.62*inhale;
    p.head.y+=9.8*inhale-9.62*relax;p.head.z+=2.9*relax-2.48*inhale;
    p.head.pitch+=.13*relax-.42*inhale;p.head.roll+=.1*open;
    p.mouth.open=.04+.96*open;
    p.eyes.open=(.84-.43*relax)*(1-.993*pulse(u,.15,.31,.65,.84));
    p.eyes.happy=.63*open;
    p.earL.splay+=.23*open;p.earR.splay+=.21*open;
    p.dog.tongue=.82*pulse(u,.32,.54,.63,.78);
    return p;
  }
  function spin(t,yaw,u,side) {
    // Turn on diagonal pairs. Each planted paw travels on a counter-arc
    // around the yaw pivot so its world position is fixed during support.
    const x=sat((u-.17)/.66), edge=.14;
    const q=x<edge?x*x/(2*edge*(1-edge)):x>1-edge?
      1-(1-x)**2/(2*edge*(1-edge)):(x-edge*.5)/(1-edge);
    const cycle=4*q, a=tau*cycle, stride=pulse(q,0,.071,.929,1);
    const p=stand(t,yaw,0), lead=pulse(u,.06,.24,.66,.89);
    for(const key of ["legFL","legBR","legFR","legBL"]) {
      const paw=p[key], phase=wrap(cycle+(key==="legFL"||key==="legBR"?0:.5));
      const swing=sat((phase-.5)*2), up=stride*sin(PI*swing)**2;
      const arc=side*(.25-phase+smooth(swing))*PI*.5*stride;
      const {x,z}=paw;
      paw.x=x*cos(arc)+z*sin(arc);paw.z=z*cos(arc)-x*sin(arc);
      paw.y=7.42*up;paw.curl=.57*up;
    }
    p.head.x+=side*3.4*lead;p.head.yaw+=side*.42*lead;
    p.head.roll-=side*.13*lead;p.head.y+=lead*(.75*sin(2*a)-3.55);
    p.chest.roll-=side*.085*lead;p.chest.y+=.9*stride*sin(2*a+.42);
    p.pelvis.y+=.82*stride*sin(2*a+.12);
    p.earL.pitch=p.earR.pitch=.21*stride;
    p.mouth.open+=.37*lead;p.dog.tongue=.44*lead;
    p.dog.trail=.43*lead;p.dog.wave=side*.23*stride;
    p.dog.spin=side*CatPose.wrap(q*tau);
    p.dog.stance=0;p.dog.smile=0;
    return p;
  }
  function pet(t,yaw,rub,joy,tilt) {
    const p=sit(t,yaw), r=max(rub,joy);
    p.head.x-=tilt*17;p.head.roll+=tilt-.083*r;
    p.head.yaw-=tilt*.91;p.head.pitch-=.30*r;
    p.head.y+=r*(1.74+.63*sin(5*t));
    p.earL.splay=.26*r+.08*tilt;p.earR.splay=.26*r-.08*tilt;
    p.earL.pitch=p.earR.pitch=.19*r;
    // Let the eyelids settle into a soft arc on the first stroke.
    const happy=ramp(.03,.61,r);
    p.eyes.open*=1-.98*happy;p.eyes.happy=happy;
    const peep=bell(wrap(t*.55),.42,.24);
    p.mouth.open+=r*(.14+.17*peep)+.22*joy;
    p.dog.tongue=r*(.10+.37*peep)+.35*joy;p.dog.wag=.16+.72*r;
    p.dog.lick=joy*bell(wrap(t*1.73),.42,.27);
    p.dog.tongue=mix(p.dog.tongue,.16,p.dog.lick);
    p.legFL.y=joy*(15+3*sin(t*9));p.legFL.z+=6.9*joy;p.legFL.curl=.61*joy;
    p.chest.x-=2.47*joy;
    return p;
  }
  // Retarget the same contact and expression curves onto both silhouettes.
  // The cat solver limits extended front legs to 35.16 units. Lower the
  // shoulders as the dog accelerates into a gallop, rather than shortening
  // a stride or lifting an already planted paw off the ground.
  function fit(p,style,t) {
    const d=p.dog, high=1-d.low, neck=7-3*style;
    d.style=style;
    p.pelvis.y+=(8-3*style)*(1-d.lay)-(3.35-1.8*style)*d.dash;
    p.chest.y+=neck*high-(3.94-2.58*style)*d.dash;
    p.head.y+=neck*high-(1.58-.69*style)*d.dash;
    p.head.y+=d.low*(1.26+.66*style)*(1-d.wrap);
    p.head.z+=(4-1.3*style)*(1-.47*d.lay)*(1-d.wrap);
    // Sniff at ground level. Picking up the ball puts the jaw, not the
    // tip of the longer nose, one ball radius above the same surface.
    p.head.y+=(4.96-1.43*style-neck)*d.scent+(6.55+.545*style)*d.pick;
    // In a natural stance the hocks trail the hips. During a stride the
    // support points must still follow the exact grounded trajectory.
    p.legBL.z-=d.stance*(7.65-style);
    p.legBR.z-=d.stance*(6.66-style);
    // The softer C expression rests with a little pink tongue visible.
    const soft=d.smile*style;
    p.mouth.open=max(p.mouth.open,soft*(.39+.016*sin(2.51*t)));
    d.tongue=max(d.tongue,soft*(.34+.018*sin(2.51*t-.16)));
  }
  // Integrate a constant-length brush from tangent angles. At rest it hangs
  // in a long shallow curve. Its tip trails the hips when trotting or wagging.
  function brush(p,t,side) {
    const d=p.dog, w=d.wrap, down=d.lay, excited=ramp(.34,.95,d.wag);
    let x=p.pelvis.x+6*w,y=p.pelvis.y+5.3-2*down,z=p.pelvis.z-10+7.14*w;
    const pts=[[x,y,z]], step=3.08;
    for(let i=0;i<16;i++) {
      const f=(i+.5)/16;
      const breeze=sin(2.3*t-2*f), wave=sin(13.2*t-2.35*f);
      let heading=side*(.39-.26*d.trail)+.096*breeze+d.wave+d.lag;
      heading=mix(heading,.78*wave+.085*breeze,d.wag);
      heading=mix(heading,1.02+1.42*f+.11*breeze+.76*d.wag*wave,down);
      heading=mix(heading,2.09+.027*d.style+(2.04+.04*d.style)*f,w);
      const relaxed=-.34-.76*sin(PI*f)+.41*f+.056*breeze;
      let pitch=mix(relaxed,-.31-.18*sin(PI*f)+.51*f+.094*breeze,d.trail);
      pitch=mix(pitch,.16+.71*f+.103*breeze,excited);
      pitch=mix(pitch,-.68+.68*f,down);
      pitch=mix(pitch,-.84*(1-ramp(0,.4,f))-.02*ramp(.63,.99,f),w);
      const dy=max(5.5-y,step*sin(pitch));
      const flat=sqrt(max(0,step*step-dy*dy));
      x+=flat*sin(heading);y+=dy;z-=flat*cos(heading);
      pts.push([x,y,z]);
    }
    return pts;
  }
  window.HuskyPose=function(s,yaw=0) {
    const t=s.time||0,beat=s.beat||0,walk=sat(s.walk),speed=sat(s.run),turn=signed(s.turn);
    const u=sat(s.phase),name=s.action||"",side=s.side===-1?-1:1;
    const weight=s.weight==null?1:sat(s.weight);
    let p=stand(t,yaw,turn);
    if(walk)p=blend(p,travel(t,beat,speed,turn,yaw),walk);
    if(s.pet)p=pet(t,yaw,sat(s.rub),sat(s.joy),signed(s.tilt));
    else if(weight&&name&&Object.hasOwn(durations,name)){
      let next;
      switch(name){
        case "idle": next=stand(t,yaw,turn);break;
        case "walk":case "trot":case "run":
          next=travel(t,beat,name==="walk"?0:name==="trot"?.52:1,turn,yaw);break;
        case "paw": next=tap(t,yaw,side,u);break;
        case "dig": next=dig(t,u);break;
        case "bow": next=bow(t,.6*bell(u,.47,.21),.87);break;
        case "howl": next=howl(t,yaw,u);break;
        case "tilt": next=tilt(t,yaw,u,side);break;
        case "shake": next=shake(t,yaw,u);break;
        case "sniff": next=sniff(t,yaw,u);break;
        case "sit": next=sit(t,yaw);break;
        case "pant": next=pant(t,yaw);break;
        case "lie": next=lie(t,yaw);break;
        case "sleep": next=sleep(t);break;
        case "stretch": next=stretch(t,yaw,u);break;
        case "jump": next=jump(t,yaw,u);break;
        case "wag": next=wag(t,yaw);break;
        case "lick": next=lick(t,yaw,u);break;
        case "play":
          next=blend(bow(t,.65,.94),jump(t,yaw,sat((u-.39)/.56)),ramp(.32,.49,u));
          next.dog.wag=.88;break;
        case "fetch": next=fetch(t,yaw,u);break;
        case "tug": next=tug(t,yaw,u);break;
        case "give": next=give(t,yaw,u,side);break;
        case "yawn": next=yawn(t,yaw,u);break;
        case "spin": next=spin(t,yaw,u,side);break;
      }
      if(next)p=blend(p,next,weight);
    }
    p.root.yaw=yaw+p.dog.spin;
    fit(p,s.style===1?1:0,t);
    const blink=bell(t%4.67,2.08,.092)+.58*bell(t%4.67,2.33,.069);
    p.eyes.open*=1-blink;
    p.earL.splay+=.15*bell(t%3.63,1.13,.125);
    p.earR.pitch+=.13*bell(t%4.83,1.28,.16);
    p.dog.tongue=sat(p.dog.tongue);p.mouth.open=sat(p.mouth.open);
    p.dog.tailPoints=brush(p,t,s.tailSide==null?(yaw>0?-1:1):s.tailSide);
    return p;
  };
})();
