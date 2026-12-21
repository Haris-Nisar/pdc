from playwright.sync_api import sync_playwright
import os
from pathlib import Path
with sync_playwright() as w:
 b=w.chromium.launch(executable_path=os.environ.get('CHROME'))
 page=b.new_page()
 url='https://dataflow.invalid/lab.html'
 page.on("pageerror",lambda e:print(e))
 page.add_init_script('window.calls=[];window.chrome=window.chrome||{};window.chrome.webview={postMessage:m=>calls.push(m),addEventListener:()=>{}}')
 page.route('**/*',lambda route:route.fulfill(content_type='text/html; charset=utf-8',body=Path('Desktop/Lab.html').read_text().replace('/*AUTOMPI*/false','true')) if route.request.url==url else route.abort())
 page.goto(url)
 assert page.locator('h1').inner_text()=='Benchmark Lab'
 assert page.evaluate('calls[0].cmd=="hello" && calls[1].settings.Mpi')
 print("PASS offline page and startup handshake with test bridge")
 b.close()
