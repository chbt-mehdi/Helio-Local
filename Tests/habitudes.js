// Exécuter dans le contexte du tableau de bord avec des données de test uniquement.
()=>{
 const check=(v,t)=>{if(!v)throw Error(t)}
 let a=Array.from({length:10},(_,i)=>({p:i,h:(i<5?6:7)*3600000,f:i<5?61:58,r:null}))
 check(splitH(a,linksH[0]).delta==='+60 min','durée')
 check(splitH(a,linksH[1]).delta==='−3 bpm','pouls')
 check(!splitH(a,linksH[3]).ok,'FC manquante')
 check(!splitH(a.slice(1),linksH[0]).ok,'petit effectif')
 check(!splitH(a.map(o=>({...o,p:100})),linksH[0]).ok,'égalité')
 let d=shift(new Date(),-2);d.setHours(0,0,0,0)
 let t=+d,m=60000,base=[['STEPS',t-6*60*m,4200],['STEPS',t+9*60*m,8945],['NUIT',t-60*m,t+360*m],['LIGHT',t-60*m,t+300*m],['WAKE',t+300*m,t+360*m]]
 function read(q){receive({kind:'data',sync:0,rows:q});return habitRow(d)}
 let o=read(base.slice())
 check(o.p===4200&&o.h===360*m&&o.f===null,'veille et éveil')
 check(read(base.filter(r=>r[0]!=='LIGHT')).h===null,'phases manquantes')
 check(read([...base,['REM',t,t+m]]).h===null,'chevauchement')
 let hr=Array.from({length:14},(_,i)=>['HR',t+(30*i-60)*m,60+i])
 check(read([...base,...hr]).f===66.5,'pouls par tranche')
 check(read([...base,...hr.slice(0,9)]).f===null,'couverture')
 return 'Habitudes OK'
}
