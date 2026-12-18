"""Optional regression tool only. Uses the installed local browser build offline."""
from pathlib import Path
from playwright.sync_api import sync_playwright
import json, time, hashlib
root = Path(__file__).resolve().parents[2]
offline = root/'archive/offline'
source = root/'benchmarks/Models/ThreeStory.e2k'
import sys
if sys.argv[1:] not in ([], ['--mass']):
    raise ValueError('Only --mass is supported')
pd = bool(sys.argv[1:])
kind = 'pdelta' if pd else 'linear'
with sync_playwright() as pw:
    browser = pw.chromium.launch(channel='chrome')
    page = browser.new_page(offline=True)
    page.goto((offline/'index.html').as_uri())
    job = page.evaluate("""s=>offlineEngine('/api/run?mass=story_nearest&mesh_size=2&element=T3&membrane=support-only&modes=6&steps=1&meshonly=0&modal_only=0&pdelta=PD&pdelta_method=mass&edge=0&reactions=0',{body:new Blob([s])})""".replace("PD",str(int(pd))),source.read_bytes().decode('utf8'))
    def get(resource):
        return page.evaluate("url=>offlineEngine(url)",'/api/'+job['id']+'/'+resource)
    start = time.monotonic()
    while (state:=get('status'))['state']=='running':
        if time.monotonic()-start>180: raise TimeoutError()
        time.sleep(.4)
    if state['state']!='complete': raise RuntimeError(state['log'][-1800:])

    summary = state['result']
    gravity = summary['gravity' if pd else 'linear_gravity']
    mesh = get('mesh')
    shapes = [get('shape?kind='+kind+'&mode='+str(i+1)) for i in range(6)]
    browser.close()
    if not gravity['accepted'] or summary['parse_warning_count']:
        raise ValueError('Browser failed gravity or import checks')
    if summary['input_sha256'] != hashlib.sha256(source.read_bytes()).hexdigest():
        raise ValueError('Input mismatch')
    if summary['mass_reports']['story_nearest']['projection']['redistributed_mass_kg'] != 0:
        raise ValueError('Mass projection changed')
    data = {k: summary[k] for k in ('version','input_sha256','nodes','frames','triangles','regularization','mass_kg','free_dofs')}
    data.update(gravity=gravity,kind=kind,engine_sha256=hashlib.sha256((offline/'engine/runtime/solver.js').read_bytes()).hexdigest(),
                coordinates=mesh['coords'], supports=summary['base_reactions'][kind],
                modes=summary[kind+'_by_mass']['story_nearest']['modes'], shapes=shapes)
    (root/'benchmarks/ExpectedResults'/('BrowserMass.json' if pd else 'Browser.json')).write_text(json.dumps(data,indent=2,allow_nan=False)+'\n')
