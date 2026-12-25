// desenha em branco sobre preto; y para baixo; estrela invertida (P0 = ponta de baixo)
const TAU=Math.PI*2, P=(k,r)=>[r*Math.sin(k*TAU/5), r*Math.cos(k*TAU/5)], f=n=>n.toFixed(2);
const mix=(a,b,t)=>[a[0]+(b[0]-a[0])*t,a[1]+(b[1]-a[1])*t];
function blade(a,b,w,o={}){ const d=[b[0]-a[0],b[1]-a[1]],l=Math.hypot(...d),n=[-d[1]/l,d[0]/l],t0=o.t0??0,t1=o.t1??1,N=40,A=[],B=[];
  for(let i=0;i<=N;i++){ const t=t0+(t1-t0)*i/N,h=w(t)/2,p=mix(a,b,t),c=(o.bow??0)*4*t*(1-t); A.push([p[0]+n[0]*(h+c),p[1]+n[1]*(h+c)]); B.push([p[0]-n[0]*(h-c),p[1]-n[1]*(h-c)]); }
  return 'M'+A.concat(B.reverse()).map(q=>f(q[0])+' '+f(q[1])).join('L')+'Z'; }
function arc(r,a0,a1,w){ const N=90,A=[],B=[]; for(let i=0;i<=N;i++){ const t=i/N,a=a0+(a1-a0)*t,h=w(t)/2; A.push([(r+h)*Math.sin(a),(r+h)*Math.cos(a)]); B.push([(r-h)*Math.sin(a),(r-h)*Math.cos(a)]); } return 'M'+A.concat(B.reverse()).map(q=>f(q[0])+' '+f(q[1])).join('L')+'Z'; }
const W='#fff',K='#000', path=(d,c=W,x='')=>`<path d="${d}" fill="${c}" ${x}/>`;
// as cinco linhas trançadas: cada uma passa por cima no 1º cruzamento e por baixo no 2º
function star(R,w,halo,skip){ let s='',E=[]; for(let i=0;i<5;i++) E.push([R[(i*2)%5],R[(i*2+2)%5]]); const q=[];
  const X=(p,a)=>{ const [x1,y1]=p[0],[x2,y2]=p[1],[x3,y3]=a[0],[x4,y4]=a[1],D=(x1-x2)*(y3-y4)-(y1-y2)*(x3-x4); return ((x1-x3)*(y3-y4)-(y1-y3)*(x3-x4))/D; };
  E.forEach((e,i)=>{ s+=skip&&skip(i)?skip(i)(e):path(blade(e[0],e[1],w)); });
  E.forEach((e,i)=>{ const ts=[1,2,3,4].map(k=>X(e,E[(i+k)%5])).filter(t=>t>.05&&t<.95).sort(); const t=ts[0],dt=.055; if(skip&&skip(i)&&skip(i)(e,1)) return; s+=path(blade(e[0],e[1],x=>w(x)+halo*2,{t0:t-dt,t1:t+dt}),K)+path(blade(e[0],e[1],w,{t0:t-dt-.012,t1:t+dt+.012})); }); return s; }
