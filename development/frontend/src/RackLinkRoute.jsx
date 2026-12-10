import {allows} from './api.ts';
import {readRackLink} from './inventory-rack-link.ts';
import {inaccessibleRack} from './RackInventoryQr.jsx';

// Mounted only after sign-in and the authorised customer list have loaded.
export function RackLinkRoute({session,customers,activeId,navigation,openCustomer,lang,blocked}) {
  const [target,setTarget]=React.useState(()=>readRackLink(window.location.hash));
  const [unavailable,setUnavailable]=React.useState(false);
  React.useEffect(()=>{
    const changed=()=>{setUnavailable(false);setTarget(readRackLink(window.location.hash));};
    window.addEventListener('hashchange',changed);
    return ()=>window.removeEventListener('hashchange',changed);
  },[]);
  React.useEffect(()=>{
    if (!target || blocked) return;
    const finish=missing=>{
      setUnavailable(missing);setTarget(null);
      if (missing && activeId) openCustomer(null);
      const current=readRackLink(window.location.hash);
      if (current?.customerId===target.customerId && current.rackId===target.rackId)
        history.replaceState(history.state,'',location.pathname+location.search);
    };
    if (!customers.some(customer=>customer.id===target.customerId) || !allows(session,'inventory.read',target.customerId)) {
      finish(true);return;
    }
    if (activeId!==target.customerId) {openCustomer(target.customerId);return;}
    if (navigation?.customerId!==target.customerId || navigation.blocked) return;
    // The rack list is produced by the existing scoped GET /customers/{id}/project.
    if (!navigation.racks.some(rack=>rack.id===target.rackId)) {finish(true);return;}
    navigation.onRack(target.rackId);
    finish(false);
  },[target,blocked,session,customers,activeId,navigation,openCustomer]);
  return unavailable ? <p role="status" data-rack-link-unavailable>{inaccessibleRack[lang]??inaccessibleRack.en}</p> : null;
}
