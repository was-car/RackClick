"""Verify the multiuser notices with a frozen frontend, server DLL and synthetic PostgreSQL."""
import argparse
import hashlib
import json
import runpy
import subprocess
import time
from pathlib import Path

from pg_support import Client, NO_WINDOW, protect_directory, toolchain
from test_client_changes_gui import fixture

ROOT = Path(__file__).resolve().parents[3]
RestrictedLab = runpy.run_path(str(ROOT / "evidence/s1-20261202/p07-138-143/contratos/REPETIR.py"))["RestrictedLab"]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--candidate", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    candidate, output = args.candidate.resolve(strict=True), args.output.resolve()
    if not output.is_relative_to(ROOT / ".local"):
        raise ValueError("Use a new private laboratory directory")
    output.mkdir(parents=True, exist_ok=False)
    protect_directory(output)
    dll, frontend = candidate / "server/RackClick.Server.dll", candidate / "frontend"
    with RestrictedLab("p09-notices") as lab:
        db = lab.create_database("p09-notices")
        ids, password = fixture(lab, db, dll)
        lab.grant_runtime(db)
        service = lab.start_server(db, dll=dll, frontend=frontend)
        env = lab.environment()
        env.update(RACKCLICK_TEST_ORIGIN=service.origin, RACKCLICK_TEST_USERNAME="move-admin",
                   RACKCLICK_TEST_PASSWORD=password, RACKCLICK_TEST_OUTPUT=str(output), RACKCLICK_FIXTURE=json.dumps(ids))
        with (output / "browser.private.log").open("wb") as log:
            command = [str(toolchain()["node"]), "tests/browser-p09-change-channel.mjs"]
            prepared_gap = False
            deadline = time.monotonic() + 220
            with subprocess.Popen(command, env=env, cwd=ROOT / "development/frontend",
                                  stdout=log, stderr=subprocess.STDOUT, creationflags=NO_WINDOW) as test:
                while test.poll() is None:
                    if time.monotonic() >= deadline:
                        test.kill()
                        raise TimeoutError("Browser fixture deadline exceeded")
                    if not prepared_gap and (output / "prepare-gap.signal").is_file():
                        # A gap fixture imitates an old revision with no recorded inventory event.
                        result = lab.sql(db, f"UPDATE customer SET revision=revision+1 WHERE id='{ids['other']}' RETURNING revision")
                        assert result.splitlines()[-1] == "UPDATE 1"
                        prepared_gap = True
                    time.sleep(.15)
            if test.returncode != 0:
                raise subprocess.CalledProcessError(test.returncode, command)
            assert prepared_gap
        service.close()
        reader = Client(lab.start_server(db, dll=dll, frontend=frontend))
        assert reader.login(ids["secondName"], password).status == 200
        route = f"/api/v1/customers/{ids['customer']}/changes/details?afterRevision=1"
        response = reader.request("GET", route)
        assert response.status == 200
        events = response.json()["events"]
        assert len({item['id'] for item in events}) == len(events) == 3
        assert all(item["actor"]["id"] == ids["second"] and item["context"]["afterPorts"][0]["id"] == ids["pb2"]
                   for item in events)
        postgres = lab.sql("postgres", "SHOW server_version")
    browser = json.loads((output / "browser.json").read_bytes())
    assert browser["result"] == "PASS" and not browser["jsExceptions"] and not lab.running
    result = {"result":"PASS", "browser":browser["browser"], "postgresql":postgres, "checks":browser["checks"],
              "uniqueRemoteCommitsAfterRestart":len(events), "clusterStopped":not lab.running,
              "serverSha256":hashlib.sha256(dll.read_bytes()).hexdigest(),
              "frontendSha256":hashlib.sha256((frontend / "app.js").read_bytes()).hexdigest()}
    (output / "result.json").write_text(json.dumps(result, indent=2)+"\n", encoding="utf-8")
    print("P09 multiuser notices:", len(result["checks"]), "groups passed;", len(events), "events after restart")


if __name__ == "__main__":
    main()