const bl=(b,m,e)=>t=>b+m*Math.pow(Math.sin(Math.PI*Math.min(1,Math.max(0,t))),e);
const S={}; const rnd=s=>()=>{ s=(s*16807)%2147483647; return s/2147483647; };
const rrect=(w,h,b=.12)=>{ const x=w/2,y=h/2,k=b; return `M${-x*.80} ${-y}Q0 ${-y*(1+k)} ${x*.80} ${-y}Q${x} ${-y} ${x} ${-y*.72}Q${x*(1+k)} 0 ${x} ${y*.72}Q${x} ${y} ${x*.80} ${y}Q0 ${y*(1+k)} ${-x*.80} ${y}Q${-x} ${y} ${-x} ${y*.72}Q${-x*(1+k)} 0 ${-x} ${-y*.72}Q${-x} ${-y} ${-x*.80} ${-y}Z`; };
const line=(p,w,c=W,cap='round')=>`<path d="M${p.map(q=>f(q[0])+' '+f(q[1])).join('L')}" fill="none" stroke="${c}" stroke-width="${w}" stroke-linejoin="round" stroke-linecap="${cap}"/>`;
const dot=(p,r,c=W)=>`<circle cx="${f(p[0])}" cy="${f(p[1])}" r="${r}" fill="${c}"/>`;
// linha que vira chuvisco no meio
function signal(a,b,amp,seed,n=66){ const r=rnd(seed),L=[]; for(let i=0;i<=n;i++){ const t=i/n,e=Math.pow(Math.max(0,1-Math.abs(t-.5)/.30),.8),s=(i%2?1:-1)*(0.25+.75*r())*amp*e; L.push([a[0]+(b[0]-a[0])*t,a[1]+(b[1]-a[1])*t+s]); } return L; }
// 1 — O RECEPTOR: as duas linhas que saem da ponta de baixo são a antena em V; aterrado embaixo; dial em volta; o centro é uma tela se apagando
S.receptor=()=>{ const R=400,p=[0,1,2,3,4].map(k=>P(k,R)); let s=path(arc(350,TAU*.4-.16,-TAU*.4+.16,()=>20)); const A0=-TAU*.4+.20,A1=TAU*.4-.20,n=60;
  for(let i=0;i<=n;i++){ const a=A0+(A1-A0)*i/n,l=i%5==0; if([0,1,4].some(k=>{ let d=Math.abs(((a-k*TAU/5)%TAU+TAU*1.5)%TAU-TAU/2); return d<.10; })) continue; s+=line([[372*Math.sin(a),372*Math.cos(a)],[(l?412:390)*Math.sin(a),(l?412:390)*Math.cos(a)]],l?9:6,W,'butt'); }
  const wire=(a,b)=>line([mix(a,b,.035),mix(a,b,1)],42,K,'butt')+line([mix(a,b,.035),mix(a,b,.998)],23,W,'butt');
  s+=wire(p[2],p[4])+wire(p[3],p[1]); const sg=signal(p[4],p[1],58,77); s+=line(sg,34,K)+line(sg,14);
  const rod=(e)=>{ const d=[e[0]-p[0][0],e[1]-p[0][1]],l=Math.hypot(...d),q=t=>[p[0][0]+d[0]*t,p[0][1]+d[1]*t]; let g=line([q(0),q(1.06)],52,K,'butt'),st=[[0,.36,34],[.36,.66,27],[.66,.93,20],[.93,1.13,13],[1.13,1.25,7]]; for(const [a,b,w] of st) g+=line([q(a),q(b)],w,W,'butt')+line([q(b-.012),q(b+.004)],w+8,W,'butt'); return g+dot(q(1.265),15); };
  s+=rod(p[3])+rod(p[2])+dot(p[0],24); s+=line([p[0],[0,470]],16,W,'butt'); [[92,476,17],[58,508,15],[26,538,13]].forEach(([x,y,w])=>s+=line([[-x,y],[x,y]],w,W,'butt'));
  s+=dot(p[1],17)+dot(p[4],17); s+=`<g transform="translate(0,-22)">`+path(rrect(186,142))+path(rrect(154,110),K)+path(blade([-70,0],[70,0],bl(1,12,.6)))+dot([0,0],21)+'</g>'; return s; };
// 2 — A VÁLVULA: a estrela é o que acende dentro de uma válvula; cinco pinos, cinco pontas
S.valvula=()=>{ const R=270,o=-96,p=[0,1,2,3,4].map(k=>{ const q=P(k,R); return [q[0],q[1]+o]; }); const gl='M-60 -456C-190 -446 -300 -376 -312 -250L-312 150C-312 230 -262 262 -224 296L224 296C262 262 312 230 312 150L312 -250C300 -376 190 -446 60 -456';
  let s=`<path d="${gl}" fill="none" stroke="#fff" stroke-width="22" stroke-linejoin="round"/>`; s+=path('M-64 -470L64 -470L64 -444L-64 -444Z')+path('M-36 -540L36 -540L36 -478L-36 -478Z')+path('M-250 290L250 290L238 400L-238 400Z')+line([[-246,326],[246,326]],8,K,'butt');
  [-176,-88,0,88,176].forEach((x,i)=>s+=path(`M${x-13} 404L${x+13} 404L${x+10} ${i==2?520:480}L${x} ${i==2?536:494}L${x-10} ${i==2?520:480}Z`));
  const w=(a,b,q=17)=>line([a,b],q+18,K,'butt')+line([a,b],q); const e=[]; for(let i=0;i<5;i++) e.push([p[i*2%5],p[(i*2+2)%5]]);
  s+=line([p[4],[p[4][0]*.62,130],[-110,214],[-110,292]],9)+line([p[1],[p[1][0]*.62,130],[110,214],[110,292]],9)+line([p[0],[0,296]],12);
  for(const [a,b] of e) if(Math.abs(a[1]-b[1])>1) s+=w(a,b); const a=p[4],b=p[1]; for(let i=0;i<9;i++){ const t0=i/9+.018,t1=(i+1)/9-.022; s+=line([mix(a,b,t0),mix(a,b,t1)],15,W,'butt'); }
  p.forEach(q=>s+=dot(q,17)); const c=[]; for(let i=0;i<=48;i++){ const t=i/48; c.push([26*Math.sin(t*TAU*5.0)*(0.55+.45*Math.sin(Math.PI*t)),o-74+t*112]); } s+=line(c,9); return s; };
