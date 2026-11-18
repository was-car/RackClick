# Investigación previa · I-02.02 · 17.11.2026

Antes de redactar se revisaron contrato§6, catálogo/contrato y dictamen52, captura `InventoryGroupEditEvidence`, handlers puros, `InventoryImpact`/preview, `InventoryConnections.ConfirmReserved`, `InventoryJson.Properties/Canonical` y el despachador. Captura v1: formatVersion1/complete, grupos/puertos/cables/endpoints, límite8388608bytes. Grupos forward:32×96=3072puertos; los lectores puros exigen delta acotado. Reservas usan conjunto exacto de UUID; la inversa de reducción pasa confirmación vacía y por ello no admite reservados.

El preview vigente produce `Secrets.Digest` sobre JSON canónico de actor/cliente/revisión/tipo/payload/impacto. Es SHA256 determinista, noHMAC ni credencial de un solo uso; no tiene TTL/consumo registrado. Su autorización actual sigue siendo la de sesión/ámbito/capacidad, no el conocimiento de ese digest. No se etiqueta como vulnerabilidad nueva o se modifica ese mecanismo por este paso.

Fuentes primarias consultadas:

- [OWASP Transaction Authorization](https://cheatsheetseries.owasp.org/cheatsheets/Transaction_Authorization_Cheat_Sheet.html): contexto de transacción verificable en servidor, datos reconocibles, transiciones y vigencia limitada. Se adapta como reconocimiento de impacto, no firma bancaria, segundo factor o prueba de presencia humana. No se copia código o requisito de infraestructura.
- [PostgreSQL17, funciones de fecha/hora](https://www.postgresql.org/docs/17/functions-datetime.html): `clock_timestamp()` observa tiempo real durante la transacción; el inicio de transacción no mide una espera posterior. Decisión: reloj de DB tras locks y antes de commit. La documentación no fija los300segundos; son elección técnica del lote.
- Se reutilizan Microsoft CompensatingTransaction y RFC9110 ya contrastados en52, sin renovar dependencias o cambiar versiones.

Alternativas descartadas: mezclar campos nuevos dentro de v1 y confiar en un flag/snapshot del navegador. Se define manifiesto v2/partes completas y registro de consentimiento servidor, conservando lectores v1. La referencia pública de consentimiento no es credencial; sesión/CSRF/ámbito/capacidad siguen autorizando. Se liga fuera del payload cerrado a operationId y forma parte del perfil de digest/journal v2; no se persiste secreto de sesión/CSRF.

No se aplica DDL, captura nueva a una DB real o cambio de código. Los escenarios se comprueban como contrato, no como tests del producto.194archivos de evidencia y fuentes644/656/paquetes se preservan; D y todas las VM permanecen fuera de la tanda.
