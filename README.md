# RackClick

The source snapshot includes customer document profiles, rack QR/exports, multilingual display preferences and HTTPS certificate administration for the separate Windows lab. [Certificate administration and availability](docs/HTTPS-CERTIFICATES-STATUS.md) · [Numbered development plan](docs/PLAN-PUBLICO-271.html).

**[English](README.md) · [Deutsch](README.de.md) · [Español](README.es.md)**

**Detailed HTML manual by profile:** [download ZIP](https://github.com/was-car/RackClick/raw/refs/heads/main/docs/manual/RackClick-Manual-EN-DE-ES-03.zip) · [how to open it](docs/manual/README.md). Installation, administrator, technician, customer-scoped user and MFA: 62 chapters, 215 steps per language and illustrated screenshots.

RackClick documents a network as people encounter it: **customers, rooms, racks, devices and their actual ports**. Open a rack, switch between front and rear, and select two compatible ports with **Click–Click** to document a cable. Follow that cable through the customer's infrastructure without losing the physical context.

The server stores shared inventory in PostgreSQL and checks each user's customer scope and permissions. Its hierarchy is **Systemhaus → customers → sites → buildings → rooms → racks → devices → ports and connections**. Wall outlets and room end devices are included.

![RackClick rack view with numbered controls](docs/images/guide51/02-rack-en.png)

## Start with the current 50-customer demo

Follow **[First steps: download, run and explore](docs/FIRST-STEPS.en.md)**. The illustrated guide covers opening PowerShell, prerequisites, building the current sources, reading your locally generated login, and the first rack, device and backup operations.

The current source version uses **schema 52**. Its new `tools/start_demo50.py` launcher prepares a separate local laboratory with **50 synthetic customers**, 180 racks, 1,563 devices, 20,665 ports and 2,207 connections. The fictitious companies have 17 English, 17 German and 16 Spanish names. There are no shared demo passwords or imported user accounts.

This is a Windows x64 **source demo**, not a Windows service installation. It uses HTTP on loopback, explicitly disables MFA, creates a new database and random credentials for each run, and stops only its own processes. The guide explains how to preserve an inventory export before leaving. Initial compilation and downloads can take longer than the first tour of the interface.

## What you can explore

- Interactive front/rear views, shelves and mounted desktop equipment, connector groups, port states, PoE documentation and physical cabling.
- Searchable hardware catalogue: **884 profile revisions covering 877 distinct commercial models**, including the original 506-model selection, German provider routers and repeaters. A revision is not an extra physical model. Equipment drawings are technical representations, not live monitoring.
- Customer-scoped editing, user and customer groups, capabilities, audit records and writes confirmed by the server.
- Reviewed Undo/Redo, with current permissions and concurrency checks; it does not overwrite another technician's later change.
- Inventory import/export, JSON/CSV/XLSX/SVG reports, snapshots and search. Customer replacement and global replacement have explicit previews and rescue files; an inventory JSON is not a full PostgreSQL/server backup.
- English, German and Spanish interface. Names entered by users are preserved as written.

Native MFA and its administration exist in the Windows deployment path. The policy grants ordinary users, technicians and customer administrators **45 days** before MFA is required; global Systemhaus administrators are exempt. **The loopback source demo does not exercise native MFA or key custody.**

## Windows Server installer: a separate version

The existing **[Windows Online20 release](https://github.com/was-car/RackClick/releases/tag/windows-online20-schema48-admin-data)** is a historical **schema 48** test installer. Its [installation guide](docs/INSTALACION20-PASO-A-PASO.md) requires a fresh Windows Server 2025 x64 with Desktop Experience, Internet and Windows administrator access; domain controllers are excluded.

**Online20 does not contain all current schema 52 features**, including the new populated global-inventory replacement. Updating this repository does not replace that ZIP, update installed servers or certify a new Windows installer. Use the current source-demo guide to see the latest interface; retain Online20's own checksum and instructions if testing that older installer.

## Status and source layout · 2 December 2026

The current development candidate is technically reviewed, with broader production, installer and final user acceptance still tracked in the **[numbered plan](docs/PLAN-PENDIENTES-NUMERADO.md)** and [master roadmap](docs/HOJA-DE-RUTA-MAESTRA.md). Local evidence records what was actually tested; publishing sources is not production adoption. Automatic SNMP/LLDP discovery and real identity federation remain future scope.

**Stack:** React/JavaScript, C#/ASP.NET Core/.NET 10, PostgreSQL 17, direct Npgsql and SQL migrations. Use the committed toolchain and dependency locks.

| Folder | Contents |
|---|---|
| `development/frontend/` | Interface, interactive profiles and frontend tests |
| `development/server/` | Server, domain, SQL migrations and tests |
| `development/hardware/` | Hardware catalogue and model references |
| `development/examples/demo50-trilingual03/` | Inventory-only 50-customer data and its viewer |
| `tools/` | Demo, build, validation and Windows operator tools |
| `docs/` | Illustrated guides, contracts, decisions and roadmap |
| `reference/` | Adopted offline reference used by the build |

Private databases, credentials, certificates, MFA keys and build logs are excluded. The [third-party notices](THIRD-PARTY-NOTICES.md) apply; repository visibility does not grant a new licence to RackClick or manufacturer photographs.