// 3 — A INTERFERÊNCIA: a estrela só existe nas linhas de varredura; no meio o quadro perde a sincronia
S.interferencia=()=>{ const R=430,p=[0,1,2,3,4].map(k=>{ const q=P(k,R); return [q[0],q[1]+24]; }),e=[]; for(let i=0;i<5;i++) e.push([p[i*2%5],p[(i*2+2)%5]]);
  const ds=(x,y,[a,b])=>{ const dx=b[0]-a[0],dy=b[1]-a[1],t=Math.max(0,Math.min(1,((x-a[0])*dx+(y-a[1])*dy)/(dx*dx+dy*dy))); return Math.hypot(x-a[0]-dx*t,y-a[1]-dy*t); };
  let s=''; const H=30,n=33,r=rnd(4242); const hw=y=>{ const v=Math.abs(y)/500; return v>=1?0:505*Math.pow(1-Math.pow(v,5.5),1/5.5); };
  for(let j=0;j<n;j++){ const y=(j-(n-1)/2)*H; let sh=0; if(Math.abs(y+30)<20) sh=74; else if(Math.abs(y)<20) sh=-52; else if(y==30) sh=36; else if(y==240) sh=-40; else if(y==270) sh=22; const w=hw(y); const T=[],B=[]; for(let x=-w;x<=w;x+=5){ const X=x-sh; let d=1e9; for(const q of e) d=Math.min(d,ds(X,y,q)); d=Math.min(d,Math.abs(Math.hypot(X,y-24)-R*1.0)+6); const c=Math.max(0,Math.min(1,(27-d)/9)),h=2.2+9.8*c; T.push([x,y-h]); B.push([x,y+h]); } if(T.length>1) s+='<path fill="#fff" d="M'+T.concat(B.reverse()).map(q=>f(q[0])+' '+f(q[1])).join('L')+'Z"/>'; } return s; };
const pts=(R,x=0,y=0)=>[0,1,2,3,4].map(k=>{const q=P(k,R);return[q[0]+x,q[1]+y];}), edges=p=>[0,1,2,3,4].map(i=>[p[i*2%5],p[(i*2+2)%5]]), ring=(r,w,x=0,y=0,c=W)=>`<circle cx="${x}" cy="${y}" r="${r}" fill="none" stroke="${c}" stroke-width="${w}"/>`;
const pol=(r,a)=>[r*Math.sin(a),r*Math.cos(a)], starR=(a,R,q)=>{ const s=TAU/10; let m=((a%(2*s))+2*s)%(2*s); if(m>s) m=2*s-m; const x1=R,y1=0,x2=R*q*Math.cos(s),y2=R*q*Math.sin(s),c=Math.cos(m),d=Math.sin(m); return (x1*y2-y1*x2)/(c*(y2-y1)-d*(x2-x1)); };
const starPoly=(R,q,x=0,y=0)=>'M'+[...Array(10)].map((_,i)=>{const p=pol(i%2?R*q:R,i*TAU/10);return f(p[0]+x)+' '+f(p[1]+y);}).join('L')+'Z';
// 4 — O ESQUEMA: cada linha carrega um componente
S.esquema=()=>{ const p=pts(430); let s=ring(430,11); const w=20; const comp=[
  [`<path d="M-66 0L-55 -30L-33 30L-11 -30L11 30L33 -30L55 30L66 0" fill="none" stroke="#fff" stroke-width="${w-4}" stroke-linejoin="round"/>`],
  [`<path d="M-66 0L-15 0M66 0L15 0M-15 -46L-15 46M15 -46L15 46" fill="none" stroke="#fff" stroke-width="${w}"/>`],
  [`<path d="M-66 0L-46 0M46 0L66 0" stroke="#fff" stroke-width="${w}"/><path d="M-40 -40L-40 40L30 0Z" fill="#fff"/><path d="M36 -44L36 44" stroke="#fff" stroke-width="${w-3}"/>`],
  [`<path d="M-66 0L-60 0C-60 -46 -30 -46 -30 0C-30 -46 0 -46 0 0C0 -46 30 -46 30 0C30 -46 60 -46 60 0L66 0" fill="none" stroke="#fff" stroke-width="${w-3}"/>`],
  [`<path d="M-66 0L-44 0L40 -44M44 0L66 0" fill="none" stroke="#fff" stroke-width="${w-3}" stroke-linecap="round"/><circle cx="-44" r="13" fill="#fff"/><circle cx="44" r="13" fill="#fff"/>`]];
  edges(p).forEach(([a,b],i)=>{ const l=Math.hypot(b[0]-a[0],b[1]-a[1]),h=66*.74/l,m=mix(a,b,.5); let an=Math.atan2(b[1]-a[1],b[0]-a[0])*180/Math.PI; if(Math.abs(an)>90) an+=180; s+=line([a,mix(a,b,.5-h)],w,W,'butt')+line([mix(a,b,.5+h),b],w,W,'butt')+`<g transform="translate(${f(m[0])},${f(m[1])}) rotate(${f(an)}) scale(.74)">${comp[i][0]}</g>`; });
  p.forEach(q=>s+=dot(q,34)+dot(q,15,K)); s+=ring(50,13)+`<path d="M-28 0C-18 -30 -8 -30 0 0C8 30 18 30 28 0" fill="none" stroke="#fff" stroke-width="10" stroke-linecap="round"/>`; return s; };
