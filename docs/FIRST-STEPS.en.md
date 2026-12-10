# First steps with RackClick · sources 52

On Windows PowerShell 5.1, choose a short clone path such as `C:\src\RackClick` if extracting the RC9 reference fails on a long path.

**[English](FIRST-STEPS.en.md) · [Deutsch](ERSTE-SCHRITTE.de.md) · [Español](PRIMEROS-PASOS.es.md)**

2 December 2026. Explore the current interface with **50 fictitious companies**. You do not need a GitHub account, an existing PostgreSQL database or another server's credentials. Numbers in the screenshots point to actual controls in the tour; they are not automatically executed actions.

## 1. Choose your route

| You want to | Use |
|---|---|
| Explore the latest schema 52 changes and 50 customers | This Windows x64 source demo, from a normal user session. |
| Test the historical Windows Server Online20 installer | Its [own guide](INSTALACION20-PASO-A-PASO.md), schema 48. It does not contain every new schema 52 feature. |
| Upgrade a server with data or deploy to production | A reviewed package and procedure for that installation. This demo does not update servers. |

The demo serves HTTP only on `127.0.0.1`, explicitly disables MFA, installs no services and opens no firewall access. Keep its address on the same computer. Native MFA needs the Windows deployment, HTTPS and its key store; it is not exercised here.

## 2. Prepare Windows and open PowerShell

