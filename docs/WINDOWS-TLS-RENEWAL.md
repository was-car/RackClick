# HTTPS renewal and recovery · Renovación y recuperación · Erneuerung und Wiederherstellung

## English

For the schema 48 lab installation, keep the same UUID, addresses, subnet and ports when renewing. Use the reviewed operator and the populated `$network` from the [network preflight](WINDOWS-NETWORK-MAINTENANCE.md). Check with `& $operator @network -RenewCertificate -CheckOnly`. After a successful check, apply during the maintenance window with `& $operator @network -RenewCertificate`. Expect `certificate_renewal_verified` and `readiness=ready`. Verify the new CA fingerprint, trust its public certificate on a separate client, connect using the expected hostname and sign in.

Keep the encrypted PFX and its password under private custody. The database backup alone cannot restore the TLS identity. For a lost key, restore a protected copy for the same installation, including its access permissions, then verify the served fingerprint over a new trusted connection. If the key cannot be recovered, replace the identity through local administration.

## Español

En la instalación de laboratorio con esquema 48, conserva UUID, direcciones, subred y puertos. Utiliza el operador revisado y el bloque `$network` de la [comprobación de red](WINDOWS-NETWORK-MAINTENANCE.md). Comprueba con `& $operator @network -RenewCertificate -CheckOnly`. Si pasa, aplica durante el mantenimiento con `& $operator @network -RenewCertificate`. Espera `certificate_renewal_verified` y `readiness=ready`. Contrasta la huella de la nueva CA, confía en su certificado público en otro equipo y abre sesión mediante el nombre previsto.

Custodia el PFX cifrado y su contraseña. Para recuperar la identidad TLS se necesita una copia privada de esa instancia, además del backup de datos. Restaura los permisos del servicio y comprueba la huella en una conexión nueva que valide la cadena y el nombre. Si la clave se perdió por completo, prepara otra identidad desde la administración local.

## Deutsch

Behalte auf der Laborinstallation mit Schema 48 UUID, Adressen, Subnetz und Ports bei. Verwende den geprüften Operator und die ausgefüllte Variable `$network` aus der [Netzwerkprüfung](WINDOWS-NETWORK-MAINTENANCE.md). Prüfe zunächst mit `& $operator @network -RenewCertificate -CheckOnly`. Führe nach erfolgreicher Prüfung im Wartungsfenster `& $operator @network -RenewCertificate` aus. Erwartet werden `certificate_renewal_verified` und `readiness=ready`. Prüfe den Fingerabdruck der neuen CA, richte ihr öffentliches Zertifikat auf einem zweiten Rechner als vertrauenswürdig ein und melde dich unter dem vorgesehenen Hostnamen an.

Bewahre die verschlüsselte PFX-Datei und ihr Kennwort geschützt auf. Für die TLS-Wiederherstellung ist zusätzlich zur Datenbanksicherung eine geschützte Kopie derselben Installation erforderlich. Stelle auch die Dienstberechtigungen wieder her und prüfe den Fingerabdruck über eine neue Verbindung mit gültiger Vertrauenskette und passendem Hostnamen. Ist der Schlüssel verloren, muss über die lokale Verwaltung eine neue Identität eingerichtet werden.

[Dashboard upload · Subida desde el dashboard · Upload im Dashboard](HTTPS-CERTIFICATES-STATUS.md)
