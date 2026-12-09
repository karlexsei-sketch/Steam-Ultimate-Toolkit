"""Private, exact-source snapshot for the compiled candidate. Does not authorize distribution."""
import hashlib
import json
from pathlib import Path, PurePosixPath
import re
import subprocess
import sys
import zipfile

def git(*args):
    return subprocess.check_output(["git", *args])

def digest(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()

def prepare(root, dist, output):
    root, dist, output = (x.resolve() for x in (root, dist, output))
    if Path(git("rev-parse", "--show-toplevel").decode().strip()).resolve() != root:
        raise ValueError("Wrong source checkout")
    head = git("rev-parse", "HEAD").decode().strip()
    if not re.fullmatch(r"[a-f0-9]{40}", head):
        raise ValueError("Invalid source revision")
    if git("status", "--porcelain", "--untracked-files=no").strip():
        raise ValueError("Tracked source changed after checkout")
    # Verify an exact source snapshot, including build scripts and licensing files.
    entries = {}
    for record in git("ls-tree", "-r", "-z", head).split(b"\0"):
        if not record:
            continue
        meta, name = record.split(b"\t", 1)
        mode, kind, oid = meta.decode("ascii").split()
        name = name.decode("utf-8")
        p = PurePosixPath(name)
        if p.is_absolute() or ".." in p.parts or "\\" in name or kind != "blob" or mode not in ("100644", "100755"):
            raise ValueError("Unsupported tracked source entry")
        entries[name] = oid
    required = {"LICENSE", "LICENSE-NOTICE.md", "THIRD_PARTY_NOTICES.md", "LICENSES/IdleMaster-GPL-2.0.txt",
                "LICENSES/SteamKit2-LGPL-2.1.txt", "SteamCardProfitScanner.csproj", "CleanSource400.json",
                "Build-Release.ps1", "Build-Setup.ps1", "installer/Setup.iss", "ReleasePrivacy400.ps1"}
    if not required.issubset(entries):
        raise ValueError("Incomplete source archive inputs")
    archives = sorted(dist.glob("SteamCardProfitScanner-*-win-x64.zip"))
    setups = sorted(dist.glob("SteamCardProfitScanner-*-Setup-win-x64.exe"))
    if len(archives) != 1 or len(setups) != 1:
        raise ValueError("Expected exactly one binary ZIP and installer")
    artifacts = {}
    for p in archives + setups:
        sha = digest(p)
        checksum = Path(str(p) + ".sha256").read_text(encoding="utf-8-sig").strip().split()[0].lower()
        if sha != checksum:
            raise ValueError("Candidate checksum mismatch")
        artifacts[p.name] = sha
    output.mkdir(parents=True, exist_ok=False)
    snapshot = output / ("SteamUltimateToolkit-source-" + head[:12] + ".zip")
    # git archive does not include working directory data, Git history, or ignored files.
    subprocess.run(["git", "archive", "--format=zip", "-o", str(snapshot), head], check=True)
    with zipfile.ZipFile(snapshot) as z:
        names = [e.filename for e in z.infolist() if not e.is_dir()]
        if len(set(names)) != len(names) or set(names) != set(entries):
            raise ValueError("Archive differs from tracked source (including export attributes)")
        for name in names:
            data = z.read(name)
            # Compare Git blob hashes to prove exact bytes, not just filenames.
            if hashlib.sha1(b"blob " + str(len(data)).encode("ascii") + b"\0" + data).hexdigest() != entries[name]:
                raise ValueError("Source archive content changed")
    source_hash = digest(snapshot)
    Path(str(snapshot) + ".sha256").write_text(source_hash + "\n", encoding="ascii")
    report = {"schema": 1, "status": "PRIVATE_CANDIDATE_NOT_CLEARED_FOR_DISTRIBUTION",
              "sourceCommit": head, "sourceFiles": len(entries), "sourceArchive": snapshot.name,
              "sourceSha256": source_hash, "binaryArtifacts": artifacts,
              "limitations": ["Tracked source only; third-party corresponding-source obligations and legal clearance remain open.",
                              "No privacy clearance of the full repository snapshot is implied."]}
    (output / "source-binary-binding.json").write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")
    print("PASS: exact tracked source snapshot and binary checksum binding; private candidate only.")

if __name__ == "__main__":
    prepare(*(Path(a) for a in sys.argv[1:]))
