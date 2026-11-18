# Verificar I-02.04 sin VM ni instalación

Requiere Windows, Python3.12 y las herramientas fijadas en development/toolchain.lock.json ya instaladas bajo .local. No usa D ni servicios Windows. Los dos auxiliares crean clústeres PostgreSQL nuevos con credenciales aleatorias, escriben diagnósticos privados bajo .local y detienen sólo sus propios procesos. No copies ni publiques esa carpeta.

Compila el proyecto de pruebas con el SDK10.0.401 fijado y un binlog privado por invocación. Si falta restore, usa --locked-mode; no cambies versiones. Ejemplo desde la raíz, sustituyendo la ruta del ejecutable por la de tu instalación fijada:

```powershell
$toolchain=Get-Content -LiteralPath 'development/toolchain.lock.json' -Raw|ConvertFrom-Json
$sdk=$toolchain.components|Where-Object id -eq 'dotnet'
$dotnet=Join-Path '.local' (Join-Path $sdk.installDirectory $sdk.executable)
$logs=Join-Path '.local' ('i0204-build-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $logs|Out-Null
& $dotnet restore development/server/tests/RackClick.Quality.Tests/RackClick.Quality.Tests.csproj --locked-mode (('-bl:'+ (Join-Path $logs 'restore-{}.binlog')))
if($LASTEXITCODE -ne 0){throw 'Restore falló; conserva el binlog privado.'}
& $dotnet build development/server/tests/RackClick.Quality.Tests/RackClick.Quality.Tests.csproj -c Release --no-restore (('-bl:'+ (Join-Path $logs 'build-{}.binlog')))
if($LASTEXITCODE -ne 0){throw 'Build falló; no ejecutes un binario antiguo.'}
$app='development/server/src/RackClick.Server/bin/Release/net10.0'
$hash=(Get-FileHash -LiteralPath (Join-Path $app 'RackClick.Server.dll') -Algorithm SHA256).Hash.ToLowerInvariant()
python -B tools/verify_inventory_compensation_suite.py --focus all --expected-server-sha256 $hash
if($LASTEXITCODE -ne 0){throw 'Suite falló; conserva el resultado privado.'}
python -B tools/verify_inventory_compensation_roundtrip.py --application-directory $app --expected-server-sha256 $hash
if($LASTEXITCODE -ne 0){throw 'Roundtrip falló; conserva el resultado privado.'}
```

El foco all incluye componentes, originales/inversas, HTTP, legado y fronteras. integration ejecuta sólo los recorridos integrados; large sólo las siete fronteras. No usa los controles privados del revisor. La cifra966 registrada incluía12controles de revisión enlazados temporalmente, y excluía las siete fronteras ejecutadas aparte: no esperes que todo clon tenga966casos.

La batería específica48→49 de26casos usa un laboratorio inicializado con el binario48 congelado y aplica49 en transacciones de ensayo. No debe ejecutarse contra una base existente del usuario. Su evidencia se conserva aparte; el roundtrip público prueba un origen49 real. Los auxiliares no validan HTTPS, arranque de servicio, instalador Windows, interfaz gráfica ni QA/adopción.
