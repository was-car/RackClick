const words = {
  es:{all:'Seleccionar todos los racks',clear:'Limpiar selección',batch:'Seleccionar grupo',batchHelp:'Genera un documento por grupo de hasta 64 racks.',active:'Etiqueta de este rack'},
  de:{all:'Alle Racks auswählen',clear:'Auswahl aufheben',batch:'Gruppe auswählen',batchHelp:'Je Gruppe mit bis zu 64 Racks ein Dokument erstellen.',active:'Etikett für dieses Rack'},
  en:{all:'Select all racks',clear:'Clear selection',batch:'Select batch',batchHelp:'Generate one document per batch of up to 64 racks.',active:'Label for this rack'}
};

export function RackLabelShortcut({toolbar,lang,disabled,onClick}) {
  if (!toolbar) return null;
  return ReactDOM.createPortal(
    <button type="button" data-rack-label-shortcut disabled={disabled} onClick={onClick}>{words[lang].active}</button>,
    toolbar);
}

export function RackLabelSelection({racks,selected,setSelected,locked,lang,w,rackText}) {
  const t=words[lang], multipleBatches=racks.length>64;
  return <>
    <p>{w.labelScope}</p>
    <p data-print-selection aria-live="polite">{w.selected}: {selected.length}/64</p>
    {racks.length>0&&<div className="rc-inline-buttons">
      {multipleBatches ? <label>{t.batchHelp}{' '}
        <select data-label-batch aria-label={t.batch} disabled={locked} value=""
          onChange={event=>{
            if(event.target.value==='')return;
            const start=Number(event.target.value);
            setSelected(racks.slice(start,start+64).map(r=>r.id));
          }}>
          <option value="">{t.batch}</option>
          {Array.from({length:Math.ceil(racks.length/64)},(_,i)=>
            <option key={i} value={i*64}>{i*64+1}–{Math.min((i+1)*64,racks.length)} / {racks.length}</option>)}
        </select>
      </label> :
      <button type="button" data-label-all disabled={locked} onClick={()=>setSelected(racks.map(r=>r.id))}>{t.all}</button>}
      <button type="button" data-label-clear disabled={locked||!selected.length} onClick={()=>setSelected([])}>{t.clear}</button>
    </div>}
    <div style={{maxHeight:280,overflowY:'auto'}}>
      {racks.map(r=><label key={r.id} style={{display:'flex',gap:8,alignItems:'start',marginBottom:8}}>
        <input type="checkbox" data-print-label-rack={r.id} disabled={locked||selected.length>=64&&!selected.includes(r.id)}
          checked={selected.includes(r.id)} onChange={event=>{
            const checked=event.target.checked;
            setSelected(previous=>checked?[...previous,r.id]:previous.filter(id=>id!==r.id));
          }}/>
        <span>{rackText(r)}</span>
      </label>)}
    </div>
  </>;
}
