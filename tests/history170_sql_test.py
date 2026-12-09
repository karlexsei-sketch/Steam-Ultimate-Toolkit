"""Offline SQLite schema/transaction smoke test, not a test of the C# provider."""
import pathlib, re, sqlite3, tempfile, unittest
from contextlib import closing
SCHEMA = re.search(r'const string Schema="""(.*?)""";', (pathlib.Path(__file__).resolve().parent.parent / 'MarketHistory170.cs').read_text(encoding='utf-8'), re.S).group(1)
class HistorySchema(unittest.TestCase):
    def test_filter_and_rollback(self):
        with tempfile.TemporaryDirectory() as tmp:
            with closing(sqlite3.connect(pathlib.Path(tmp)/'history.sqlite')) as db, db:
                db.executescript(SCHEMA)
                db.executemany('INSERT INTO history VALUES(?,?,?,?,?)',[(0,10,'USD','753','{"Amount":0.01}'),(1,20,'EUR','730','{"Amount":3.25}'),(2,30,'USD','730','{"Amount":1.01}')])
                db.execute('INSERT INTO snapshot VALUES(1,?)',('old',)); db.commit()
                self.assertEqual(db.execute('SELECT payload FROM history WHERE currency=? AND item=? ORDER BY ordinal',('USD','753')).fetchall(),[('{"Amount":0.01}',)])
                db.execute('BEGIN'); db.execute('DELETE FROM history'); db.execute('DELETE FROM snapshot'); db.rollback()
                self.assertEqual(db.execute('SELECT count(*) FROM history').fetchone()[0],3)
                self.assertEqual(db.execute('SELECT digest FROM snapshot').fetchone()[0],'old')
                self.assertEqual(db.execute('PRAGMA integrity_check').fetchone()[0],'ok')
    def test_unique_ordinal_and_marker(self):
        with closing(sqlite3.connect(':memory:')) as db, db:
            db.executescript(SCHEMA)
            db.execute('INSERT INTO history VALUES(0,0,?,?,?)',('USD','x','{}'))
            with self.assertRaises(sqlite3.IntegrityError): db.execute('INSERT INTO history VALUES(0,0,?,?,?)',('EUR','y','{}'))
            with self.assertRaises(sqlite3.IntegrityError): db.execute('INSERT INTO snapshot VALUES(2,?)',('x',))
    def test_store_region_app_index(self):
        with closing(sqlite3.connect(':memory:')) as db, db:
            db.executescript(SCHEMA)
            db.executemany('INSERT INTO history VALUES(?,?,?,?,?)',[(0,10,'RUB','RU:730','{}'),(1,20,'USD','US:730','{}'),(2,30,'RUB','RU:440','{}')])
            self.assertEqual(db.execute('SELECT ordinal FROM history WHERE currency=? AND item=? ORDER BY ordinal',('RUB','RU:730')).fetchall(),[(0,)])
            self.assertIn('history_currency_item_order', [r[1] for r in db.execute('PRAGMA index_list(history)')])
    def test_invalidate_snapshot_preserves_rows_until_transactional_rebuild(self):
        with closing(sqlite3.connect(':memory:')) as db, db:
            db.executescript(SCHEMA)
            db.execute('INSERT INTO history VALUES(0,10,?,?,?)',('USD','753','{"Amount":9}'))
            db.execute('INSERT INTO snapshot VALUES(1,?)',('digest',)); db.commit()
            db.execute('DELETE FROM snapshot WHERE id=1'); db.commit()
            self.assertEqual(db.execute('SELECT count(*) FROM snapshot').fetchone()[0],0)
            self.assertEqual(db.execute('SELECT payload FROM history').fetchone()[0],'{"Amount":9}')
            db.execute('BEGIN'); db.execute('DELETE FROM history')
            db.execute('INSERT INTO history VALUES(0,10,?,?,?)',('USD','753','{"Amount":1}'))
            db.execute('INSERT INTO snapshot VALUES(1,?)',('digest',)); db.commit()
            self.assertEqual(db.execute('SELECT payload FROM history').fetchone()[0],'{"Amount":1}')
            self.assertEqual(db.execute('SELECT digest FROM snapshot').fetchone()[0],'digest')
if __name__ == '__main__': unittest.main()