// 5 — O CARRETEL: rolo de fita; a estrela é o que segura a bobina, e a fita escapa
S.carretel=()=>{ let s=ring(404,54)+path(starPoly(392,.47)); edges(pts(392)).forEach(([a,b])=>s+=line([mix(a,b,.06),mix(a,b,.94)],9,K,'butt')); s+=dot([0,0],104,K)+ring(86,16); for(let k=0;k<5;k++) s+=line([pol(80,k*TAU/5+TAU/10),pol(48,k*TAU/5+TAU/10)],22,W,'butt'); s+=dot([0,0],16);
  s+=`<path d="M420 40C440 260 380 330 300 392C230 446 250 520 350 500C430 484 470 510 500 545" fill="none" stroke="#000" stroke-width="46"/><path d="M420 40C440 260 380 330 300 392C230 446 250 520 350 500C430 484 470 510 500 545" fill="none" stroke="#fff" stroke-width="24"/>`; return s; };
// 6 — A TORRE: a ponta de baixo pousa na torre e a estrela transmite
S.torre=()=>{ const y=-232,p=pts(262,0,y); let s=''; edges(p).forEach(([a,b])=>s+=line([a,b],22)); for(let i=0;i<3;i++){ const r=330+i*78,g=.44-.02*i; for(const c of [TAU/4,-TAU/4]) s+=`<g transform="translate(0,${y})">${path(arc(r,c-g,c+g,t=>4+24*Math.pow(Math.sin(Math.PI*t),.6)))}</g>`; }
  s+=dot([0,y+4],30); const L=t=>[-20-170*t,30+490*t],Q=t=>[20+170*t,30+490*t]; s+=line([L(0),L(1)],20)+line([Q(0),Q(1)],20); const st=[0,.17,.37,.63,1]; for(let i=0;i<4;i++){ s+=line([L(st[i]),Q(st[i+1])],10,W,'butt')+line([Q(st[i]),L(st[i+1])],10,W,'butt'); if(i) s+=line([L(st[i]),Q(st[i])],12,W,'butt'); } s+=line([[-250,524],[250,524]],20,W,'butt'); return s; };
// 7 — O OSCILOSCÓPIO: a estrela é um único sinal que nunca se fecha
S.osciloscopio=()=>{ let s=`<path d="${rrect(1010,900,.05)}" fill="none" stroke="#fff" stroke-width="20"/>`; for(let i=-9;i<=9;i++){ if(i==0) continue; const l=i%3?9:17; s+=line([[i*50,-l],[i*50,l]],5,W,'butt')+(Math.abs(i)<9?line([[-l,i*46],[l,i*46]],5,W,'butt'):''); } s+=line([[-470,0],[470,0]],4,W,'butt')+line([[0,-420],[0,420]],4,W,'butt');
  const c=(d,R,ph)=>{ const L=[]; for(let i=0;i<=400;i++){ const u=i/400*TAU+ph,k=R/(2+d); L.push([k*(2*Math.sin(3*u)-d*Math.sin(2*u)),k*(2*Math.cos(3*u)+d*Math.cos(2*u))]); } return L; }; s+=line(c(4.3,388,0),44,K)+line(c(4.9,352,0),5)+line(c(5.6,312,0),4)+line(c(4.3,388,0),22); return s; };
