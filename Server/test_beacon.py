import concurrent.futures
import json
from pathlib import Path
import tempfile
import threading
import unittest
from urllib.request import Request, urlopen
from urllib.error import HTTPError

from beacon import serve, exchange, Rule

class RadioTest(unittest.TestCase):
    def setUp(self):
        self.tmp=tempfile.TemporaryDirectory()
        self.path=Path(self.tmp.name)/"test.sqlite"
        self.start()
    def start(self):
        self.server=serve(self.path,port=0)
        self.url="http://127.0.0.1:%d/v1/radio"%self.server.server_port
        self.thread=threading.Thread(target=self.server.serve_forever,daemon=True);self.thread.start()
    def stop(self):
        self.server.shutdown();self.thread.join();self.server.server_close()
    def tearDown(self):
        self.stop();self.tmp.cleanup()
    def api(self,op,token="",**kw):
        import uuid
        data={"op":op,"nonce":uuid.uuid4().hex,**kw}
        req=Request(self.url,json.dumps(data).encode(),headers={"Authorization":"Bearer "+token})
        try:
            with urlopen(req,timeout=5) as r:return json.load(r)
        except HTTPError as error:
            error.close();raise
    def pilot(self,name,region):
        return self.api("register",name=name,region=region)["token"]
    def test_channels_groups_restart_and_reports(self):
        a,b,c=[self.pilot(n,r) for n,r in [("Сириус","Европа"),("Мира","Азия"),("Вега","Европа")]]
        self.api("create",a,text="Север")
        self.api("join",b,text="Север")
        msg=self.api("post",a,channel="clan",text="<b>Сигнал</b>")["messages"][0]
        self.assertEqual(self.api("sync",b,channel="clan")["messages"][0]["body"],msg["body"])
        self.assertFalse(self.api("sync",c,channel="clan")["messages"])
        self.api("report",b,channel="clan",target=msg["id"])
        self.api("mute",b,channel="clan",target=msg["id"])
        self.assertFalse(self.api("sync",b,channel="clan")["messages"])
        self.api("post",b,channel="region",text="Туманность")
        self.assertFalse(self.api("sync",a,channel="region")["messages"])
        self.api("post",c,text="Общий эфир")
        self.assertEqual(self.api("sync",b)["messages"][-1]["body"],"Общий эфир")
        self.stop();self.start()
        self.assertEqual(self.api("sync",a)["members"],2)
        self.api("leave",b)
        with self.assertRaises(HTTPError): self.api("post",b,channel="clan",text="Тест")
    def test_concurrent_launch_replay_and_limit(self):
        a=self.pilot("Альфа","Европа");b=self.pilot("Бета","Азия")
        self.api("create",a,text="Восток");self.api("join",b,text="Восток")
        def launch(token):return self.api("build",token,nonce="one-launch-123")
        with concurrent.futures.ThreadPoolExecutor(4) as pool:list(pool.map(launch,[a,a,b,b]))
        self.assertEqual(self.api("sync",a)["units"],2)
        with self.assertRaises(HTTPError): self.api("build",a)
        with self.assertRaises(HTTPError): self.api("sync","incorrect")
        with self.assertRaises(HTTPError): self.api("post",b,text="a"*161)
    def test_all_instruments_have_one_shared_completion(self):
        import sqlite3
        from contextlib import closing
        token=self.pilot("Спектр","Европа")
        self.api("create",token,text="Вега")
        with closing(sqlite3.connect(self.path)) as db:
            db.row_factory=sqlite3.Row
            for index in range(44):
                with db:
                    state=exchange(db,{"op":"build","nonce":"flight-%03d"%index},token,"127.0.0.1",200000+45*index)
                self.assertEqual(state["units"],index+1)
            with self.assertRaises(Rule), db:
                exchange(db,{"op":"build","nonce":"overflow-45"},token,"127.0.0.1",300000)
        self.assertEqual(self.api("sync",token)["units"],44)
if __name__=="__main__":unittest.main()
