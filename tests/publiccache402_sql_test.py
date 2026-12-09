import pathlib,re,sqlite3,unittest
from contextlib import closing
src=(pathlib.Path(__file__).parent.parent/'PublicCache402.cs').read_text(encoding='utf-8')
schema=re.search(r'const string Schema="([^"]+)";',src).group(1)
upsert=re.search(r'c.CommandText="(INSERT INTO public_cache[^\"]+)"',src).group(1)
class PublicCache(unittest.TestCase):
    def test_migrate_and_replace_transactionally(self):
        with closing(sqlite3.connect(':memory:')) as db, db:
            db.executescript(schema)
            db.execute(upsert,dict(k='quotes-v10/42-USD.json',p='[1]',t=1,s=3,d='a'));db.commit()
            db.execute(upsert,dict(k='quotes-v10/42-USD.json',p='[2]',t=2,s=3,d='b'));db.rollback()
            self.assertEqual(db.execute('SELECT payload,digest FROM public_cache').fetchone(),('[1]','a'))
            db.execute(upsert,dict(k='quotes-v10/42-USD.json',p='[2]',t=2,s=3,d='b'));db.commit()
            self.assertEqual(db.execute('SELECT payload,digest FROM public_cache').fetchone(),('[2]','b'))
    def test_separate_regions_and_key_constraints(self):
        with closing(sqlite3.connect(':memory:')) as db, db:
            db.executescript(schema)
            for k in ['library-meta401/KZ.json','library-meta401/US.json']:
                db.execute(upsert,dict(k=k,p=k,t=1,s=len(k),d='d'))
            self.assertEqual(db.execute('SELECT COUNT(*) FROM public_cache').fetchone()[0],2)
            with self.assertRaises(sqlite3.IntegrityError): db.execute('INSERT INTO public_cache VALUES(NULL,?,?,?,?)',('x',1,1,'d'))
if __name__=='__main__':unittest.main()
