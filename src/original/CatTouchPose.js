// Cat-local touch responses for the rotatable desktop pet.
// All distances and angles use the original CatRig coordinates (+Y up,
// +Z forward, +X the cat's left). The viewer owns the orbit and the floor.
(() => {
  "use strict";
  const {min,max,sin,cos,abs,PI}=Math;
  const sat=x=>max(0,min(1,x||0));
  const signed=x=>max(-1,min(1,x||0));
  const mix=(a,b,t)=>a+(b-a)*t;
  const ramp=(a,b,x)=>{const u=sat((x-a)/(b-a));return u*u*(3-2*u);};
  const pulse=(x,c,w)=>.5+.5*cos(PI*sat(abs(x-c)/w));
  const legs=["legFL","legFR","legBL","legBR"];

  // Start with the desktop cat's own breathing cycle and ear flicks. The
  // reclined pose is authored in the same local frame so all strokes still
  // hit the same anatomical parts after an orbit. Keep the abdomen exposed.
  function rest(t,lie){
    const p=CatClips.clips.sit.pose((t*.25)%1);
    const breath=sin(3.14*t-.42);
    const head=p.head;
    head.yaw=.035*sin(1.46*t)+.066*lie;
    head.roll=.039*sin(1.57*t)+.104*lie;
    head.pitch=-.112-.054*lie+.02*breath;
    head.y+=2.6*lie;
    head.z-=9.4*lie;
    p.chest.y+=5.1*lie;
    p.chest.z+=lie*(-4.2+.78*breath);
    p.pelvis.z+=2.3*lie;
    for(const sign of [1,-1]){
      const arm=sign>0?p.legFL:p.legFR;
      const leg=sign>0?p.legBL:p.legBR;
      const reach=sin(1.8*t+sign);
      arm.x=sign*mix(7.5,19.3+sign*.91,lie);
      arm.y=lie*(22.7+1.66*sign+.79*reach);
      arm.z+=lie*(4.6+.86*reach);
      arm.curl=lie*(.42+.11*reach);
      leg.x=sign*mix(16,20.4,lie);
      leg.y=lie*(-3+1.18*sign);
      leg.z+=lie*(4.3-.62*reach);
      leg.curl=.17*lie;
    }
    p.tail.side=2.12+.038*sin(1.57*t);
    p.tail.curlSide=-1.14+.15*sin(1.57*t-.72);
    p.tail.curlUp+=.11+.11*lie;
    return p;
  }

  // Pure pose sampler. Side-specific pressures can decay independently
  // as a hand crosses the head, moves to another paw or leaves the cat.
  window.CatTouchPose=function(s,t){
    const a=s.power||{}, at=k=>sat(a[k]);
    const side=s.side===-1?-1:1, lie=sat(s.supine), warn=sat(s.warn);
    const dx=signed(s.dirX),dy=signed(s.dirY);
    const p=rest(t,lie), h=p.head,c=p.chest,hip=p.pelvis;
    function pair(name){
      const l=at(name+"L"),r=at(name+"R");
      return max(l,r)>0?[l,r]:side>0?[at(name),0]:[0,at(name)];
    }
    const [el,er]=pair("ear"),[cl,cr]=pair("cheek");
    const ear=max(el,er), cheek=max(cl,cr);
    const head=at("head"), chin=at("chin"), chest=at("chest"), back=at("back");
    const belly=at("belly"),base=at("base"),tail=at("tail");
    const paws=legs.map(at);
    if(!max(...paws)){
      const k=legs.indexOf(s.limb);
      paws[k>=0?k:side>0?0:1]=max(at("paw"),sat(s.paw));
    }
    const paw=max(...paws), front=max(paws[0],paws[1]);
    const toes=paws[0]-paws[1]+.64*(paws[2]-paws[3]);
    const watch=max(tail,.71*base);
    const sensitive=max(warn,.7*belly,.72*paw,.84*watch);
    const ease=1-sensitive;
    const love=sat(s.love)*ease;
    const nuzzle=max(head,chin,cheek,.57*ear);
    const soft=sat(max(nuzzle,.79*chest,.68*back)+.36*love)*ease;
    const rub=(cl-cr)+.45*(el-er);
    const slow=sin(3.15*t), push=.64+.36*sin(4.42*t-.4);

    // A chin scratch extends the neck. A cheek stroke turns the nose away
    // just enough for the cheek to press into the hand. The crown dips
    // first, then gently butts up against the same contact.
    h.x+=2.54*rub+.93*dx*nuzzle;
    h.y+=chin*(2.8+.47*slow)-head*(2.18-1.06*slow)-1.16*cheek;
    h.z+=1.41*cheek+1.89*head*push+.9*chin;
    h.pitch+=head*(.095+.05*slow)-chin*(.32+.062*push)-.066*cheek;
    h.yaw+=-.27*(cl-cr)-.091*(el-er)+.065*dx*nuzzle;
    h.roll+=-.196*rub-.073*dx*head+.048*dy*chin;
    c.x+=.94*rub;
    c.roll-=.048*rub;

    // One ear rotates and flicks in place. On withdrawal both ears turn
    // outward and back. The opposite ear stays attentive during a rub.
    for(const sign of [1,-1]){
      const e=sign>0?p.earL:p.earR, press=sign>0?el:er;
      const flick=pulse((t+.12*sign+.68)%1.26,.55,.143);
      e.splay=min(.74,e.splay+.08*soft+.07*head+(.26+.24*flick)*press+.37*warn);
      e.pitch=min(.79,e.pitch+.11*head+(.22+.27*flick)*press+.44*warn+.07*watch);
    }

    // Shorten the supporting foreleg alternately once the cat settles.
    // The weight transfer lags the paw, and stops if a paw is touched.
    const knead=max(.76*chest,ramp(.45,.96,love))*(1-paw)*ease;
    const rhythm=sin(7.97*t+.11*sin(2.36*t));
    c.y+=1.66*chest+.43*knead*abs(rhythm)+1.97*back;
    c.x-=.88*knead*sin(7.97*t-.54);
    c.roll+=.047*rhythm*knead;
    h.pitch-=.147*chest;
    h.y+=.89*chest-.91*back;
    c.z-=back*(1.14+.8*dy);
    hip.y+=(1-lie)*(1.7*back+3.28*base)*(1-.81*warn);
    hip.z+=base*.87;
    for(let i=0;i<2;i++){
      const arm=p[legs[i]], sign=i===0?1:-1;
      const up=(.5+.5*sign*rhythm)*knead;
      arm.y+=(7-4*lie)*up;
      arm.z+=2.24*knead+up*(4*lie-2.25);
      arm.curl+=.66*up;
    }

    // Touching the belly can elicit a protective tuck. Keep a gap between
    // the forepaws so the hand can leave without repeatedly hitting them.
    const guard=belly*(.58+.42*warn);
    h.pitch+=.18*belly+.14*paw;
    h.z-=.96*warn;
    c.z-=1.84*guard;
    hip.roll+=.132*guard*dx;
    for(let i=0;i<4;i++){
      const v=p[legs[i]], sign=i%2===0?1:-1, fore=i<2;
      const lift=paws[i]*(.72+.28*warn);
      const tuck=guard*(fore?1:.81);
      v.x-=sign*(tuck*(fore?8.7*lie+1.62:4.11)+lift*1.68);
      v.y+=tuck*(fore?8.5-13*lie:5.8+.9*sign*rhythm)+lift*(fore?7.15:4.51)*(1-.42*lie);
      v.z+=tuck*(fore?3.9:2.1)-lift*(fore?4.4:3.88);
      v.curl=sat(v.curl+lift*.86+tuck*.72);
    }
    c.x-=1.42*(paws[0]-paws[1]);
    hip.x-=.91*(paws[2]-paws[3]);
    h.yaw+=.19*toes;
    h.roll-=.072*toes;
    h.y-=.78*front;

    // The sitting tail rests on the cat's left. Glance towards that hip.
    // A traveling wave moves the fine tip further than the heavy base.
    h.yaw+=watch*(.47+.14*warn);
    h.roll-=.094*watch;
    h.pitch+=.09*watch;
    p.tail.side+=.10*warn+.066*tail*sin(6.71*t);
    p.tail.lift+=.088*back+.18*base+.124*tail;
    p.tail.curlSide+=.116*love*sin(3.62*t)+.16*base+.36*watch*sin(7.64*t-.51);
    p.tail.curlUp+=.33*base+.28*tail+.23*warn;
    p.tail.wave=.056*soft+.16*tail+.204*warn;
    p.tail.phase=(6.5*t)%(2*PI);

    // A slow blink finishes in relaxed crescents. Reopen to watch the
    // hand on a sensitive spot. Only open the mouth on voiced syllables.
    const blink=pulse(t%3.07,1.56,.5);
    const close=sat(.77*soft+.44*love+.23*blink*soft+.19*chin);
    p.eyes.open=mix(p.eyes.open*(1-.98*close),1.07,warn);
    p.eyes.happy=sat(soft+.49*love)*(1-warn);
    p.eyes.lookX=signed(.48*watch+.39*toes+.19*dx*nuzzle);
    p.eyes.lookY=signed(.37*chin-.53*paw-.29*belly-.15*watch);
    p.mouth.open=.86*sat(s.voiceOpen);
    return p;
  };
})();