You need Windows x64, Internet access, [Git for Windows](https://git-scm.com/downloads/win) and [Python 3.12 or later](https://www.python.org/downloads/windows/) with the `py` launcher. Windows PostgreSQL binaries need Microsoft's official [Visual C++ x64 Redistributable](https://learn.microsoft.com/en-us/cpp/windows/latest-supported-vc-redist?view=msvc-170). Installing that prerequisite may request administrator access and a reboot; then run the demo from a **normal, non-elevated session**.

1. Select **Start**, type **Windows PowerShell** and open it normally. Do not select “Run as administrator”.
2. Check the prerequisites:

```powershell
git --version
py -3 --version
```

3. Use a new folder. This example preserves any existing folder:

```powershell
$ErrorActionPreference = 'Stop'
$rackClickFolder = Join-Path $env:USERPROFILE 'RackClick_Trial52'
if (Test-Path -LiteralPath $rackClickFolder) {
    throw 'The folder already exists. Keep it and choose a different name.'
}
git -c core.longpaths=true clone https://github.com/was-car/RackClick.git $rackClickFolder
if ($LASTEXITCODE -ne 0) { throw 'The download did not finish successfully.' }
Set-Location -LiteralPath $rackClickFolder
```

Do not put tokens or passwords in the Git URL. The repository download is currently public.

## 3. Prepare the pinned tools and build

In the same console, from the clone's root:

```powershell
Set-ExecutionPolicy -Scope Process -ExecutionPolicy Bypass
& .\tools\windows\Initialize-Toolchain.ps1 -Component @('dotnet','postgresql','node')
py -3 -B .\tools\start_demo50.py --build-only
if ($LASTEXITCODE -ne 0) { throw 'Build failed; keep the private diagnostic.' }
```

The execution policy change applies only to this console. The helper acquires official tools and checks their pinned hashes. The build uses dependency locks and creates new private output under `.local`; do not change `global.json`, versions or integrity checks to force it through. No different global SDK or Node installation is needed.

**Expected:** exit code 0 and a ready demo build. Initial downloads and compilation may take time; no fixed duration is promised. Logs and binlogs are private and must not be copied to GitHub.

## 4. Check and open the 50 customers

First run the short automatic check:

```powershell
py -3 -B .\tools\start_demo50.py --smoke
if ($LASTEXITCODE -ne 0) { throw 'Check failed. Stop; do not repeat loads manually.' }
```

**Expected:** the check confirms 50 customers, served data and MFA disabled, then stops its processes. It does not use an existing installation.

Start the interactive tour:

```powershell
py -3 -B .\tools\start_demo50.py
```

The console prints an address such as `http://127.0.0.1:port` and the location of **ACCESO-PRIVADO.json**. Open that local file in Notepad: it contains the access generated for this run. There is no shared password. Do not publish the file or take a screenshot of its contents.

Open the address from **this same run** in Edge or Chrome on the same computer. Choose English on the sign-in form and use the local access file. Leave PowerShell open.

![Customer list with numbered pointers](images/guide51/01-clients-en.png)

1. **All clients** returns to the customers visible in your scope.
2. Open a customer card to reach that customer's infrastructure.
3. The language selector changes the interface; it does not translate company names.

The demo already loaded the examples. Do not run **Load 50 customers** again: it is only available with empty inventory. The fictitious companies have 17 English, 17 German and 16 Spanish names. The dataset contains 180 racks, 1,563 devices, 20,665 ports and 2,207 connections.

## 5. Open a rack and identify its faces

Enter a customer, select **Manage infrastructure** where applicable, and open a rack in its room. Location details can be expanded without replacing the main rack view.

![Rack and face controls](images/guide51/02-rack-en.png)

1. The selected rack belongs to the current customer and location.
2. **Front / Rear** shows the connectors recorded for each face; a repeated number on another face is not the same port.
3. Inventory tools let you inspect, edit and export the selected scope.

The drawings represent devices, shelves, ports and mounting relationships. Their indicators are not telemetry and do not verify whether a physical device is powered on.

## 6. Find hardware without a permanent long list

In a rack, select **Add reference hardware**. Enter a manufacturer or model in **Reference profile**, such as `Fortinet`, `Aruba`, `Synology`, `FRITZ` or `DrayTek`. Select a result and inspect its facts.

![Catalogue search and filtered results](images/guide51/03-catalogue-en.png)

1. The search field contains `FRITZ` and opens filtered results in a dropdown rather than displaying all models permanently.
2. The first result shows the model name; check it before choosing.
3. The smaller line identifies the result's SKU or key and revision. The catalogue currently contains 884 revisions for 877 distinct models, including the original 506-model selection.

After choosing a model, review the destination, dimensions and mounting. A desktop device may require a compatible shelf with a free slot.

For this first tour, select **Cancel** after reviewing: choosing a template does not save a device. To create one, supply a valid name and destination and wait for server confirmation. Selecting a model alone cannot bypass space or mounting requirements.

## 7. Document a cable with Click–Click

Use the synthetic data only. Find two **free, compatible ports**, preferably on different devices. The first click selects the source; the second requests that the connection be saved. An occupied, disabled or faulty port is not a free port; reserved ports need confirmation.

![Endpoints and highlighted path of an existing inspected cable](images/guide51/04-ports-en.png)

1. Source port of the displayed cable.
2. Destination port of the same cable.
3. Highlighted path of the existing cable being inspected. The screenshot does not show another connection being created.

To create a new cable, use the two free, compatible ports described above and wait for **Saved by the server** before reloading. On a conflict or uncertain result, preserve the operation and query its result; do not create another cable to work around it.

A normal edit applies to the selected, authorised customer, not every customer. **Undo/Redo** is available only for supported operations that remain eligible after server checks; it does not blindly restore an earlier state over another user's changes.

## 8. Download an inventory copy before leaving

Open **Users → Data and inventory copies**. Select **Create inventory copy**, wait for the receipt, then **Download verified inventory copy**. Locate the downloaded file and keep it outside the demo folder.

![Inventory-copy panel](images/guide51/05-inventory-backups-en.png)

1. The panel separates inventory data from account administration.
2. Creating the copy captures confirmed inventory for all customers authorised by this global operation.
3. Receipt and integrity verification precede the download. The JSON contains inventory, not accounts, sessions, MFA, private templates or Windows configuration.

For one customer only, open **Inventory JSON**, acknowledge the contents, select **Prepare current JSON**, then **Download confirmed JSON**. Available CSV/XLSX/SVG outputs are reports or exchanges with their own scopes, not full server backups.

## 9. Distinguish customer and global restoration

- **One customer:** in **Import JSON into this customer**, check the destination UUID, identity strategy, impact and rescue. Replacement preserves other customers and requires the relevant permissions; being a technician does not automatically grant them all.
- **All customers:** in administration, expand **Replace global inventory from a native backup**. Choose a native inventory file and select **Create global preview**. A preview has not restored anything.

![Unapplied global preview](images/guide51/06-global-preview-en.png)

1. **Impact for every customer** distinguishes matching, new and absent customers. A current customer absent from the backup retains its record/name/security, but its inventory would be emptied on confirmation.
2. Download and locate the verified global rescue before considering replacement.
3. Applying requires acknowledgement and the exact text `REPLACE GLOBAL INVENTORY`. **You do not need to apply it to explore the interface**: finish with **Close this confirmed preview locally**.

Do not restore globally to repair only one customer. The [global and customer-restoration manual](P05-RESTAURACION-GLOBAL-Y-POR-CLIENTE.md) details permissions, conflicts, receipts and cancellation. The [inventory-tools manual](P05-HERRAMIENTAS-RC9-126-131.md) explains snapshots and recovery. These technical records retain their original Spanish text.

## 10. Stop and return another day

Return to PowerShell, press **Ctrl+C** once and wait for shutdown. Only processes created by this run stop. Laboratory files remain on disk; **the next run creates another fresh demo**, rather than automatically reopening your earlier edits. Download an inventory copy before stopping if you want to preserve those edits for a later reviewed restoration.

| What happened | What to do |
|---|---|
| `git` or `py` is missing | Install the official tool and open a new normal PowerShell. |
| An elevated console is rejected | Close it and use Windows PowerShell without administrator rights. |
| PostgreSQL does not start | Check Visual C++ and any requested reboot; keep the private diagnostic. Do not point the demo at another database. |
| A hash fails or build files were added/changed | Stop, preserve the result and rebuild from the correct sources/locks; do not disable verification. |
| The address stopped responding | Check that this run's console remains open; another run uses another laboratory and may use another port. |
| A change is unconfirmed | Query the original operation. “No receipt” does not mean cancellation or rollback. |

Persistent installation, access from other computers, HTTPS, native MFA and full PostgreSQL recovery have separate procedures. The demo is not an upgrade or production adoption.
