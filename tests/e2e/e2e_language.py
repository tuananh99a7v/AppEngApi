"""E2E tra từ / ngữ pháp / bài tập — gọi dịch vụ ngoài thật (Free Dictionary, MyMemory, LanguageTool).
Cần API đang chạy ở Development. Biến môi trường: APPENG_API_URL, APPENG_INVITE_CODE."""
import json, os, sys, urllib.request, urllib.error, uuid, time
sys.stdout.reconfigure(encoding="utf-8")
B=os.environ.get("APPENG_API_URL","http://localhost:5190")+"/api"
INVITE=os.environ.get("APPENG_INVITE_CODE","appeng-dev-invite")
def call(method, path, body=None, token=None):
    req=urllib.request.Request(B+path, method=method, data=json.dumps(body).encode() if body is not None else None)
    req.add_header("Content-Type","application/json")
    if token: req.add_header("Authorization","Bearer "+token)
    try:
        with urllib.request.urlopen(req, timeout=60) as r:
            t=r.read().decode(); return r.status, (json.loads(t) if t else None)
    except urllib.error.HTTPError as e:
        t=e.read().decode(); return e.code, (json.loads(t) if t else None)
ok=0; fail=0
def check(name, cond, info=""):
    global ok, fail
    if cond: ok+=1; print("PASS", name)
    else: fail+=1; print("FAIL", name, info)

# user mới qua mã mời
email=f"lang{uuid.uuid4().hex[:6]}@test.local"
s,_=call("POST","/Auth/register",{"email":email,"password":"Password1!","displayName":"Lang","inviteCode":INVITE})
check("register", s in (200,201), s)
s,tok=call("POST","/Auth/login",{"email":email,"password":"Password1!"})
T=tok["accessToken"]

s,_=call("GET","/Language/lookup?term=resilient")
check("lookup requires auth", s==401, s)

t0=time.time(); s,r=call("GET","/Language/lookup?term=Resilient",token=T); t1=time.time()-t0
check("lookup resilient 200", s==200, (s,r))
print(json.dumps(r,ensure_ascii=False,indent=1)[:1500])
check("lookup has audio", r and r.get("audioUrl"), r)
s,rh=call("GET","/Language/lookup?term=hello",token=T)
check("lookup hello has ipa", s==200 and rh.get("ipa"), rh)
check("lookup has vi meaning", r and r.get("translated") and r.get("meaning"), r)
check("lookup senses translated", r and r["senses"] and r["senses"][0].get("definitionVi"), r)
check("lookup existingWordId null", r and r["existingWordId"] is None)
t0=time.time(); s,r2=call("GET","/Language/lookup?term=resilient",token=T); t2=time.time()-t0
print(f"first {t1:.2f}s, cached {t2:.2f}s")
check("lookup cached faster & same", s==200 and r2["meaning"]==r["meaning"] and t2 < t1, (t1,t2))

s,r=call("GET","/Language/lookup?term=look%20forward%20to",token=T)
check("lookup phrase (not in dictionary) still translated", s==200 and r["translated"], (s,r))
print(json.dumps(r,ensure_ascii=False)[:400])
s,r=call("GET","/Language/lookup?term=",token=T)
check("lookup empty 400", s==400, s)

s,r=call("POST","/Language/translate",{"text":"Tôi đang học tiếng Anh mỗi ngày.","from":"vi","to":"en"},token=T)
check("translate vi->en", s==200 and r["translation"], (s,r)); print(r)
s,r=call("POST","/Language/translate",{"text":"x","from":"en","to":"en"},token=T)
check("translate same lang 400", s==400, s)
s,r=call("POST","/Language/translate",{"text":"x","from":"en","to":"fr"},token=T)
check("translate unsupported 400", s==400, s)

s,r=call("POST","/Language/grammar",{"text":"She go to school every days."},token=T)
check("grammar finds issues", s==200 and len(r["issues"])>=1, (s,r)); print(json.dumps(r,ensure_ascii=False)[:800])
s,r=call("POST","/Language/grammar",{"text":"She goes to school every day."},token=T)
check("grammar clean sentence", s==200 and len([i for i in r["issues"] if i["kind"]!="style"])==0, (s,r))

