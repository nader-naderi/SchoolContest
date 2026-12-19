"""Run only on a disposable two-question, open, no-code test contest."""
import concurrent.futures, os, re, threading, time, statistics, sys
import requests
url=sys.argv[1]
count=int(sys.argv[2]) if len(sys.argv)>2 else 30
barrier=threading.Barrier(count,timeout=20)
def student(i):
    s=requests.Session()
    def token(html):
        return re.search(r'name="__RequestVerificationToken"[^>]*value="([^"]+)"',html)[1]
    page=s.get(url,timeout=12)
    version=re.search(r'name="version" value="(\d+)"',page.text)[1]
    data=dict(name='Load '+str(i),grade='Test',version=version,__RequestVerificationToken=token(page.text))
    barrier.wait()
    start=time.monotonic()
    quiz=s.post(url,data=data,timeout=12)
    quiz.raise_for_status()
    assert '/quiz/' in quiz.url
    s.headers.update({'X-CSRF':token(quiz.text)})
    def send(action,n):
        r=s.post(quiz.url+'/state',data=dict(actionName=action,position=n,choice=0),timeout=10)
        r.raise_for_status()
        return r.json()
    state=send('state',0)
    assert state['correct']==-1 and state['note'] is None
    for pos in range(2):
        assert state['mode']=='question'
        result=send('answer',pos)
        assert result['mode']=='feedback' and result['status']!='timeout'
        state=send('next',pos+1)
    assert state['mode']=='done' and state['score']==1
    return time.monotonic()-start
with concurrent.futures.ThreadPoolExecutor(count) as pool:
    times=list(pool.map(student,range(count)))
print(count,'completed; whole flow seconds, median / max',statistics.median(times),max(times))
