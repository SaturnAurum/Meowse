// Transparent desktop pet layer. Only the unadorned animal can receive strokes.
(() => {
  "use strict";
  const canvas = document.createElement("canvas");
  const ctx = canvas.getContext("2d", {willReadFrequently:true});
  const coats = ["black","orange","snow","calico","silver","mackerel","siamese"];
  const heart = new Path2D("M0 5 C-13 -3 -5 -9 0 -4 C5 -9 13 -3 0 5Z");
  const {min,max,hypot,sin,exp,PI}=Math;
  let state;

  function fresh(id,coat,t,scale,style) {
    return {id,coat,scale,style,t,x:0,y:0,on:false,pressure:0,lean:0,points:0,
            touched:-Infinity,delighted:-Infinity,emitted:-Infinity,hearts:[]};
  }
  function animalBody(s,t,joy) {
    const r=s.pressure,lean=s.lean;
    ctx.save();
    const p=HuskyPose({time:t,pet:true,rub:r,tilt:lean,joy,style:s.style},-.18);
    HuskyModel.draw(ctx,p);
    ctx.restore();
  }
  function hit(x,y) {
    return x>=0 && y>=0 && x<canvas.width && y<canvas.height &&
      ctx.getImageData(Math.floor(x),Math.floor(y),1,1).data[3]>175;
  }
  function stroke(s,x,y,press,t) {
    const on=hit(x,y);
    const length=on && s.on ? hypot(x-s.x,y-s.y)/s.scale : 0;
    s.on=on;
    s.x=x;
    s.y=y;
    if(!on || (!press && length<.06))return;
    s.touched=t;
    if(t-s.delighted>1.85) {
      s.points+=press ? .66 : .039*min(length,12);
      if(s.points>=5) {
        s.points=0;
        s.delighted=t;
      }
    }
    if(t-s.emitted>.24 || (press && t-s.emitted>.12)) {
      if(s.hearts.length===3)s.hearts.shift();
      s.hearts.push({x,y,t,drift:sin(23*t)*8});
      s.emitted=t;
    }
  }
  function drawHearts(s,t) {
    ctx.resetTransform();
    s.hearts=s.hearts.filter(a=>t-a.t<.74);
    for(const a of s.hearts) {
      const u=(t-a.t)/.74;
      ctx.save();
      ctx.translate(a.x+s.scale*(8+a.drift*u),a.y-s.scale*(10+24*u));
      const k=s.scale*(.65+.23*sin(u*PI));
      ctx.scale(k,k);
      ctx.globalAlpha=1-u*u;
      ctx.lineWidth=1.4;
      ctx.strokeStyle="#fff6ed";
      ctx.fillStyle="#ff6283";
      ctx.stroke(heart);
      ctx.fill(heart);
      ctx.restore();
    }
  }
  function paint(id,coat,side,scale,x,y,press,reset,t,style,held=0,orbit=0,wheel=0,home=0,flip=0) {
    if(reset || !state || state.id!==id || state.coat!==coat || state.style!==style ||
       state.scale!==scale || state.t>t || canvas.width!==side) {
      state=fresh(id,coat,t,scale,style);
      if(canvas.width!==side || canvas.height!==side)canvas.width=canvas.height=side;
    }
    const s=state,dt=min(.09,t-s.t);
    s.t=t;
    if(id===0){
      ctx.resetTransform();ctx.clearRect(0,0,side,side);
      CatRig.coat=coats[coat]||"black";
      CatClips.animal=CatRig.animal;
      const cue=CatTouch.paint(ctx,s,{side,x,y,t,dt,orbit,wheel,home,flip,held,tap:press});
      drawHearts(s,t);
      return cue;
    }
    const since=t-s.delighted;
    const joy=since<1.85 ? sin(PI*since/1.85)**2 : 0;
    const warm=t-s.touched<.43 || joy>.04;
    s.pressure+=((warm?1:0)-s.pressure)*(1-exp(-dt*10));
    const target=s.on ? max(-1,min(1,(s.x-side*.5)/(35*scale)))*.24 : 0;
    s.lean+=(target-s.lean)*(1-exp(-dt*8));
    ctx.resetTransform();
    ctx.clearRect(0,0,side,side);
    ctx.setTransform(scale,0,0,scale,side*.5,side*.7);
    animalBody(s,t,joy);
    // Read alpha before painting the hearts. Touching an old heart never scores.
    stroke(s,x,y,press,t);
    drawHearts(s,t);
  }
  window.petFrame=function(...args) {
    paint(...args);
    return canvas.toDataURL("image/png").split(",")[1];
  };
  window.petPacket=function(...args) {
    const cue=paint(...args)||"";
    return cue+"|"+canvas.toDataURL("image/png").split(",")[1];
  };
  window.checkPet=function() {
    const counts=[],side=216;
    const savedCoat=CatRig.coat;
    try {
      for(const [id,style] of [[0,0],[1,0],[1,1]]) {
        const check=(ok,msg)=>{if(!ok)throw new Error("pet "+id+"/"+style+": "+msg);};
        const png=window.petFrame(id,6,side,1,-10,-10,1,1,1,style);
        check(png.startsWith("iVBORw0KGgo"),"invalid PNG");
        const rgba=ctx.getImageData(0,0,side,side).data;
        const alpha=(x,y)=>rgba[4*(y*side+x)+3];
        for(const x of [0,side-1])for(const y of [0,side-1])
          check(alpha(x,y)===0,"opaque corner");
        let count=0,best=0,cx=0,cy=0;
        for(let y=0;y<side;y++) {
          let run=0;
          for(let x=0;x<side;x++) {
            if(alpha(x,y)>200) {run++;count++;} else run=0;
            if(run>best) {best=run;cx=x-Math.floor(best/2);cy=y;}
          }
        }
        check(count>180 && best>10,"no visible animal");
        counts.push(count);
        if(id===0){
          const seen=new Set();
          function inspect(){
            for(let y=-71;y<=71;y+=2)for(let x=-71;x<=71;x+=2){
              const q=CatTouch.pick(state,x,y);
              if(q && hit(side*.5+1.37*x,side*.5+1.37*y))seen.add(q.zone);
            }
          }
          inspect();
          paint(0,6,side,1,-1,-1,0,0,1.04,0,0,0,12);
          for(let i=1;i<=9;i++)paint(0,6,side,1,-1,-1,0,0,1.04+.06*i,0);
          check(Math.abs(state.yaw+.18-PI)<.02&&!state.cue,"turn to back");
          inspect();
          paint(0,6,side,1,-1,-1,0,0,1.62,0,0,0,0,0,1);
          for(let i=1;i<=14;i++)paint(0,6,side,1,-1,-1,0,0,1.62+.06*i,0);
          check(state.supine>.98,"roll for belly");
          inspect();
          for(const name of CatTouch.zones)check(seen.has(name),"zone "+name);
          paint(0,6,side,1,-1,-1,0,0,2.53,0,0,0,0,1);
          for(let i=1;i<=14;i++)paint(0,6,side,1,-1,-1,0,0,2.53+.06*i,0);
          check(state.supine<.01&&!state.on&&state.love===0,"home");
          continue;
        }
        stroke(state,0,0,1,1.01);
        stroke(state,side+1,side+1,1,1.02);
        check(state.points===0 && state.hearts.length===0,"background scored");
        stroke(state,cx-3,cy,0,1.04);
        stroke(state,cx+3,cy,0,1.06);
        check(state.points>0 && state.hearts.length===1,"motion did not score");
        const afterMove=state.points;
        stroke(state,cx+3,cy,1,1.08);
        check(state.points>afterMove,"tap did not score");
        for(let n=1;n<=7;n++)stroke(state,cx,cy,1,1.08+n*.06);
        check(state.delighted>1 && state.hearts.length<=3,"missing delight");
        paint(id,6,side,1,-1,-1,0,0,state.delighted+.92,style);
        check(state.pressure>.4,"missing reaction");
      }
      return counts.join(",");
    } finally {
      state=null;
      CatRig.coat=savedCoat;
    }
  };
})();
