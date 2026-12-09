"""Verify application sources and resources stay byte-identical during legal packaging work."""
import json
from pathlib import Path
import re
import subprocess

root = Path(__file__).resolve().parents[1]
manifest = json.loads((root / "tools/LegalWorkApplicationBaseline.json").read_text(encoding="utf-8"))
if manifest["schema"] != 1 or not manifest["files"]:
    raise SystemExit("Invalid application baseline")
def selected(name):
    return re.search(r"\.(cs|csproj|xaml|tsv|resx|props|targets)$", name, re.I) is not None
current = {}
for rec in subprocess.check_output(["git", "ls-tree", "-r", "-z", "HEAD"], cwd=root).split(b"\0"):
    if not rec:
        continue
    meta, name = rec.split(b"\t", 1)
    mode, kind, oid = meta.decode("ascii").split()
    name = name.decode("utf-8")
    if kind == "blob" and selected(name):
        current[name] = oid
expected = manifest["files"]
changed = sorted(p for p in set(current) | set(expected) if current.get(p) != expected.get(p))
if changed:
    raise SystemExit("Application source baseline changed: " + str(len(changed)) + " files. Review functional parity separately before revising this temporary baseline.")
print(f"PASS: {len(expected)} application files are identical to the pre-license-work baseline.")
