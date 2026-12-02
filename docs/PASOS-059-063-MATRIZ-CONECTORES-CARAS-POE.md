# Pasos59–63 · matriz de conectores, caras, roles y PoE

30.11.2026. Ejecución del encargo de Wascar en el orden59→60→61→62→63. Los cinco pasos quedan cerrados técnicamente con [dictamen independiente favorable](../evidence/s1-20261130/i03-059-063-cierre/review/DICTAMEN-FINAL.md). No cambia el producto, la GUI aprobada, SQL, dependencias, instaladores o D.

## Resultado por paso

| Paso | Criterio íntegro | Evidencia y resultado |
|---|---|---|
|59 / I-03.02|Soportado, rechazado o limitado, sin imponer compatibilidad física por intuición.|[Matriz por ruta](I03-SOPORTE-RECHAZOS-Y-LIMITES.md) y JSON:23tipos actuales,10deRC9+13extensiones;529parejas de tipos,729tipo/rol y225sistemaDC/rol clasificadas por definición.21CLR y14Node focales pasan;1219descriptores,207definiciones,368elegibilidades y7controles de metadata ejecutados. No son529/729/225pruebas HTTP.|
|60 / I-03.03|Grupos con gn repetidos, conservación al editar y revalidación de cables/roles.|[Expediente PG](../evidence/s1-20261130/i03-03-grupos-roles/RESULTADOS.md):6casos distintos satisfechos,33controles HTTP incluyendo intentos, comparación de33tablas/revisión/auditoría/operaciones. IDs explícitos, dos grupos del mismo tipo, crecimiento/reordenación, roles compatibles, lote incompatible con rollback y hardware fijo/ámbitos.|
|61 / I-03.04|Presupuesto null/0/igualdad/exceso, valores heterogéneos/desconocidos, OFF/AC excluidos; sin nueva restricción de suministro.|[Cobertura](I03-PRESUPUESTO-POE-COBERTURA.md):8/8tests existentes y matriz19escenarios+368elegibilidades+6inválidos+99filas. Revisor distinto:8/8 y matriz con oráculo racional propio. Diferencia de suma decimal conRC9 declarada; desconocido no se convierte en0.|
|62 / I-03.05|Frontal/trasera persistente en candidata final, errores atómicos y revisión distinta.|[Resultados nuevos](../evidence/s1-20261130/i03-05-gui/RESULTADOS.json):3recorridos Edge/HTTP/PG17.11 PASS sobre pareja final49.92guardadosGUI para23tipos;33presets/452puertos y46genéricos, ambos lados; recarga/segunda cuenta/reinicio del proceso;9tablas exactas y negativos atómicos.|
|63 / I-03.06|Contraste del criterio completo, revisión independiente y aceptación manual sólo donde corresponde.|[Mapa de cierre](../evidence/s1-20261130/i03-059-063-cierre/COBERTURA.json) y dictamen global distinto. La aceptación de Wascar y el instalador Windows49 conservan sus propios pendientes.|

## Reutilización y candidata

Se revisaron primero contrato/aceptación, la referencia58, las reglas actuales y los arneses ya existentes. No se repitieron builds o grandes suites anteriores por inercia. Las notas de investigación y fuentes/versiones de59/61 y `FUENTES-Y-COMANDOS.json` de62 registran la decisión de reutilizar Node/EdgeCDP, Npgsql/PG17 y reglas actuales, sin bibliotecas o instalaciones nuevas.

La referencia RC9 adoptada permanece inmutable:33presets,84definiciones y452puertos. Seis presets no declaran puertos; se conservan vacíos en esa dimensión. No se les añaden terminales porque su nombre sugiera alimentación. Los númerosgn no se convierten en identidad: mandaUUID/grupo.

La candidata técnica es una copia completa fijada de servidor49, frontend, SQL y dependencias ya construidos en el worktree de ejecución. [Manifiesto77archivos](../evidence/s1-20261130/i03-05-gui/CANDIDATA-LAB49.json):

- Servidor: `92b5a962fddbf4dcf2c4e146e81d0d7f5dee6adcd76aa0902239160e490e735d`.
- Frontend: `5294fd87a263ec700a4901466535070f270b0db943f69997a62985cb128f4c0e`.
- CSS: `259db36410d51571cc567331bad6852dbbe67871ab64273a992b8affc06c14f7`.
- SQL49: `4790a72d31470e40a883a150f6a7c5d4008725ceaf951d8cd7fef5c567dba058`.

Los laboratorios tienen bases/cuentas nuevas, propietario y runtime separados. El adaptador de ensayo usa la CLI49 `prepare-runtime`, sin ampliarDML de las21tablas de evidencia aUPDATE/DELETE. El runtime no es propietario, superusuario ni tieneDDL. MFA queda desactivado sólo en estos hosts sintéticos. Se detienen todos sus servidores y clústeres al terminar. No se consulta ni modifica D, ninguna VM, servicios instalados o QA personal.

## Qué se comprobó realmente en62

