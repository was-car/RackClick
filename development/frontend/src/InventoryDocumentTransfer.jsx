const words={
 en:{source:'Document profile for this destination',skip:'Skip document profile',root:'Legacy project root',write:'The plan will write the document profile to this customer.',keep:'The plan will preserve the current document profile.'},
 de:{source:'Dokumentprofil für dieses Ziel',skip:'Dokumentprofil überspringen',root:'Stammdaten des Altprojekts',write:'Der Plan schreibt das Dokumentprofil für diesen Kunden.',keep:'Der Plan behält das aktuelle Dokumentprofil bei.'},
 es:{source:'Ficha documental para este destino',skip:'Omitir ficha documental',root:'Raíz del proyecto antiguo',write:'El plan escribirá la ficha documental en este cliente.',keep:'El plan conservará la ficha documental actual.'}
};

export function DocumentSourceSelect({sources,value,onChange,disabled,lang}){
 if(!sources?.length)return null;
 const w=words[lang]??words.en;
 return <label>{w.source}<select value={value??''} disabled={disabled} onChange={e=>onChange(e.target.value||undefined)}>
  <option value="">{w.skip}</option>
  {sources.map(s=><option key={s.key} value={s.key}>{s.key==='root'?w.root:s.label+' · '+s.key}</option>)}
 </select></label>;
}

export function DocumentTransferEffect({writes,lang}){
 const w=words[lang]??words.en;
 return <p>{writes?w.write:w.keep}</p>;
}
