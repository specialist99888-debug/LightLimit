"""LightLimit radio server. Run with Python 3.10+; SQLite is the sole datastore."""
import argparse
from contextlib import closing
import hashlib
import ipaddress
import json
import secrets
import sqlite3
import time
import unicodedata
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path

REGIONS = ("Европа", "Азия", "Америка", "Африка", "Океания")
SCHEMA = """
CREATE TABLE IF NOT EXISTS clan(id INTEGER PRIMARY KEY, name TEXT NOT NULL, namekey TEXT UNIQUE, units INTEGER DEFAULT 0);
CREATE TABLE IF NOT EXISTS pilot(id INTEGER PRIMARY KEY, digest TEXT UNIQUE, name TEXT, region TEXT,
 clan INTEGER REFERENCES clan(id), last_unit INTEGER DEFAULT 0, last_post INTEGER DEFAULT 0, banned INTEGER DEFAULT 0);
CREATE TABLE IF NOT EXISTS message(id INTEGER PRIMARY KEY AUTOINCREMENT, channel TEXT, pilot INTEGER REFERENCES pilot(id), body TEXT, sent INTEGER);
CREATE INDEX IF NOT EXISTS channel_messages ON message(channel,id);
CREATE TABLE IF NOT EXISTS muted(owner INTEGER, target INTEGER, PRIMARY KEY(owner,target));
CREATE TABLE IF NOT EXISTS report(owner INTEGER, message INTEGER, body TEXT, PRIMARY KEY(owner,message));
CREATE TABLE IF NOT EXISTS registration(ip TEXT, created INTEGER);
CREATE TABLE IF NOT EXISTS receipt(pilot INTEGER, nonce TEXT, time INTEGER, PRIMARY KEY(pilot,nonce));
"""
class Rule(ValueError):
    def __init__(self, message, status=400):
        super().__init__(message)
        self.status = status

def clean(value, low, high):
    if not isinstance(value, str) or len(value) > high * 4:
        raise Rule("Проверьте длину текста.")
    value = unicodedata.normalize("NFC", value.strip())
    if not low <= len(value) <= high or any(unicodedata.category(c).startswith("C") for c in value):
        raise Rule(f"Допустимая длина: от {low} до {high} знаков без переноса строки.")
    return value

def digest(value):
    return hashlib.sha256(value.encode()).hexdigest()

def lane(channel, user):
    if channel == "world": return "world"
    if channel == "region": return "region:"+user["region"]
    if channel == "clan" and user["clan"]: return "clan:"+str(user["clan"])
    raise Rule("Сначала вступите в клан.")

