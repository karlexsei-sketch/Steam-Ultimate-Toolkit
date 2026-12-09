"""Private dependency inventory. Reports evidence, never grants redistribution rights."""
import hashlib
import json
from pathlib import Path, PurePosixPath
import re
import sys
import xml.etree.ElementTree as ET

IDENTITY = re.compile(r"[A-Za-z0-9][A-Za-z0-9_.-]{0,180}")
VERSION = re.compile(r"[0-9][A-Za-z0-9.+-]{0,100}")
NOTICE = re.compile(r"(?:licen[cs]e|copying|copyright|notice|third[-_. ]?party(?:[-_. ]?notices)?)(?:[-_. ][A-Za-z0-9_. -]+)?", re.I)
MAX_TEXT = 2_000_000


def metadata_text(element, name):
    node = element.find("{*}" + name)
    return (node.text or "").strip()[:4096] if node is not None else ""


def inventory(assets_path, output):
    assets = json.loads(assets_path.read_text(encoding="utf-8-sig"))
    targets = {k: v for k, v in assets["targets"].items() if k.endswith("/win-x64")}
    if not targets:
        raise ValueError("Missing win-x64 restore target")
    selected = {}
    for target in targets.values():
        for key, entry in target.items():
            if entry.get("type") == "package":
                selected.setdefault(key, set()).update(
                    kind for kind in ("runtime", "native", "runtimeTargets", "resource", "compile")
                    if entry.get(kind))
    # Self-contained framework packs can live in downloadDependencies rather than targets.
    runtime_paths = {}
    runtime_re = re.compile(r"Microsoft\.(?:NETCore|WindowsDesktop)\.App\.(?:Runtime|Host)\.win-x64", re.I)
    for framework in assets.get("project", {}).get("frameworks", {}).values():
        for dep in framework.get("downloadDependencies", []):
            name = dep.get("name", "")
            if not runtime_re.fullmatch(name):
                continue
            match = re.fullmatch(r"\[([^,\]\s]+)(?:,\s*\1)?\]", dep.get("version", ""))
            if not match:
                raise ValueError("Non-exact runtime pack version")
            version = match[1]
            key = name + "/" + version
            existing = next((k for k in selected if k.casefold() == key.casefold()), key)
            selected.setdefault(existing, set()).add("self-contained-runtime-pack")
            runtime_paths[existing] = name.lower() + "/" + version.lower()
    if not selected:
        raise ValueError("No packages in restore graph")
    folders = [Path(p).resolve() for p in assets["packageFolders"]]
    output.mkdir(parents=True, exist_ok=False)
    rows = []
    for key, kinds in sorted(selected.items(), key=lambda p: p[0].lower()):
        package, version = key.split("/", 1)
        if not IDENTITY.fullmatch(package) or not VERSION.fullmatch(version):
            raise ValueError("Unexpected package identity")
        library = assets["libraries"].get(key, {})
        relative = PurePosixPath(library.get("path") or runtime_paths[key])
        if relative.is_absolute() or ".." in relative.parts or len(relative.parts) != 2:
            raise ValueError("Unexpected restore path")
        candidates = [p.joinpath(*relative.parts) for p in folders]
        folder = next((p for p in candidates if p.is_dir()), None)
        if folder is None:
            raise ValueError("Restored package missing: " + key)
        specs = list(folder.glob("*.nuspec"))
        if len(specs) != 1:
            raise ValueError("Package specification missing or ambiguous: " + key)
        if specs[0].stat().st_size > MAX_TEXT:
            raise ValueError("Unexpected package specification size")
        metadata = ET.parse(specs[0]).getroot().find("{*}metadata")
        if metadata is None:
            raise ValueError("Missing package metadata")
        license_node = metadata.find("{*}license")
        declaration = {"type": license_node.get("type", ""), "value": (license_node.text or "").strip()} if license_node is not None else {}
        explicit = declaration.get("value", "") if declaration.get("type") == "file" else ""
        files = []
        for file in sorted(folder.rglob("*")):
            if not file.is_file() or file.is_symlink():
                continue
            rel = file.relative_to(folder).as_posix()
            if rel != explicit and file.name.lower() != "3rd party.txt" and not NOTICE.fullmatch(file.name):
                continue
            if file.suffix.lower() not in ("", ".txt", ".md", ".html", ".htm", ".rst", ".rtf"):
                continue
            if file.stat().st_size > MAX_TEXT:
                continue
            data = file.read_bytes()
            # Only include readable notice text, never arbitrary binaries.
            try:
                data.decode("utf-16" if data.startswith((b"\xff\xfe", b"\xfe\xff")) else "utf-8-sig")
            except UnicodeError:
                continue
            digest = hashlib.sha256(data).hexdigest()
            dest = output / "notices" / package / version / (digest[:16] + ".txt")
            dest.parent.mkdir(parents=True, exist_ok=True)
            dest.write_bytes(data)
            files.append({"packagePath": rel, "sha256": digest, "artifactPath": dest.relative_to(output).as_posix()})
        rows.append({"package": package, "version": version, "assetKinds": sorted(kinds),
                     "license": declaration, "licenseUrl": metadata_text(metadata, "licenseUrl"),
                     "copyright": metadata_text(metadata, "copyright"),
                     "noticeFiles": files, "status": "REVIEW_REQUIRED"})
    report = {"schema": 1, "scope": "win-x64 restored package graph and exact self-contained runtime download dependencies; not proof of actual shipped files or compatibility",
              "status": "REVIEW_REQUIRED", "packages": rows}
    (output / "dependency-licenses.json").write_text(json.dumps(report, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    print(f"Inventory: {len(rows)} packages; legal review required.")


if __name__ == "__main__":
    inventory(Path(sys.argv[1]), Path(sys.argv[2]))