# kho từ
words=[("resilient","kiên cường",["She is resilient in the face of difficulty.","Children are often more resilient than adults."]),
       ("give up","từ bỏ",["He never gave up on his dream."]),
       ("study","học",["She studies English every evening."]),
       ("nebula","tinh vân",[])]
ids={}
for term,m,ex in words:
    s,i=call("POST","/Words",{"term":term,"meaning":m,"examples":[{"text":e} for e in ex],"source":"dictionary"},token=T)
    ids[term]=i
check("create words", all(ids.values()))
s,w=call("GET",f"/Words/{ids['resilient']}",token=T)
s,r=call("GET","/Language/lookup?term=resilient",token=T)
check("lookup existingWordId set", r["existingWordId"]==ids["resilient"], r.get("existingWordId"))

s,r=call("GET","/Practice/exercises?type=cloze&count=10",token=T)
check("cloze 200", s==200, (s,r)); print(json.dumps(r,ensure_ascii=False,indent=0)[:900])
check("cloze only words with matching examples", s==200 and len(r)==3 and all("_____" in e["prompt"] and e["answer"] for e in r), r)
check("cloze give up answer is gave up", any(e["answer"]=="gave up" for e in r), r)
s,r=call("GET","/Practice/exercises?type=sentence&count=2",token=T)
check("sentence count respected", s==200 and len(r)==2, (s,r))
s,r=call("GET","/Practice/exercises?type=translation",token=T)
check("translation exercises have vi prompts", s==200 and len(r)==3 and all(e["prompt"] and e["answer"] is None and e["exampleIndex"] is not None for e in r), (s,r))
print(json.dumps(r,ensure_ascii=False)[:700])
s,r=call("GET","/Practice/exercises?type=bogus",token=T)
check("bad type 400", s==400, s)
s,r=call("GET","/Practice/exercises?type=cloze&count=100",token=T)
check("count >30 400", s==400, s)

s,r=call("POST","/Practice/sentence/check",{"wordId":ids["study"],"sentence":"He studied very hard for the exam."},token=T)
check("sentence good", s==200 and r["usesWord"] and r["usedForm"]=="studied" and r["score"]>=90, (s,r))
s,r=call("POST","/Practice/sentence/check",{"wordId":ids["study"],"sentence":"He go to school yesterday."},token=T)
check("sentence missing word -> 0", s==200 and not r["usesWord"] and r["score"]==0, (s,r))
s,r=call("POST","/Practice/sentence/check",{"wordId":ids["resilient"],"sentence":"she are very resilient person"},token=T)
check("sentence with grammar issues penalised", s==200 and r["usesWord"] and r["grammarChecked"] and r["score"]<100 and r["issues"], (s,r)); print(json.dumps(r,ensure_ascii=False)[:600])

s,r=call("POST","/Practice/translation/check",{"wordId":ids["give up"],"exampleIndex":0,"answer":"He never gave up on his dream"},token=T)
check("translation exact -> 100", s==200 and r["score"]==100 and r["reference"]=="He never gave up on his dream.", (s,r))
s,r=call("POST","/Practice/translation/check",{"wordId":ids["give up"],"exampleIndex":0,"answer":"He did not give up his dreams"},token=T)
check("translation partial", s==200 and 20<r["score"]<100, (s,r)); print(r)
s,r=call("POST","/Practice/translation/check",{"wordId":ids["give up"],"exampleIndex":5,"answer":"x"},token=T)
check("translation bad example 404", s==404, s)

# cách ly dữ liệu: user khác không chấm được từ của user này
email2=f"lang{uuid.uuid4().hex[:6]}@test.local"
call("POST","/Auth/register",{"email":email2,"password":"Password1!","displayName":"L2","inviteCode":INVITE})
s,tok2=call("POST","/Auth/login",{"email":email2,"password":"Password1!"})
T2=tok2["accessToken"]
s,r=call("POST","/Practice/sentence/check",{"wordId":ids["study"],"sentence":"I study."},token=T2)
check("other user's word 404", s==404, s)
s,r=call("GET","/Practice/exercises?type=cloze",token=T2)
check("other user gets no exercises", s==200 and r==[], (s,r))
s,r=call("GET","/Language/lookup?term=resilient",token=T2)
check("other user existingWordId null", s==200 and r["existingWordId"] is None, r)

print(f"\n{ok} passed, {fail} failed")