def exchange(db, request, token, ip, now):
    op = request.get("op")
    if op == "register":
        nickname = clean(request.get("name"), 2, 20)
        region = request.get("region")
        if region not in REGIONS: raise Rule("Выберите регион.")
        db.execute("DELETE FROM registration WHERE created < ?", (now-3600,))
        if db.execute("SELECT COUNT(*) FROM registration WHERE ip=?", (ip,)).fetchone()[0] >= 16:
            raise Rule("Слишком много новых позывных. Попробуйте позже.",429)
        db.execute("INSERT INTO registration VALUES(?,?)",(ip,now))
        token = secrets.token_urlsafe(32)
        db.execute("INSERT INTO pilot(digest,name,region) VALUES(?,?,?)",(digest(token),nickname,region))
    if not token or len(token)>100: raise Rule("Нужен позывной.",401)
    user = db.execute("SELECT * FROM pilot WHERE digest=?", (digest(token),)).fetchone()
    if not user: raise Rule("Позывной не найден.",401)
    if user["banned"]: raise Rule("Модератор закрыл доступ этому позывному.",403)
    uid = user["id"]
    channel = request.get("channel","world")
    if channel not in ("world","region","clan"): raise Rule("Неизвестный канал.")
    if op not in ("register","sync"):
        nonce=clean(request.get("nonce"),8,64)
        if db.execute("SELECT 1 FROM receipt WHERE pilot=? AND nonce=?",(uid,nonce)).fetchone(): op="sync"
        else:
            db.execute("DELETE FROM receipt WHERE pilot=? AND time<?",(uid,now-86400))
            db.execute("INSERT INTO receipt VALUES(?,?,?)",(uid,nonce,now))
    if op == "create":
        if user["clan"]: raise Rule("Сначала покиньте свой клан.")
        name=clean(request.get("text"),2,24)
        try: cid=db.execute("INSERT INTO clan(name,namekey) VALUES(?,?)",(name,name.casefold())).lastrowid
        except sqlite3.IntegrityError: raise Rule("Такой клан уже есть.")
        db.execute("UPDATE pilot SET clan=? WHERE id=?",(cid,uid))
    elif op == "join":
        clan=db.execute("SELECT id FROM clan WHERE namekey=?",(clean(request.get("text"),2,24).casefold(),)).fetchone()
        if user["clan"] or not clan: raise Rule("Проверьте название клана и своё членство.")
        db.execute("UPDATE pilot SET clan=? WHERE id=?",(clan[0],uid))
    elif op == "leave":
        db.execute("UPDATE pilot SET clan=NULL WHERE id=?",(uid,))
    elif op == "build":
        if not user["clan"]: raise Rule("Для сборки нужен клан.")
        if db.execute("SELECT units FROM clan WHERE id=?",(user["clan"],)).fetchone()[0]>=44:
            raise Rule("Обсерватория готова. Все три снимка в архиве.")
        if now-user["last_unit"]<45: raise Rule("Зонд ещё в пути.",429)
        db.execute("UPDATE clan SET units=units+1 WHERE id=?",(user["clan"],))
        db.execute("UPDATE pilot SET last_unit=? WHERE id=?",(now,uid))
    elif op == "post":
        room=lane(channel,user)
        if now-user["last_post"]<3: raise Rule("Подождите три секунды перед следующей передачей.",429)
        body=clean(request.get("text"),1,160)
        db.execute("INSERT INTO message(channel,pilot,body,sent) VALUES(?,?,?,?)",(room,uid,body,now))
        db.execute("UPDATE pilot SET last_post=? WHERE id=?",(now,uid))
        db.execute("DELETE FROM message WHERE channel=? AND id<(SELECT id FROM message WHERE channel=? ORDER BY id DESC LIMIT 1 OFFSET 199)",(room,room))
    elif op in ("mute","report"):
        msg=db.execute("SELECT * FROM message WHERE id=? AND channel=?",(request.get("target",0),lane(channel,user))).fetchone()
        if not msg or msg["pilot"]==uid: raise Rule("Выберите чужое сообщение в этом канале.")
        if op=="mute": db.execute("INSERT OR IGNORE INTO muted VALUES(?,?)",(uid,msg["pilot"]))
        else: db.execute("INSERT OR IGNORE INTO report VALUES(?,?,?)",(uid,msg["id"],msg["body"]))
    elif op not in ("sync","register"): raise Rule("Неизвестная команда.")
    user=db.execute("SELECT * FROM pilot WHERE id=?",(uid,)).fetchone()
    if channel=="clan" and not user["clan"]: channel="world"
    room=lane(channel,user)
    messages=db.execute("""SELECT m.id,m.body,p.name,p.id AS author FROM message m JOIN pilot p ON p.id=m.pilot
      WHERE m.channel=? AND NOT EXISTS(SELECT 1 FROM muted WHERE owner=? AND target=p.id)
      ORDER BY m.id DESC LIMIT 12""",(room,uid)).fetchall()
    clan=db.execute("SELECT name,units FROM clan WHERE id=?",(user["clan"],)).fetchone()
    names=db.execute("SELECT name FROM clan ORDER BY units DESC,id LIMIT 8").fetchall()
    return dict(token=token if op=="register" else "", pilot=uid, name=user["name"],region=user["region"],channel=channel,
                clan=clan["name"] if clan else "", units=clan["units"] if clan else 0,
                members=db.execute("SELECT COUNT(*) FROM pilot WHERE clan=?",(user["clan"],)).fetchone()[0],
                wait=max(0,45-(now-user["last_unit"])), clans=[n[0] for n in names],messages=list(map(dict,reversed(messages))))

