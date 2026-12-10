# Windows network maintenance · Cambio de red · Netzwerkwechsel

## English

This source operator was tested on a Windows Server lab installation with schema 48. Online19 and Online20 ship with their network-change entry disabled. A Windows admin using the reviewed operator must identify the installation by its UUID, bind IPv4, public DNS name or IP, permitted client subnet and current HTTPS and PostgreSQL ports. Choose an address already configured on the server. Have local console access and a verified backup before the maintenance window.

## Español

El operador de fuentes se probó en un servidor Windows de laboratorio con esquema 48. Online19 y Online20 tienen la entrada de cambio de red deshabilitada. Como administrador de Windows, toma del recibo el UUID y los dos puertos actuales. Elige la dirección IPv4 ya configurada en Windows, la subred autorizada y el nombre DNS o IP que usarán los clientes. Prepara una copia de seguridad comprobada y acceso a la consola local para la ventana de mantenimiento.

## Deutsch

Der Operator aus dem Quellcode wurde auf einem Windows-Testserver mit Schema 48 geprüft. Der Netzwerkwechsel ist im Lieferumfang von Online19 und Online20 deaktiviert. Übernimm als Windows-Administrator die UUID und beide vorhandenen Ports aus dem Installationsbeleg. Wähle eine bereits konfigurierte lokale IPv4-Adresse, das zugelassene Clientnetz und den DNS-Namen oder die IP für den Browser. Halte für das Wartungsfenster eine geprüfte Sicherung und lokalen Konsolenzugriff bereit.

## Windows PowerShell 5.1

Open Windows PowerShell as administrator in the directory containing the [network operator](../tools/windows/server-install/Set-RackClickInstanceNetwork.ps1) and its [MFA helper](../tools/windows/server-install/RackClick.MfaRuntime.ps1). Check file hashes against the reviewed selection before running the preflight.

```powershell
$operator = (Resolve-Path -LiteralPath '.\Set-RackClickInstanceNetwork.ps1').Path
$network = @{
    InstallationId = Read-Host 'Installation UUID'
    BindAddress    = Read-Host 'Local IPv4'
    PublicHost     = Read-Host 'Public DNS or IP'
    AllowedSubnet  = Read-Host 'Allowed client subnet (CIDR)'
    HttpsPort      = [int](Read-Host 'Current HTTPS port')
    PostgresPort   = [int](Read-Host 'Current local PostgreSQL port')
}
& $operator @network -CheckOnly
if ($LASTEXITCODE -ne 0) { throw 'Preflight failed' }
```

| | After the preflight returns `network_check_passed` |
|---|---|
| EN | Check the UUID and ports. To apply the network change during the maintenance window, run `& $operator @network -EnsureRunning` once. Verify the backup, log in from a separate client and check a known customer. If the CA changed, distribute its public certificate and verify its fingerprint independently. |
| ES | Comprueba el UUID y los puertos. Para cambiar la red durante el mantenimiento, ejecuta una vez `& $operator @network -EnsureRunning`. Verifica el backup, entra desde otro equipo y abre un cliente conocido. Si cambió la CA, distribuye su certificado público y contrasta su huella por otro canal. |
| DE | Prüfe UUID und Ports. Führe für den Wechsel im Wartungsfenster einmal `& $operator @network -EnsureRunning` aus. Prüfe die Sicherung, melde dich von einem zweiten Rechner an und öffne einen bekannten Kunden. Bei geänderter CA verteile ihr öffentliches Zertifikat und gleiche den Fingerabdruck über einen zweiten Kanal ab. |

[TLS renewal and recovery · Renovación y recuperación · Erneuerung und Wiederherstellung](WINDOWS-TLS-RENEWAL.md)
