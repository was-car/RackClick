"""Re-execute only the existing room-move focus on the same I04 candidate."""
import sys,hashlib,json,difflib
from pathlib import Path
from test_i04_final_candidate_gui import CASES,main
import test_room_device_move_gui as room

original_run=room.run_isolated
def visible_browser(command,**kwargs):
 source=Path(command[1]);value=source.read_text('utf-8')
 prefix="async function open(tab,id,move='Mover'){"
 assert value.count(prefix)==1
 addition=r"""
 const observed=await tab.evaluate(`(()=>{const a=document.querySelector('[data-room-device-id="${id}"]');return{lang:document.querySelector('.rc-settings select')?.value,open:!!document.querySelector('[data-hierarchy-details]')?.open,buttons:[...a.querySelectorAll('button')].map(b=>b.textContent)}})()`);
 await writeFile(path.join(out,'room-entry-'+move+'.json'),JSON.stringify(observed,null,2));
 await tab.evaluate(`(()=>{const labels=['Gestionar infraestructura','Manage infrastructure','Infrastruktur verwalten'];const b=[...document.querySelectorAll('.rc-inventory-toolbar button')].find(e=>labels.includes(e.textContent.trim()));if(!b)throw Error('Manage control missing');if(!document.querySelector('[data-hierarchy-details]')?.open)b.click()})()`);
 await tab.wait(`document.querySelector('[data-hierarchy-details]')?.open===true&&[...document.querySelector('[data-room-device-id="${id}"]').querySelectorAll('button')].some(b=>b.textContent===${JSON.stringify(move)}&&b.getBoundingClientRect().height>0)`,'visible translated move');
 """
 adapted=value.replace(prefix,prefix+addition).replace("'./browser-client-changes-support.mjs'",json.dumps((source.parent/'browser-client-changes-support.mjs').as_uri()))
 out=Path(kwargs['env']['RACKCLICK_TEST_OUTPUT']);entry=out/'room-current-navigation.mjs';entry.write_text(adapted,'utf-8')
 (out/'room-navigation.diff').write_text(''.join(difflib.unified_diff(value.splitlines(True),adapted.splitlines(True),fromfile='existing-room-scenario',tofile='visible-translated-room-entry')),'utf-8')
 (out/'room-adapter.json').write_text(json.dumps(dict(originalSha256=hashlib.sha256(source.read_bytes()).hexdigest(),actualSha256=hashlib.sha256(entry.read_bytes()).hexdigest(),reason='Open current disclosure and await visible translated control before clicking; unchanged product'),indent=2)+'\n','utf-8')
 command=list(command);command[1]=str(entry);return original_run(command,**kwargs)

if __name__=='__main__':
 CASES['room-move']=('test_room_device_move_gui',[])
 room.run_isolated=visible_browser
 raise SystemExit(main())
