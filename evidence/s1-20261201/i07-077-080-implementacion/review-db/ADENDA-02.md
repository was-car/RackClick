# Adenda de revisión DB · fuentes corregidas051

01.12.2026. Revisión en lectura tras los fallos reales de PostgreSQL comunicados por el coordinador/agente DB. La revisión estática anterior no ejecutó ni interpretó PL/pgSQL y no detectó esos dos defectos. Se conserva `REVIEW.md` y `static-result-01.json` como registro histórico de ese límite.

Cambios releídos en `CORRECCION-051.diff`: paréntesis en la expresión CASE de comparación de rol AC y condiciones IF anidadas por TG_TABLE_NAME para no resolver NEW.properties al dispararse desde inventory_port_group. Nueva fuente SQL051 SHA256 `003cd13ae6b0422ddb263ef8ecd07dfb7a692bd45b5f5f8449c81bfb7544e42d`. Sin alterar SQL001–050 ni crear un perfil nuevo de journal.

P2 de reorder corregido: `InventoryDevices.Device` rechaza internalTopology fuera de device.update antes de su rama device.reorder. Control propio repetido sobre fuentes actuales: **21/21 controles estáticos**, guardado en `static-result-02.json`; incluye SHA256 actuales de20fuentes, confirmación de estabilidad durante el comando y firma string del helper. El P2 de `REVIEW.md` queda cerrado por inspección del cambio, pendiente de prueba HTTP del coordinador. La firma de transporte previamente hallada también permanece corregida.

Los ensayos PG17.11 de bootstrap/native/runtime/ACL/colisiones que informa el implementador pertenecen a `db51/diagnose51-a/b-result.json`, no a ejecuciones de este revisor. La candidata51-01 se conserva como intento fallido; esta adenda no la acepta retroactivamente ni acredita el binario51-02 por leer fuentes. Los recorridos API/native/build de51-02 corresponden al coordinador.

No ejecutado por este revisor: build, PostgreSQL, migración, HTTP, restore o navegador. Única ejecución de esta adenda: comprobación estática propia, sin escritura de producto. No se halló un nuevo P1/P2 estático en el diff corregido; continúa pendiente el resultado real del laboratorio.
