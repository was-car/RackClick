# Corrección de bytes anclados tras la publicación · 02.12.2026

La primera publicación `5fbe3898e691b436e4fdf295884b23ab617053cc` ya había subido cuando la revisión posterior contrastó también bytes raw del árbol contra el índice. Git había normalizado CRLF de12archivos; el manifiesto público describía correctamente el índice, pero cuatro archivos raíz tenían además compromisos de hashes raw en la evidencia: BASELINE-SOURCES.json, PUBLICATION-TRANSFORMS.json, GUIA-QA-I04.html y GUIA-QA-I05.html. La comprobación previa no había aplicado esa segunda relación a los4archivos. No se ocultó ni se reescribió el primer commit.

Se añade `-text` sólo a esas cuatro rutas en.gitattributes y se vuelven a incorporar sus bytes originales. No se normalizan los hooks de shell a CRLF ni los otros8archivos, cuyos bytes Git ya describía correctamente el manifiesto. Las543fuentes de producto y1428entradas del build siguen exactas; no hay cambio funcional ni necesidad de otra compilación. Los18PNG, los50clientes, los idiomas y los paquetesWindows permanecen iguales.

El foco independiente da4FAIL sobre5fbe389 y4PASS sobre el índice corregido. Un checkout-index nuevo con core.autocrlf=false conserva los4archivos raw exactos. ANCHORS.json fija antes/después, mismo texto salvo EOL y hashes. PUBLIC-SELECTION.json se regenera para el nuevo índice. La evidencia anterior y su sello0be73f77ffb27f9e1fcb83e3dc0355083b9f9bdfaf818c3403d718d1934c17c1 se conservan intactos.

Se conserva el análisis de seguridad anterior: segundo escaneo de selección1140archivos dio91hallazgos con exactamente los mismos contextos que el primer escaneo revisado; sólo cambió el orden. No se convierte en cero avisos. El historial2490mantiene su límite. Esta corrección tiene su escaneo staged propio antes de un segundo commit normal, sin force ni cambio de tags/releases/visibilidad.

No se accede a D/VM/laboratorio55018 ni se modifica el ledger:55,07/100 del cierre restante. El recibo local posterior registra el commit correctivo real y la comprobación de GitHub.
