import hashlib
import json
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import unittest
import zipfile
sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import PrepareUpdateChannel404 as channel


class ChannelTest(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.root = Path(self.temp.name)
        self.archive = self.root / 'fixture.zip'
        self.approval = self.root / 'approval.json'
        self.key = self.root / 'fixture.pem'
        self.destination = self.root / 'channel'

    def tearDown(self):
        self.temp.cleanup()

    def archive_fixture(self, extra=None, altered=False, schema=1):
        data = b'not an actual executable: synthetic fixture'
        manifest = {'schema': 1, 'profileSchema': schema, 'release': '4.0.0-RC4', 'files': [
            {'path': 'SteamCardProfitScanner.exe', 'length': len(data), 'sha256': hashlib.sha256(data).hexdigest().upper()}]}
        with zipfile.ZipFile(self.archive, 'w') as z:
            z.writestr('release-manifest.json', json.dumps(manifest))
            z.writestr('app/SteamCardProfitScanner.exe', data if not altered else b'x' * len(data))
            z.writestr('SELFTEST_RESULT.txt', 'PASS: isolated offline tests; synthetic fixture only.')
            if extra:
                z.writestr(extra, b'x')

    def approval_fixture(self, accepted=True):
        doc = {'release': '4.0.0-RC4', 'archiveSha256': channel.digest(self.archive), 'all82Accepted': accepted,
               'rows': [{'id': i, 'status': 'PASS', 'evidence': ['synthetic-fixture-only']} for i in sorted(channel.REQUIREMENTS)]}
        self.approval.write_text(json.dumps(doc), encoding='utf-8')

    def test_manifest(self):
        self.archive_fixture()
        self.assertEqual(channel.inspect(self.archive), '4.0.0-RC4')
        for extra in ('app/extra.dll', '../escape', 'app/CON.txt', 'APP/steamcardprofitscanner.exe'):
            self.archive_fixture(extra=extra)
            with self.assertRaises(ValueError):
                channel.inspect(self.archive)
        self.archive_fixture(altered=True)
        with self.assertRaises(ValueError):
            channel.inspect(self.archive)
        self.archive_fixture(schema=2)
        with self.assertRaises(ValueError):
            channel.inspect(self.archive)

    def test_no_approval(self):
        self.archive_fixture()
        self.approval_fixture(False)
        with self.assertRaises(ValueError):
            channel.prepare(self.archive, self.approval, self.key, self.destination)
        self.assertFalse(self.destination.exists())

    @unittest.skipUnless(shutil.which('openssl'), 'OpenSSL not installed')
    def test_sign_exact_bytes(self):
        self.archive_fixture()
        self.approval_fixture()
        subprocess.run(['openssl', 'genpkey', '-algorithm', 'RSA', '-pkeyopt', 'rsa_keygen_bits:2048', '-out', str(self.key)], check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        result = channel.prepare(self.archive, self.approval, self.key, self.destination)
        self.assertEqual(result['archiveSha256'], channel.digest(self.archive))
        self.assertEqual({x.name for x in self.destination.iterdir()}, {'release.zip', 'release.sig', 'latest.json', 'public.pem'})
        self.assertEqual(len(result['publicKeyFingerprint']), 64)
        (self.destination / 'release.zip').write_bytes(b'tampered')
        check = subprocess.run(['openssl', 'dgst', '-sha256', '-verify', str(self.destination / 'public.pem'), '-signature', str(self.destination / 'release.sig'), str(self.destination / 'release.zip')], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        self.assertNotEqual(check.returncode, 0)


if __name__ == '__main__':
    unittest.main()
