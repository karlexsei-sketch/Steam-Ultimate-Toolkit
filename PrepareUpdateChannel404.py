"""Prepare a publisher-owned HTTPS update directory. No network or private key is bundled."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import stat
import subprocess
import tempfile
import zipfile

LIMIT = 500_000_000
RELEASE = re.compile(r'[0-9]{1,9}\.[0-9]{1,9}\.[0-9]{1,9}(?:-RC[1-9][0-9]{0,8})?\Z')
REQUIREMENTS = {f'A{i:02}' for i in range(1, 28)} | {f'B{i:02}' for i in range(1, 56)}


def digest(path):
    with open(path, 'rb') as stream:
        return hashlib.file_digest(stream, 'sha256').hexdigest().upper()


def unique_json(data):
    def obj(pairs):
        result = {}
        names = set()
        for name, value in pairs:
            if name.casefold() in names:
                raise ValueError('Duplicate JSON key')
            names.add(name.casefold())
            result[name] = value
        return result
    return json.loads(data.decode('utf-8-sig'), object_pairs_hook=obj)


def safe_path(name):
    if not name or len(name) > 240 or '\\' in name:
        return False
    for part in name.split('/'):
        if not part or part.endswith(('.', ' ')) or any(ord(c) < 32 or c in '<>:"|?*' for c in part):
            return False
        if re.fullmatch(r'CON|PRN|AUX|NUL|COM[1-9¹²³]|LPT[1-9¹²³]|CONIN\$|CONOUT\$', part.split('.')[0].rstrip(' '), re.I):
            return False
    return True


def inspect(path):
    if path.stat().st_size > LIMIT:
        raise ValueError('Archive too large')
    with zipfile.ZipFile(path) as z:
        entries = z.infolist()
        if len(entries) > 10000 or sum(e.file_size for e in entries) > LIMIT:
            raise ValueError('Archive expansion limit')
        files, dirs, names = {}, set(), set()
        for e in entries:
            name = e.filename[:-1] if e.is_dir() else e.filename
            if not safe_path(name) or name.casefold() in names or stat.S_ISLNK(e.external_attr >> 16):
                raise ValueError('Unsafe or duplicate archive path')
            names.add(name.casefold())
            if e.is_dir():
                if e.file_size:
                    raise ValueError('Nonempty directory entry')
                dirs.add(name)
            else:
                files[name] = e
        lower_files = {name.casefold() for name in files}
        for name in set(files) | dirs:
            parts = name.split('/')
            if any('/'.join(parts[:i]).casefold() in lower_files for i in range(1, len(parts))):
                raise ValueError('File-directory conflict')
        manifest = files.get('release-manifest.json')
        if manifest is None or manifest.file_size > 8_000_000:
            raise ValueError('Missing or invalid release manifest')
        m = unique_json(z.read(manifest))
        release = m.get('release')
        if m.get('schema') != 1 or m.get('profileSchema') != 1 or not isinstance(release, str) or not RELEASE.fullmatch(release):
            raise ValueError('Incompatible release/profile schema')
        expected = set()
        for row in m['files']:
            name = row['path']
            full = 'app/' + name
            if not safe_path(name) or name.casefold() in expected or full not in files:
                raise ValueError('Missing or duplicate payload file')
            expected.add(name.casefold())
            entry = files[full]
            if type(row['length']) is not int or row['length'] != entry.file_size:
                raise ValueError('Payload length mismatch')
            with z.open(entry) as stream:
                actual = hashlib.file_digest(stream, 'sha256').hexdigest().upper()
            if actual != row['sha256'].upper():
                raise ValueError('Payload hash mismatch')
        if 'app/SteamCardProfitScanner.exe' not in files or len(expected) != sum(n.lower().startswith('app/') for n in files):
            raise ValueError('Missing executable or unexpected payload')
        result = files.get('SELFTEST_RESULT.txt')
        if result is None or result.file_size > 4096 or not z.read(result).decode('utf-8-sig').startswith('PASS: isolated offline tests;'):
            raise ValueError('Missing compiled self-test result')
        return release


def check_approval(path, release, sha):
    if path.stat().st_size > 10_000_000:
        raise ValueError('Approval report too large')
    approval = unique_json(path.read_bytes())
    rows = approval.get('rows', [])
    ids = [r.get('id') for r in rows]
    if (approval.get('release') != release or approval.get('archiveSha256', '').upper() != sha or
            approval.get('all82Accepted') is not True or len(rows) != 82 or set(ids) != REQUIREMENTS or
            any(r.get('status') != 'PASS' or not r.get('evidence') for r in rows)):
        raise ValueError('Publication blocked: complete release-specific acceptance evidence required')


def prepare(archive, approval, private_key, destination, openssl='openssl'):
    archive, approval, private_key, destination = map(Path, (archive, approval, private_key, destination))
    if destination.exists() or destination.is_symlink():
        raise ValueError('Destination must not exist')
    destination.parent.mkdir(parents=True, exist_ok=True)
    stage = Path(tempfile.mkdtemp(prefix='.scps-channel-', dir=destination.parent))
    try:
        copy = stage / 'release.zip'
        shutil.copyfile(archive, copy)
        release = inspect(copy)
        sha = digest(copy)
        check_approval(approval, release, sha)
        # Sign the exact staged bytes with the publisher's existing key. Never copy the private key.
        subprocess.run([openssl, 'pkey', '-in', str(private_key), '-pubout', '-out', str(stage / 'public.pem')], check=True)
        # The desktop trust code accepts RSA keys >= 2048 bits, not arbitrary key algorithms.
        description = subprocess.check_output([openssl, 'rsa', '-pubin', '-in', str(stage / 'public.pem'), '-text', '-noout'], stderr=subprocess.DEVNULL, text=True)
        bits = re.search(r'Public-Key: \(([0-9]+) bit\)', description)
        if not bits or int(bits.group(1)) < 2048:
            raise ValueError('Publisher key must be RSA >= 2048 bits')
        subprocess.run([openssl, 'dgst', '-sha256', '-sign', str(private_key), '-out', str(stage / 'release.sig'), str(copy)], check=True)
        subprocess.run([openssl, 'dgst', '-sha256', '-verify', str(stage / 'public.pem'), '-signature', str(stage / 'release.sig'), str(copy)], check=True)
        if digest(copy) != sha:
            raise ValueError('Archive changed during signing')
        der = subprocess.check_output([openssl, 'pkey', '-pubin', '-in', str(stage / 'public.pem'), '-outform', 'DER'])
        fingerprint = hashlib.sha256(der).hexdigest().upper()
        # latest.json is written last; publication itself must replace the entire channel atomically.
        (stage / 'latest.json').write_text(json.dumps({'schema': 1, 'release': release}, separators=(',', ':'))+'\n', encoding='utf-8')
        if destination.exists():
            raise ValueError('Channel destination already exists')
        os.rename(stage, destination)
        return {'release': release, 'archiveSha256': sha, 'publicKeyFingerprint': fingerprint}
    finally:
        if stage.exists():
            shutil.rmtree(stage)


if __name__ == '__main__':
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('archive', type=Path)
    p.add_argument('approval', type=Path)
    p.add_argument('private_key', type=Path)
    p.add_argument('destination', type=Path)
    args = p.parse_args()
    print(json.dumps(prepare(args.archive, args.approval, args.private_key, args.destination), indent=2))