// 8 — FIM DA PROGRAMAÇÃO: o cartão de ajuste que fica no ar de madrugada
S.cartao=()=>{ let s=''; for(let i=-5;i<=5;i++) s+=line([[i*96,-400],[i*96,400]],6,W,'butt'); for(let j=-4;j<=4;j++) s+=line([[-500,j*96],[500,j*96]],6,W,'butt'); s+=`<rect x="-505" y="-405" width="1010" height="810" fill="none" stroke="#fff" stroke-width="22"/>`+dot([0,0],384,K)+ring(366,22);
  for(const [x,y] of [[-1,-1],[1,-1],[-1,1],[1,1]]) s+=dot([x*432,y*332],56,K)+ring(48,11,x*432,y*332)+line([[x*432-30,y*332],[x*432+30,y*332]],7,W,'butt')+line([[x*432,y*332-30],[x*432,y*332+30]],7,W,'butt');
  edges(pts(356)).forEach(([a,b])=>s+=line([a,b],23,W,'butt')); let x=-78; for(const w of [26,20,15,10,7,5,4]){ s+=`<rect x="${x}" y="-52" width="${w}" height="104" fill="#fff"/>`; x+=w*2; } return s; };
// 9 — O DISCO: telefone; quem atende não é quem você chamou
S.disco=()=>{ let s=dot([0,0],470)+dot([0,0],248,K); for(let i=0;i<10;i++){ const a=TAU*(.115+i*.0855),q=pol(356,a); s+=dot(q,60,K)+dot(q,i%2?12:0); } edges(pts(222)).forEach(([a,b])=>s+=line([a,b],21)); s+=dot([0,0],26);
  s+=`<path d="M8 262L54 252L104 500C108 530 60 540 52 510Z" fill="#fff" stroke="#000" stroke-width="16"/>`; return s; };
// 10 — O OLHO MÁGICO: o tubo verde que mostra se o rádio está sintonizado (e o visor da porta)
S.olho_magico=()=>{ let s=ring(458,24); const n=140; for(let i=0;i<n;i++){ const a=(i+.5)*TAU/n,r0=starR(a,430,.40)+16,r1=428; if(r1-r0<14) continue; const h=TAU/n*.30; const A=pol(r0,a-h*.8),B=pol(r1,a-h),C=pol(r1,a+h),D=pol(r0,a+h*.8); s+=path('M'+[A,B,C,D].map(q=>f(q[0])+' '+f(q[1])).join('L')+'Z'); } s+=ring(112,15)+dot([0,0],58)+path(ves(50,13),K); return s; };
// 11 — A BOBINA: um fio só, enrolado em estrela, do mundo até o centro
S.bobina=()=>{ const L=[],T=5,n=900; for(let i=0;i<=n;i++){ const a=i/n*TAU*T,k=1-.80*i/n; L.push(pol(starR(a,500,.56)*k,a)); } return line(L,17)+line([pol(500,0),[0,545]],17,W,'butt')+dot([0,530],24)+dot([0,0],38); };
// 12 — O ÍDOLO: o televisor de chifres
S.idolo=()=>{ const y=26,p=pts(214,0,y); let s=line([[-220,330],[-290,520]],26)+line([[220,330],[290,520]],26)+`<rect x="-385" y="-268" width="770" height="610" rx="56" fill="#000" stroke="#fff" stroke-width="26"/><path d="${rrect(640,470,.07)}" transform="translate(0,${y-16})" fill="none" stroke="#fff" stroke-width="15"/>`;
  const e=edges(p),q=(b,t)=>mix(p[0],b,t); e.forEach(([a,b])=>s+=line([a,b],20)); for(const b of [p[2],p[3]]) s+=line([q(b,.0),q(b,1.38)],20)+line([q(b,1.38),q(b,1.92)],13)+dot(q(b,1.95),17); s+=dot([0,y],25); for(const x of [-330,-300,300,330]) ; s+=dot([-345,300],0); for(let i=0;i<7;i++) s+=line([[-60+i*20,300],[-60+i*20,322]],7,W,'butt'); s+=dot([-300,308],15)+dot([300,308],15); return s; };
const ves=(h,b)=>`M0 ${-h}C${b} ${-h*.38} ${b} ${h*.38} 0 ${h}C${-b} ${h*.38} ${-b} ${-h*.38} 0 ${-h}Z`;
const NOME={receptor:'O Receptor',valvula:'A Válvula',interferencia:'A Interferência',esquema:'O Esquema',carretel:'O Carretel',torre:'A Torre',osciloscopio:'O Osciloscópio',cartao:'Fim da Programação',disco:'O Disco',olho_magico:'O Olho Mágico',bobina:'A Bobina',idolo:'O Ídolo'};
