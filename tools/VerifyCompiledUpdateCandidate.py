"""Verify the actual private Windows candidate against the production update contract.
No private key, fake acceptance, network request, or publishing."""
import base64
import hashlib
import json
from pathlib import Path
import re
import sys
import tempfile

root = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(root))
import PrepareUpdateChannel404 as channel

def main(dist):
    archives = sorted(dist.glob("SteamCardProfitScanner-*-win-x64.zip"))
    if len(archives) != 1:
        raise ValueError("Expected exactly one compiled Windows ZIP")
    archive = archives[0]
    release = channel.inspect(archive)
    digest = channel.digest(archive)
    expected = Path(str(archive) + ".sha256").read_text(encoding="utf-8-sig").strip().split()[0].upper()
    if digest != expected:
        raise ValueError("Archive checksum mismatch")
    pem = (root / "docs/update-publisher-public.pem").read_text(encoding="ascii").strip()
    app = (root / "AutoUpdate404.cs").read_text(encoding="utf-8")
    pin = re.search(r'PublisherFingerprint="([A-F0-9]{64})"', app)
    embedded = re.search(r'PublisherPublicKey = """\s*(.*?)\s*""";', app, re.S)
    if not pin or not embedded or embedded.group(1).strip() != pem:
        raise ValueError("Embedded publisher key differs from the reviewed public key")
    if not pem.startswith("-----BEGIN PUBLIC KEY-----\n") or not pem.endswith("\n-----END PUBLIC KEY-----"):
        raise ValueError("Unexpected publisher key format")
    fingerprint = hashlib.sha256(base64.b64decode("".join(pem.splitlines()[1:-1]), validate=True)).hexdigest().upper()
    if fingerprint != pin.group(1) or fingerprint not in (root / "tools/SignUpdateChannel.ps1").read_text(encoding="utf-8"):
        raise ValueError("Publisher fingerprint mismatch")
    with tempfile.TemporaryDirectory() as work:
        missing = Path(work) / "incomplete.json"
        missing.write_text(json.dumps({"release": release, "archiveSha256": digest, "all82Accepted": False, "rows": []}), encoding="utf-8")
        try:
            channel.check_approval(missing, release, digest)
        except ValueError:
            pass
        else:
            raise ValueError("Incomplete acceptance unexpectedly permitted")
    print(json.dumps({"release": release, "archiveSha256": digest, "publisherFingerprint": fingerprint,
                      "status": "UPDATE_FORMAT_COMPATIBLE_PRIVATE_NOT_SIGNED_NOT_PUBLISHED"}))

if __name__ == "__main__":
    main(Path(sys.argv[1]))
