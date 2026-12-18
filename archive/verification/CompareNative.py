"""Local comparison only. Reads completed native outputs, never feeds the solver."""
from pathlib import Path
import hashlib, json, csv, itertools
import numpy as np

root = Path(__file__).resolve().parents[2]
local = root/'local'
saved = root/'archive/development/.venv/parity'
cs = Path(__file__).parent/'local'
def read(path):
    return json.loads(path.read_bytes())
model = read(local/'TTS_NSS.mstructural')['Model']
digest = hashlib.sha256((root/'archive/development/examples/TTS_NSS.$et').read_bytes()).hexdigest()
if model['Input']['SourceHash'] != digest:
    raise ValueError('Input mismatch')
report = ['# TTS NSS · local solver comparison','',
    'Restricted model. Keep this report with the local project. Native assembly, factorization, equilibrium and eigensolution operate on a frozen analytical model. The preparation stage shares reference segmentation, node coordinates, constraints, gravity distribution, nearest-story mass and symbolic ordering. No reference response or element stiffness enters the native solve.','',
    'Source SHA-256 `'+digest+'`','',
    'T3 / thin DKT · 2 m target · 1e-12 reference diagonal correction on designated DOFs · no cardinal offsets. The C# reference was rerun. Python and offline results are archived baselines. Comparisons use global XYZ and base moments about the origin.','']
