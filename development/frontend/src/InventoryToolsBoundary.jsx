import {downloadInventoryToolReferences} from './inventory-tools-journal.ts';
import {inventoryToolsWords} from './inventory-tools-words.ts';
// Render failures retain no Error object, message, stack, command body or storage dump.
export class InventoryToolsBoundary extends React.Component{
 state={failed:false,downloadFailed:false};
 static getDerivedStateFromError(){return {failed:true};}
 componentDidCatch(){this.props.onFailure?.();}
 async rescue(){try{await downloadInventoryToolReferences(this.props.api,this.props.context);}catch{this.setState({downloadFailed:true});}}
 render(){if(!this.state.failed)return this.props.children;const w=inventoryToolsWords[this.props.lang]||inventoryToolsWords.en;return <section role="alert" data-p05-tools-recovery><p>{w.boundary}</p><p>{w.referencesHelp}</p><button type="button" data-p05-action="references.errorDownload" onClick={()=>this.rescue()}>{w.references}</button>{this.state.downloadFailed&&<p>{w.error}</p>}</section>;}
}
