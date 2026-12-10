"""Reproduce the W-02 host trial from the pinned public Online20 ZIP and local host policy."""
import argparse
import hashlib
import io
import json
import os
from pathlib import Path
import tempfile
import zipfile

PUBLIC = "2644dc115ed03086a5a1d60b5e6418989350ebaf08942e8c07d81a5bdda813fb"
CORE = "b514876ed664a6a3ae7b733993e2522a70dc752651865cb7564c0a04cc5f1577"
ONLINE = "RackClick-Windows-Online-20/"
TRIAL = "RackClick-W02-Windows-x64-01"
POLICY = Path(__file__).parent / "windows/w02/OnlineHostPolicy.ps1"


def sha(data):
    return hashlib.sha256(data).hexdigest()


def contents(source):
    data = source.read_bytes()
    if sha(data) != PUBLIC:
        raise ValueError("Online20 ZIP digest mismatch")
    with zipfile.ZipFile(io.BytesIO(data)) as original:
        files = {name.removeprefix(ONLINE): original.read(name) for name in original.namelist()}
    if sha(files["RackClick-Core20.zip"]) != CORE:
        raise ValueError("Core digest mismatch")
    members = files.pop("SHA256SUMS.txt").decode("utf-8").splitlines()
    if sorted(members) != sorted(f"{sha(v)}  {k}" for k, v in files.items()):
        raise ValueError("Online20 inventory mismatch")

    launcher = files["Install-RackClickOnline.ps1"]
    start = launcher.index(b"function Assert-OnlineHostFacts(")
    end = launcher.index(b"function Get-OnlineInstallationRoots", start)
    policy = POLICY.read_text(encoding="ascii").strip().replace("\n", "\r\n").encode("ascii")
    files["Install-RackClickOnline.ps1"] = launcher[:start] + policy + b"\r\n" + launcher[end:]
    cmd = files["INICIAR-RACKCLICK.cmd"].decode("ascii").splitlines()
    files["INICIAR-RACKCLICK.cmd"] = ("\r\n".join(cmd).replace("RackClick online20 -", "RackClick W02 esquema48, ensayo de host -") + "\r\n").encode("ascii")
    metadata = json.loads(files["ENTREGA.json"])
    metadata.update(transportRevision="W02-Windows-x64-01", parentZipSha256=PUBLIC, productionAdopted=False)
    files["ENTREGA.json"] = (json.dumps(metadata, ensure_ascii=False, indent=2, sort_keys=True) + "\n").encode()
    files["REFERENCIA-ONLINE20.html"] = files["00-LEEME.html"]
    files["00-LEEME.html"] = (Path(__file__).parent / "windows/w02/LEEME-HOST-W02.html").read_bytes()
    files["SHA256SUMS.txt"] = "".join(f"{sha(v)}  {k}\n" for k,v in sorted(files.items())).encode()
    return files


def zip_bytes(files):
    output = io.BytesIO()
    with zipfile.ZipFile(output, "w") as archive:
        for name, value in sorted(files.items()):
            member = zipfile.ZipInfo(f"{TRIAL}/{name}", date_time=(2026, 12, 3, 0, 0, 0))
            member.create_system = 3
            member.external_attr = 0o100644 << 16
            archive.writestr(member, value, compress_type=zipfile.ZIP_DEFLATED, compresslevel=6)
    return output.getvalue()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("action", choices=["build", "verify"])
    parser.add_argument("base", type=Path)
    parser.add_argument("candidate", type=Path)
    options = parser.parse_args()
    files = contents(options.base)
    data = zip_bytes(files)
    if options.action == "verify":
        if options.candidate.read_bytes() != data:
            raise ValueError("Candidate differs from the pinned base and reviewed local sources")
    else:
        # Publish once, after writing the complete ZIP; a concurrent destination survives.
        with tempfile.NamedTemporaryFile(dir=options.candidate.parent, delete=False) as staging:
            temp = Path(staging.name)
        try:
            temp.write_bytes(data)
            os.link(temp, options.candidate)
        finally:
            temp.unlink(missing_ok=True)
    print(json.dumps({"zipSha256":sha(data), "members":len(files), "coreSha256":CORE,
                      "launcherSha256":sha(files["Install-RackClickOnline.ps1"])}))


if __name__ == "__main__":
    main()