1. Repetición del recorrido existente de puerto conectado:OFF conservando17.5W, rear/front/auto/rear mediante menú contextual,UUID/grupo/cable intactos, tooltip e indicador, recarga y otra cuenta. Se rechazan lote con grupo incorrecto después de un primer elemento válido y cara inválida con422y estado idéntico. Lector/técnico sin capacidad403, cliente invisible404. Reinicio del proceso y9tablas exactas.
2. ResumenPoE existente:plegable, advertencia visible cerrado, null/0/decimales/unknown/OFF/AC/disabled/faulty, cambioGUIOFF→ON, actualización presupuestaria por otra sesión, permisos, recarga, EN/DE/ES y390px. La escritura de presupuesto de este recorrido esHTTP; los campos decimales se comprueban y cancelan, no se presentan como guardadosGUI. Reinicio del proceso y9tablas exactas.
3. Foco nuevo ortogonal:33presets reales (27conpuertos,6sinpuertos) y23dispositivos genéricos con2puertos cada uno. Se comprueba cadaUUID visible en frontal/trasera por regla automática. Cada uno de los23tipos recorre front→rear→auto→final porGUI:92commits, con lectura del proyecto completo y revisión después de cada guardado.23conexiones de la misma familia se crean porAPI, más1cable de seed;24cables quedan idénticos. Otra cuenta lee ambos lados de todos los racks, se recarga y se reinicia su servidor con9tablas exactas.

Preparación medianteSQL no equivale a creación medianteGUI. Reiniciar el proceso de laboratorio no es reiniciarWindows. Las capturas son de viewport; las del rack de23dispositivos muestran su tramo inferior tras editar, y no son una certificación visual de todos los modelos comerciales. Las asercionesDOM comparan el conjunto completo de puertos del rack.

El recibo heredado `legacy-face-browser.json` conserva literalmente el límite inglés «No real QA/PG or Windows restart». El navegador no acredita por sí solo PostgreSQL: el runner Python sí ejecutó PostgreSQL17.11 de laboratorio y lo registra en su recibo separado. La frase no niega esa ejecución; no se usó la base de QA real ni se reinició Windows. Se conserva el recibo original y se aclara aquí su alcance.

## Intentos y límites conservados

- 60:el primer intento fue5PASS/1FAIL porque el fixture esperaba403donde la invisibilidad por ámbito exige404. Sólo se corrigieron tres expectativas y se repitió ese caso:1PASS. No se afirma una repetición6/6sobre el último runner.
- 62matriz01:mi fixture esperaba409sin clasificaciónDC y la aserción falló sin registrar el status exacto. Los intentos siguientes confirman200:la rutaHTTP interpreta valores de sistema ausentes/null dentro de `properties={}` como `dc`; con roles opuestos conecta. La función pura `FamilyL.PowerPair(null)` rechaza: son fronteras distintas. Se conserva la base parcial del primer intento, incluidos sus commits anteriores; cada intento siguiente usa una base nueva.
- 62matriz02:esperaba33presets con puertos, pero son27y6sinpuertos. Se corrigió el fixture; la matriz03 completa pasa. No hubo cambios de producto para esos verdes. Logs, fuentes anteriores y diferencias quedan privados o sanitizados según su contenido.
- **L59-02:**la definición de plantilla privada acepta roles direccionales sólo para `power`; `power_dc` queda `unspecified`. Se clasifica soporte parcial de esa ruta y no se ocultaDC del universo. No se afirma cerrado ese límite funcional por cerrar la cobertura.
- Legacy genérico y hardware fijo tienen políticas distintas. Una pareja permitida por la aplicación no certifica medio, transceptor, pinout, polaridad, suministro, circuito ni continuidad interna; `declaredPassthrough` no implementa trazado.
- Los límites de formulario/servidor y la validación presupuestaria preexistente de creación de catálogo están identificados en61. No se añade una regla de bloqueo por sobrepasarPoE ni se confundewatts desconocidos con0.
- No se ejecutó todo el producto cartesiano porHTTP ni todas las geometrías de fabricantes. Cada dimensión prometida se liga a definición y pruebas focales o a un límite explícito, según el criterio congelado.

## Cierre y continuidad

La cobertura nueva no habilita casos manuales sólo por existir en fuentes. CatálogoQA, guía y resultados de Wascar se conservan por hash. Tampoco sustituye el instalador actual, actualizaGitHub o adopta el servidor. El ledger sólo puede acreditar59–63 después del dictamen distinto; sus textos, pesos y baselinev4 permanecen intactos.

Próximo paso numerado:64/I-04.06, repetir sólo focos afectados en candidata final con segunda cuenta/reinicio, revisión y guiones faltantes. Los subpasos anteriores deI04 ya tienen evidencia; se revisará antes de implementar. La integración instalada49,QAmanual/aceptación final y el límite de ediciónDC siguen visibles en sus ámbitos; no obligan a repetir la instalación de D para dar por verificada esta matriz técnica.

Contabilidad conciliada: sólo59–63 pasan de pending a done, +25/12 puntos. **Cierre del trabajo restante:3209/84=38,20/100**, antes1517/42=36,12/100.86subpasos cerrados,194pendientes y14resultados técnicos completos. No es un porcentaje global del producto. Baselinev4,53resultados,280subpasos y fingerprint permanecen intactos.