failures=[]
with (local/'Reactions.csv').open('w',newline='') as file:
    writer=csv.writer(file)
    writer.writerow(['state','reference','location','component','unit','reference_value','native_value','absolute_difference','tolerance','passed'])
    for name,kind,case in [('off','linear','linear'),('mass','pdelta','mass')]:
        native=read(local/(case+'.json'))
        if native['SourceHash']!=digest or native['DiagonalRatio']!=model['Input']['DiagonalRatio'] or native['StoryPDelta'] != (name=='mass') or native['Nodes']!=model['Nodes']:
            raise ValueError('Wrong stiffness or node order')
        r=native['response']
        xyz=np.array([list(j['Position'].values()) for j in native['Nodes']])
        keys={(j['Point'],j['Story']):i for i,j in enumerate(native['Nodes'])}
        ids=np.array([i for i,j in enumerate(native['Nodes']) if j['Restraints']])
        mass=np.asarray(r['MassKg'])
        shapes=np.array([m['Shape'] for m in r['Modes']]).reshape(3,-1,6)
        report.extend(['## '+('Linear gravity' if name=='off' else 'Mass-based P-Delta'),'',
            f"Applied {r['WeightN']/1000:.9f} kN. Native FZ {r['Base'][2]/1000:.9f} kN. Difference {r['WeightN']-r['Base'][2]:.6f} N. Maximum free equation residual including diagonal correction {r['ResidualN']:.4g} SI.",'',
            'Solver | FZ (kN) | Max support ΔF (kN) | Max base ΔM (kN·m) | Reaction values outside tolerance',
            '---|---:|---:|---:|---:'])
        modal=[]
        for source,folder in [('C#',cs),('Python',saved/'native'/name),('Browser',saved/'browser'/name)]:
            s=read(folder/(f'csharp-{name}.json' if source=='C#' else 'result.json'))
            g=s['gravity' if name=='mass' else 'linear_gravity']
            if (s['input_sha256']!=digest or s['nodes']!=len(xyz) or s['frames']!=native['Frames'] or
                s['triangles']!=native['Triangles'] or s['free_dofs']!=sum(i>=0 for i in model['Input']['Equations']) or
                s['regularization']!=model['Input']['DiagonalRatio'] or not g['accepted'] or
                abs(g['applied_N']-r['WeightN'])>1e-3 or abs(s['mass_kg']-sum(mass))>1e-3):
                raise ValueError('Incompatible '+source)
            base=s['base_reactions'][kind]
            if base['reference_m']!=[0,0,0] or base['units']!=['kN']*3+['kNm']*3:
                raise ValueError('Unexpected units or origin')
            supports={row['node']-1:row for row in base['support_nodes']}
            if set(ids)!=set(supports) or not np.allclose(xyz[ids],[supports[i]['xyz_m'] for i in ids],atol=1e-6,rtol=0):
                raise ValueError('Support mismatch')
            expected=np.array([base['total']]+[supports[i]['reaction'] for i in ids])
            actual=np.vstack((r['Base'],np.array(r['Reactions']).reshape(-1,6)[ids]))/1000
            err=np.abs(actual-expected)
            tolerance=1e-6+1e-6*np.abs(expected)
            passed=err<=tolerance
            for i,location in enumerate(['Base',*(ids+1)]):
                for j,component in enumerate(base['components']):
                    writer.writerow([case,source,location,component,base['units'][j],expected[i,j],actual[i,j],err[i,j],tolerance[i,j],passed[i,j]])
                    if not passed[i,j]:failures.append(f"{case} {source} {location} {component} Δ {err[i,j]:.6g} {base['units'][j]}")
            report.append(f"{source} | {expected[0,2]:.9f} | {err[1:,:3].max():.5g} | {err[0,3:].max():.5g} | {(~passed).sum()} / {passed.size}")
            modes=s[kind+'_by_mass']['story_nearest']['modes']
            if len(modes)!=3:raise ValueError('Expected three modes')
            if source=='C#':
                vectors=read(folder/f'csharp-shapes-{name}.json')
                items=[vectors[kind+':'+str(i+1)] for i in range(3)]
                nodeids=[keys[tuple(k)] for k in items[0]['keys']]
                ref=np.array([v['uv'] for v in items])
            elif source=='Python':
                with np.load(folder/('result_modes_story_nearest'+('_pdelta' if name=='mass' else '')+'.npz')) as z:
                    nodeids=[keys[tuple(k)] for k in z['joint_keys']]
                    ref=z['shapes'].reshape(3,-1,2)
            else:
                if not np.allclose(read(folder/'result_viewmesh.json')['coords'],xyz,rtol=0,atol=1e-6):
                    raise ValueError('Browser mesh mismatch')
                nodeids=np.arange(len(xyz))
                ref=np.array([read(folder/f'result_modal_{i+1}.json')['displacements_mm'] for i in range(3)])[:,:,:2]
            def unit(v):
                a=(v*np.sqrt(mass[nodeids])[None,:,None]).reshape(3,-1)
                return a/np.linalg.norm(a,axis=1)[:,None]
            mac=(unit(ref)@unit(shapes[:,nodeids,:2]).T)**2
            order=max(itertools.permutations(range(3)),key=lambda p:sum(mac[j,k] for j,k in enumerate(p)))
            for j,i in enumerate(order):
                a,b=modes[j],r['Modes'][i]
                dp=abs(a['period']-b['Period'])
                dm=np.max(np.abs(np.array(a['participation'])-b['Participation']))
                if not (dp/a['period']<=1e-6 and dm<=.001 and mac[j,i]>=.999999):failures.append(f'{case} {source} mode {j+1}')
                modal.append(f"{source} | {j+1} / {i+1} | {a['period']:.12f} | {b['Period']:.12f} | {dp:.5g} | {mac[j,i]:.10f} | {dm:.5g}")
        report.extend(['','Reference | Ref / native mode | Ref s | Native s | Absolute Δs | MAC | Max UX/UY/RZ Δ (pp)','---|---:|---:|---:|---:|---:|---:',*modal,''])
report.extend(['## Regression checks','',
 'Reaction tolerance is 1e-6 + 1e-6 × absolute reference in kN or kN·m. MAC is mass-weighted over horizontal motion at original joints for C# and Python and all mesh nodes for the browser. Choose the one-to-one permutation maximizing total MAC. Thresholds are MAC ≥ 0.999999, period relative error ≤ 1e-6 and participation error ≤ 0.001 percentage points. Only the first three modes were compared. No iterative geometric or design validation.','',
 'Near-zero linear base MZ has different signs or magnitudes across implementations. The C# and Python reference values differ by more than the combined absolute tolerances. No single native value can pass both. No moments were rounded or reset to zero. See Reactions.csv for all signed components.', '', 'Out-of-tolerance comparisons: '+str(len(failures)),'',*failures])
(local/'Validation.md').write_text('\n'.join(report)+'\n',encoding='utf8')
print('Exceptions:',len(failures),ascii(failures[:10]))
if failures:raise SystemExit(1)
