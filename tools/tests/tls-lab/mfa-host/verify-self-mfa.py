"""Verify an explicit opt-in and a later login using a disposable account in the local certificate lab."""
import base64
import hashlib
import hmac
import os
from pathlib import Path
import secrets
import struct
import sys
import time
import uuid

root = Path(os.environ["LOCALAPPDATA"], "RackClick", "EnsayoHTTPS")
sys.path.insert(0, str(root))
import laboratorio as lab


def expect(response, status):
    if response.status != status:
        raise RuntimeError(f"expected_{status}_observed_{response.status}")
    return response


def headers(user_id, revision):
    return {"If-Match": f'"{revision}"', "Idempotency-Key": str(uuid.uuid4()), "X-RackClick-Actor": str(user_id)}


def disposable(admin, label):
    browser_file = root / "state" / "mfa-browser-test.private.json"
    if label == "browser" and browser_file.exists():
        raise RuntimeError("the_browser_fixture_already_exists")
    credential = {"username": "qa-mfa-" + label + "-" + uuid.uuid4().hex[:8], "password": secrets.token_urlsafe(27)}
    actor = expect(admin.request("GET", "/api/v1/me"), 200).json()["user"]["id"]
    revision = expect(admin.request("GET", "/api/v1/systemhaus"), 200).json()["revision"]
    expect(admin.request("POST", "/api/v1/admin/users", credential, headers(actor, revision)), 201)
    if label == "browser":
        lab.save_new(browser_file, credential)
    return credential


def answer(secret):
    key = base64.b32decode(secret + "=" * (-len(secret) % 8))
    digest = hmac.new(key, struct.pack(">Q", int(time.time()) // 30), hashlib.sha1).digest()
    offset = digest[-1] & 15
    return f"{(struct.unpack('>I', digest[offset:offset+4])[0] & 0x7fffffff) % 1000000:06}"


def login_challenge(client, credential, purpose):
    reply = expect(client.login(credential["username"], credential["password"]), 202)
    assert reply.json()["purpose"] == purpose
    client.cookie = reply.headers["set-cookie"].split(";", 1)[0]
    client.csrf = reply.json()["csrf"]
    expect(client.request("GET", "/api/v1/me"), 401)


def session(client, response):
    expect(response, 200)
    client.cookie = response.headers["set-cookie"].split(";", 1)[0]
    client.csrf = response.json()["csrf"]
    assert expect(client.request("GET", "/api/v1/me/mfa"), 200).json()["sessionMfaVerified"] is True


def main(mode):
    accounts = lab.load(lab.ACCOUNTS)
    admin = lab.pg.Client(lab.endpoint())
    expect(admin.login(accounts["username"], accounts["password"]), 200)
    try:
        own = expect(admin.request("GET", "/api/v1/me/mfa"), 200).json()
        if mode != "browser":
            assert own["available"] is (mode != "before")
        print("admin_account", {k: own[k] for k in ("available", "canEnable", "factorState", "globalAdministratorExempt")})
        if mode == "browser":
            disposable(admin, "browser")
            return
        account = disposable(admin, "http")
    finally:
        expect(admin.request("POST", "/api/v1/auth/logout"), 204)
    user = lab.pg.Client(lab.endpoint())
    expect(user.login(account["username"], account["password"]), 200)
    status = expect(user.request("GET", "/api/v1/me/mfa"), 200).json()
    assert status["canEnable"] is (mode != "before")
    changed = user.request("POST", "/api/v1/me/mfa/enable", {"action": "enable", "password": account["password"]},
                           headers(status["userId"], status["revision"]))
    if mode == "before":
        expect(changed, 503)
        print("previous_self_enable", changed.status, changed.json().get("code"))
        user.request("POST", "/api/v1/auth/logout")
        return
    expect(changed, 200)
    expect(user.request("GET", "/api/v1/me"), 401)
    login_challenge(user, account, "enroll")
    setup = expect(user.request("POST", "/api/v1/auth/mfa/enroll/start", {}), 200).json()
    assert setup["otpauth"].startswith("otpauth://totp/")
    enrolled_step = int(time.time()) // 30
    session(user, user.request("POST", "/api/v1/auth/mfa/enroll/confirm", {"code": answer(setup["secret"])}))
    expect(user.request("POST", "/api/v1/auth/logout"), 204)
    if mode == "across-restart":
        print("enrolled_and_logged_out=true ready_for_supervisor_restart=true", flush=True)
        if input().strip() != "ready":
            raise RuntimeError("restart_not_confirmed")
    # A new TOTP step avoids treating the confirmed enrollment code as a fresh code.
    while int(time.time()) // 30 <= enrolled_step:
        time.sleep(0.5)
    login_challenge(user, account, "verify")
    session(user, user.request("POST", "/api/v1/auth/mfa/verify", {"code": answer(setup["secret"])}))
    expect(user.request("POST", "/api/v1/auth/logout"), 204)
    print("self_enable=200 enrollment=202/200/200 subsequent_login=202/200 verified_session=true logout=204")


if __name__ == "__main__":
    if sys.argv[1:] not in (["before"], ["after"], ["browser"], ["across-restart"]):
        raise SystemExit("before | after | browser | across-restart")
    main(sys.argv[1])
