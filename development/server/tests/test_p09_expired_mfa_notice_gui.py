"""Use the proven MFA browser host and let only the target lab session expire by its PostgreSQL clock."""
import argparse
import hashlib
import json
import re
import subprocess
import time
import xml.etree.ElementTree as ET
from pathlib import Path

from pg_support import Lab, NO_WINDOW, protect_directory

ROOT = Path(__file__).resolve().parents[3]
CASE = "BrowserReauthenticatesOriginalUserThroughMfaBeforeResumingOperations"


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--candidate", type=Path, required=True)
    parser.add_argument("--tests", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    candidate, tests = args.candidate.resolve(strict=True), args.tests.resolve(strict=True)
    output = args.output.resolve()
    assert output.is_relative_to(ROOT / ".local") and not output.exists()
    def sha(file):
        return hashlib.sha256(file.read_bytes()).hexdigest()
    server = sha(candidate / "server/RackClick.Server.dll")
    assert sha(tests.parent / "RackClick.Server.dll") == server
    output.mkdir(parents=True)
    protect_directory(output)
    with Lab("p09-notice-mfa") as lab:
        env = lab.environment()
        env.update(RACKCLICK_TEST_PG_ADMIN=f"Host=127.0.0.1;Port={lab.port};Database=postgres;Username={lab.admin};Password={lab.admin_password};SSL Mode=Disable;Timeout=5;Command Timeout=15",
                   RACKCLICK_MFA_GUI_FRONTEND=str(candidate / "frontend"), RACKCLICK_MFA_GUI_OUTPUT=str(output),
                   RACKCLICK_TEST_P09_NOTICES="1")
        command = [str(lab.dotnet), "vstest", str(tests), "/TestCaseFilter:FullyQualifiedName~MfaBrowserGuiTests."+CASE,
                   "/Logger:trx;LogFileName=cases.trx", "/ResultsDirectory:"+str(output)]
        scheduled = observed = False
        deadline = time.monotonic() + 300
        with (output / "dotnet.private.log").open("wb") as log, subprocess.Popen(command, env=env, stdout=log,
                stderr=subprocess.STDOUT, creationflags=NO_WINDOW) as test:
            while test.poll() is None:
                if time.monotonic() >= deadline:
                    test.kill()
                    raise TimeoutError("Laboratory browser deadline exceeded")
                if not scheduled and (output / "expire-fixture-session.signal").is_file():
                    db = lab.sql("postgres", "SELECT datname FROM pg_database WHERE datname LIKE 'rc_mfa_gui_%'")
                    assert re.fullmatch(r"rc_mfa_gui_[a-f0-9]{32}", db)
                    result = lab.sql(db, """WITH changed AS (
                        UPDATE app_session SET expires_at=clock_timestamp()+interval '1 second'
                        WHERE user_id=(SELECT id FROM app_user WHERE username='mfa-gui-user')
                        AND expires_at>clock_timestamp() AND mfa_verified_at IS NOT NULL RETURNING 1)
                        SELECT count(*) FROM changed""")
                    assert result == "1"
                    scheduled = True
                if scheduled and not observed and (output / "expired-observed.signal").is_file():
                    # The browser has already recorded the 401. Remove expired rows so the historical
                    # fixture's final assertion counts only the MFA session issued by the subsequent login.
                    result = lab.sql(db, """WITH expired AS (
                        DELETE FROM app_session WHERE expires_at<clock_timestamp() AND mfa_verified_at IS NOT NULL
                        AND user_id=(SELECT id FROM app_user WHERE username='mfa-gui-user') RETURNING 1)
                        SELECT count(*) FROM expired""")
                    assert result == "1"
                    observed = True
                time.sleep(.15)
        postgres = lab.sql("postgres","SHOW server_version")
        db_residue = int(lab.sql("postgres","SELECT count(*) FROM pg_database WHERE datname LIKE 'rc_mfa_gui_%'"))
        role_residue = int(lab.sql("postgres","SELECT count(*) FROM pg_roles WHERE rolname LIKE 'rc_mfa_gui_runtime_%'"))
    assert test.returncode == 0 and scheduled and observed
    assert not db_residue and not role_residue and not lab.running
    cases = ET.parse(output / "cases.trx").findall(".//{*}UnitTestResult")
    assert len(cases) == 1 and cases[0].get("outcome") == "Passed"
    browser = json.loads((output / "browser-mfa-reauthentication-result.json").read_bytes())
    assert browser["result"] == "PASS" and len(browser["checks"]) == 3
    result = {"result":"PASS", "checks":browser["checks"], "test":CASE, "provider":browser["provider"],
              "transport":browser["transport"], "actualPostgreSQLExpiryObserved":observed, "postgresql":postgres,
              "clusterStopped":not lab.running, "dbResidue":db_residue, "roleResidue":role_residue,
              "serverSha256":server, "frontendSha256":sha(candidate / "frontend/app.js"), "testsSha256":sha(tests)}
    (output / "result.json").write_text(json.dumps(result,indent=2)+"\n",encoding="utf-8")
    print("P09 MFA notice channel: confirmed expiry, challenge and authorized return; laboratory stopped")


if __name__ == "__main__":
    main()
