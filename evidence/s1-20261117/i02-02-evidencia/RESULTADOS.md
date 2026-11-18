# I-02.02 · Resultado de definición

17.11.2026. **Definición aceptada por revisión independiente.** Definición técnica, no implementación de producto.

Se entregan el contrato `docs/CONTRATO-EVIDENCIA-Y-CONSENTIMIENTO-GRUPOS-I02.md`, su perfil `docs/PERFIL-EVIDENCIA-GRUPOS-V2-I02.json`, el plan y el paso 53. V05–V08 quedan definidas, no disponibles: mixtos, metadatos/orden, retype compatible y reservas. V1 estricta y las tres variantes puras existentes siguen intactas.

La evidencia v2 propuesta conserva filas completas antes/después y anclas externas, IDs y deltas exactos, con manifiesto/partes append-only en la transacción original. Sus cotas conservan todo el forward; las partes de 65536 bytes acotan memoria y no recortan el volumen permitido. El suplemento v1 reservado es observación actual ligada al digest viejo, no una reescritura de historia.

El consentimiento nuevo tiene tres fases y estado servidor ligado a identidad, sesión, ámbito, original/dirección, revisión, evidencia, impacto y lista exacta de reservados. Hay caducidad de 300 segundos medida después de locks, consumo transaccional y replay del recibo ya confirmado bajo autorización vigente. El cuerpo permanece operationId; una referencia pública separada se incluye en el digest v2, sin secretos en journal. Reserva no equivale a ocupación ni se cancela al confirmar; se contempla también el puerto reservado ausente a restaurar.

## Verificación y alcance real

- Investigación previa en fuentes y evidencia de 52/I01, OWASP y PostgreSQL 17; ver [INVESTIGACION.md](INVESTIGACION.md).
- [24 escenarios de diseño](ESCENARIOS-DE-DISENO.json) para contraste del revisor: son decisiones requeridas, **no pruebas de producto ejecutadas**. Sus pruebas quedan pendientes en I-02.05.
- El control estático/documental se conserva en `CONTROL-DEFINICION.json`, con fuentes medidas en `FUENTES.json`. No se acredita persistencia nueva por analizar documentos.
- Se preservan 194 archivos de evidencia previa, 644 fuentes de la raíz y 656 de R, 2021 payloads congelados y los cinco archivos Online20. QA/catálogos/guías y los dos documentos revisados de 52 no cambian.
- D y las demás VM no se consultan ni modifican. Sin build, producto, SQL, dependencias, servicios, cuentas, claves, certificados, instalación, commit, push o publicación nuevos.
- Se conserva la observación histórica del harness 46 (exit 1, restauración global no demostrada) y los 297 hallazgos clasificados del scanner 47; un control nuevo no borra ese historial.

## Crédito y continuación

Con la revisión favorable, sólo I02.02 pasa de pending a done con peso fijo 5/12: 706/21 + 5/12 = 953/28 (34,04/100), 76 done / 204 pending / 0 in_progress. Los seis hitos de I02 siguen igual: sólo definición done. Siguen 12 resultados técnicos completos; no cierre de I02, aceptación de Wascar o porcentaje global nuevo.

I-02.03 debe concretar almacenamiento/migración, comparación y locks/digest/adaptador; I-02.04 implementa, I-02.05 prueba producto/GUI/volúmenes completos y I-02.06 revisa el conjunto. No se afirma que la v2, la cabecera, nuevos endpoints o consentimientos estén instalados.

[Revisión independiente](review/DICTAMEN.md). Sólo definición I-02.02; no implementación, disponibilidad o aceptación de I02 completo.
