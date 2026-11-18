# Reproducción del foco F-11.01

Ejecutar en checkout de desarrollo separado, con las herramientas fijadas por `development/toolchain.lock.json`. No conectar a D ni a una base existente. No instalar bibliotecas nuevas. Las pruebas Node no requieren DB.

```powershell
$nodeF11 = '<ruta local al Node 24.21.0 fijado>'
& $nodeF11 --test development/frontend/tests/authentication-coordinator.test.mjs
if ($LASTEXITCODE -ne 0) { throw 'Foco fallido' }
$ficherosF11 = @(Get-ChildItem -LiteralPath development/frontend/tests -Filter '*.test.mjs' -File | Sort-Object FullName | Select-Object -ExpandProperty FullName)
& $nodeF11 --test @ficherosF11
if ($LASTEXITCODE -ne 0) { throw 'Regresion fallida' }
```

El rojo registrado usa la copia anterior de `api.ts` fbb444ee506a20e3baf991bc4e290dcc5ad194fdfdd7bb1ec2bdc6aa841a1242, con el mismo test17. No reemplazar el archivo de un árbol concurrente para repetirlo: preparar otra copia privada. El revisor lo repitió con un import dirigido a esa referencia.

## Browser/PG: entorno explícito de laboratorio

- Crear clúster nuevo mediante el `pg_support.Lab` existente (PG17.11 fijado); obtener su conexión administrativa sólo en memoria/entorno privado. Los fixtures crean sus propias DB y roles; detener el clúster propio en finally. No usar un servicio PostgreSQL ajeno.
- Construir frontend en esa copia de trabajo con esbuild0.25.10 y la configuración de `build.mjs`: entry `src/ServerApp.jsx`, `bundle:true`, `target:es2020`, `minify:false`, `legalComments:inline`. Conservar index/vendor/fonts/css de la misma distribución revisada. En esta ejecución se verificaron18archivos y una única diferencia enapp.js, sin modificar `dist` ni edición20.
- Definir privadamente `RACKCLICK_TEST_PG_ADMIN`. Para login: `RACKCLICK_MFA_GUI_FRONTEND` y `RACKCLICK_MFA_GUI_OUTPUT`. Para recuperación: `RACKCLICK_P3_FRONTEND`, `RACKCLICK_P3_REPOSITORY` y `RACKCLICK_P3_MFA_OUTPUT`. Ambas rutas frontend deben señalar a la variante recién construida; directorios de salida nuevos. El Node fijado debe estar disponible en `.local/node-v24.21.0-win-x64/node.exe` del checkout, como exige el fixture de login.
- Ejecutar la QualityDLL de la misma fuente/build48 con el SDK/runtime fijado, sin compilar de nuevo si sus hashes siguen siendo768df75e… servidor y3ed63348… tests. Si se recompila, registrar nuevas identidades y binlog privado; no atribuirle el recibo viejo.

Filtro real utilizado con `dotnet vstest`, no una simulación de navegador:

```text
FullyQualifiedName=RackClick.Quality.Tests.MfaBrowserGuiTests.BrowserEnrollsThenRequiresSecondFactorOnTheNextLogin|FullyQualifiedName=RackClick.Quality.Tests.MfaRecoveryHttpTests.BrowserCanGenerateCodesAndRecoverOnlyThroughNewAuthenticatorEnrollment
```

Usar `/TestCaseFilter:<filtro>`, `/Logger:trx;LogFileName=result.trx`, `/ResultsDirectory:<salida privada>`. Se eligió la DLL previamente compilada porque no cambia C#. No omitir los opt-ins: una omisión no acredita el recorrido. Leer los dos JSON de navegador, no sólo el exit del proceso. El fixture usa Edge real/CDP y Kestrel loopbackHTTP con proveedor DI; no Windows Service/DPAPI/TLS.

El ejecutor privado de esta tanda registró2FactsPASS y cerró su clúster. El recibo no mide el hash del frontend al arrancar; el vínculo se verifica después mediante ejecutor, inputs, fuentes y bytes actuales. Para una repetición futura, registrar también ese hash antes de lanzar, sin modificar recibos históricos.
