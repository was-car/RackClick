# I07 · rojo API real sobre candidata50

Ejecución nueva del 01.12.2026, inicio medido `2026-12-01T07:55:12.511464+00:00`. Windows11, PostgreSQL17.11, cluster nuevo y base sintética nueva, propietario y runtime diferentes. Runtime sin superusuario, creación de roles/bases, replicación, bypassRLS, CREATE del esquema ni tablas propias. LoopbackHTTP con MFA desactivado sólo en el laboratorio existente de pruebas.

**Resultado:1test,1failure,0errors.** El fixture creó por HTTP una Dose genérica de2RJ45 y2cables externos hacia dos endpoints. Después `device.update` recibió `internalTopology` con un nodo manual de datos1:1: devolvió200, pero no persistió `rackclickInternalTopologyV1`. La lectura de trazado con If-Match de la revisión actual devolvió404. La aserción falló en la propiedad reservada ausente, después de comprobar el fixture y consultar ambos comportamientos. Es el rojo esperado de función ausente en50, no un fallo de arranque, permisos o preparación.

Comando ejecutado desde `R=C:/RackClick_SVR/.local/github-installable-20261112/worktree`:

```powershell
C:/Python312/python.exe -B development/server/tests/test_i07_topology_api.py --workspace C:/RackClick_SVR --candidate C:/RackClick_SVR/.local/github-installable-20261112/worktree/.local/i06-7276-20261201/candidate50-i06 --expected-manifest-sha256 120919074a8b8591f16e3676d68838808bbc979183426edbcb9a3eff5fc1acb7 --output C:/RackClick_SVR/.local/github-installable-20261112/worktree/.local/i07-topology-api-red-20261201-a --case data-minimal
```

Pins verificados antes y después: manifest `120919074a8b8591f16e3676d68838808bbc979183426edbcb9a3eff5fc1acb7`, DLL `e66b56d22ee7bec817474ca20a4951b8f3daf099972e63439ed47555737de3f2`, frontend `5294fd87a263ec700a4901466535070f270b0db943f69997a62985cb128f4c0e`; los78archivos y el conjunto completo de la candidata permanecen exactos. Fuente del rojo `e4555e10319cbdf21ba1435c88bb1a4edab053fc950bf569a24488c9ea866a07`; copia exacta conservada bajo el output privado. Un cambio posterior del test no redefine esa ejecución.

Reutilización: `InventoryPostgres.setUp/hierarchy/device/connect/snapshot`, `MatrixLab.create_database/grant_runtime/environment`, `configure`, `pg_support.Lab/Client`, `EvidenceResult`. Ninguna dependencia instalada o cambiada. Expectativas derivadas del contratoI07 y de losUUID creados por HTTP, sin importar helpers de topología de producto. Consultados AGENTS, BRIEFING, decisiónI07, contratoI07 y contratos/evidencias de soporteI06. No se usan logs históricos como entradas.

Hallazgo de recepción **P2 funcional esperado de la línea50**: aceptar el campo tipado sin persistirlo no satisface el contratoI07. Este resultado habilita desarrollo contra el rojo; no certifica una candidata51 ni es una regresión acreditada de una versión que ya prometieraI07.

No ejecutados: verde51, IDC/catálogo, AC/ATS, atomicidad negativaI07, duplicado, revocación/concurrencia, compensación, import/export/backup, navegador o QAmanual. No producto/SQL/instalación/build/VM/D/QA real modificados. Sin commits/push. LaboratorioPG y procesosASP.NET detenidos al cerrar; duración19.781s. Rawlogs, fuentes, base y credenciales sintéticas permanecen privados en `.local`; este informe sólo contiene resultados saneados.

I07 tiene peso0. Este rojo no incrementa el índice43,50/100 del cierre restante ni constituye adopción o porcentaje global nuevo.
