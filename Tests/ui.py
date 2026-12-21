"""Run after test.sh. The browser bridge uses actual .NET test result fixtures."""
from playwright.sync_api import sync_playwright
from pathlib import Path
import os,json
def fixture(name):
 return json.loads(Path('Build/ui'+name+'.json').read_text())
with sync_playwright() as q:
 b=q.chromium.launch(executable_path=os.environ.get('CHROME'))
 p=b.new_page(viewport={'width':1240,'height':900})
 errors=[]
 p.on('pageerror',lambda e:errors.append(str(e)))
 p.add_init_script("""window.sent=[];window.chrome=window.chrome||{};window.chrome.webview={postMessage:m=>sent.push(m),addEventListener:(t,f)=>window.feedback=d=>f({data:d})}""")
 p.goto(Path('Desktop/Lab.html').resolve().as_uri())
 def send(kind,data):p.evaluate('x=>feedback(x)',dict(kind=kind,data=data))
 def done(n,h=False):send('done',dict(session=fixture(n),path=None if h else 'Test folder',history=h))
 assert p.evaluate('sent.at(-1).cmd')=='run',errors
 send('history',[dict(file='DataFlow_8_sample.json',date='2026')])
 done('8False')
 assert '16,500' in p.inner_text('#metrics') and 'Mouse' in p.inner_text('#content') and '18' in p.inner_text('#metrics')
 print('PASS sample KPIs and named sales')
 p.screenshot(path='Build/Overview.png',full_page=True)
 p.click('#export');assert p.evaluate('sent.at(-1).cmd')=='export'
 p.select_option('#size','1000000')
 assert p.is_disabled('#export') and not p.inner_text('#metrics')
 print('PASS export invalidated on dataset change')
 p.check('#mpi');p.click('#lab')
 assert p.evaluate('sent.at(-1).settings.Lab && sent.at(-1).settings.Mpi')
 for event in ['Input','Split','Map','Join','Reduce','Verify']:send('progress',dict(Stage=event,Text='Sample',Counts=[4,4]))
 p.wait_for_timeout(200);assert 'Worker 1' in p.inner_text('#content')
 done('8True')
 assert '1,000,000' in p.inner_text('#content') and '100,000' in p.inner_text('#content')
 print('PASS lab configuration and worker signals')
 p.screenshot(path='Build/Scalability.png',full_page=True)
 p.click('[data-tab="1"]')
 assert 'MPI phases' in p.inner_text('#content') and 'Efficiency' in p.inner_text('#content')
 p.click('#theme');p.screenshot(path='Build/Performance.png',full_page=True)
 p.select_option('#pick','0');assert '47,990,000' in p.inner_text('#metrics')
 print('PASS performance, theme and result selector')
 p.click('[data-tab="3"]');p.click('#replay');p.wait_for_timeout(480);assert p.locator('.on').count()==1
 p.click('[data-tab="4"]');p.click('[data-index="0"]');done('8False',True)
 assert 'History' in p.inner_text('#status')
 p.click('#import');send('imported',dict(Name='A.csv',Count=3));assert p.evaluate('sent.at(-1).settings.N')==0
 done('0False');assert 'Mouse, blue' in p.inner_text('#content')
 print('PASS trace replay, history and CSV display')
 p.click('#run');p.click('#stop');assert p.evaluate('sent.at(-1).cmd')=='stop'
 send('error','Cancelled');assert p.is_disabled('#export')
 p.set_viewport_size({'width':820,'height':580})
 assert p.evaluate('document.documentElement.scrollWidth<=innerWidth')
 assert not errors, errors
 print('PASS cancellation, minimum window width, no JS errors')
 b.close()