class Radio(BaseHTTPRequestHandler):
    def setup(self):
        super().setup()
        self.connection.settimeout(8)
    def reply(self,status,data):
        body=json.dumps(data,ensure_ascii=False).encode()
        self.send_response(status);self.send_header("Content-Type","application/json; charset=utf-8")
        self.send_header("Content-Length",str(len(body)));self.send_header("Cache-Control","no-store");self.end_headers()
        self.wfile.write(body)
    def do_GET(self):
        self.reply(200,{"service":"LightLimit","version":1}) if self.path=="/health" else self.reply(404,{"error":"Нет такого адреса."})
    def do_POST(self):
        if self.path!="/v1/radio": return self.reply(404,{"error":"Нет такого адреса."})
        try:
            length=int(self.headers.get("Content-Length","0"))
            if not 0<length<=4096: raise Rule("Недопустимый размер запроса.")
            request=json.loads(self.rfile.read(length))
            if not isinstance(request,dict): raise Rule("Нужен объект JSON.")
            auth=self.headers.get("Authorization","").removeprefix("Bearer ")
            with closing(sqlite3.connect(self.server.database,timeout=5)) as db, db:
                db.row_factory=sqlite3.Row;db.execute("PRAGMA foreign_keys=ON");db.execute("BEGIN IMMEDIATE")
                ip=self.client_address[0]
                if getattr(self.server,"proxy_loopback",False) and ipaddress.ip_address(ip).is_loopback:
                    forwarded=self.headers.get("X-Real-IP","")
                    if forwarded: ip=str(ipaddress.ip_address(forwarded))
                result=exchange(db,request,auth,ip,int(time.time()))
            self.reply(200,result)
        except Rule as e: self.reply(e.status,{"error":str(e)})
        except (ValueError,TypeError,UnicodeError,sqlite3.InterfaceError): self.reply(400,{"error":"Проверьте поля запроса."})
        except sqlite3.Error: self.reply(503,{"error":"Хранилище занято. Попробуйте ещё раз."})
    def log_message(self, fmt, *args): pass

def serve(path, bind="127.0.0.1", port=8778):
    Path(path).parent.mkdir(parents=True,exist_ok=True)
    with closing(sqlite3.connect(path)) as db, db:
        db.execute("PRAGMA journal_mode=WAL");db.executescript(SCHEMA)
    server=ThreadingHTTPServer((bind,port),Radio);server.database=path
    return server

if __name__=="__main__":
    cli=argparse.ArgumentParser(description="Сервер связи «Предел света»")
    cli.add_argument("--bind",default="127.0.0.1");cli.add_argument("--port",type=int,default=8778)
    cli.add_argument("--proxy-loopback",action="store_true",help="Trust X-Real-IP set by a reverse proxy on loopback only")
    cli.add_argument("--db",default="data/beacon.sqlite")
    cli.add_argument("--reports",action="store_true");cli.add_argument("--hide",type=int);cli.add_argument("--ban",type=int)
    args=cli.parse_args()
    if args.reports or args.hide or args.ban:
        with closing(sqlite3.connect(args.db)) as db, db:
            if args.reports:
                for row in db.execute("SELECT r.message,m.pilot,r.body FROM report r LEFT JOIN message m ON m.id=r.message"):
                    print(json.dumps(row,ensure_ascii=False))
            if args.hide: db.execute("DELETE FROM message WHERE id=?",(args.hide,))
            if args.ban: db.execute("UPDATE pilot SET banned=1 WHERE id=?",(args.ban,))
    else:
        with serve(args.db,args.bind,args.port) as server:
            server.proxy_loopback=args.proxy_loopback
            print("LightLimit radio: http://%s:%d" % server.server_address,flush=True)
            server.serve_forever()
